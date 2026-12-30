/// <summary>
/// Many parts that move as one physics object, made by the Parent tool. Every part stays an object of its own under
/// this one, so its collision, devices and cables keep working, but only this one has a physics body.
/// </summary>
[Hide]
public sealed class SbShip : Component, Global.IExplosionEvents
{
	/// <summary>
	/// Joints between parts of this ship. They're off, as nothing can move between them, and come back when it's split.
	/// </summary>
	[Property] public List<Joint> Resting { get; set; } = new List<Joint>();

	float _nextCheck;

	public Rigidbody Body => GetComponent<Rigidbody>( true );

	/// <summary>
	/// The ship something is part of, or null.
	/// </summary>
	public static SbShip Of( GameObject target ) => target.IsValid() ? target.GetComponentInParent<SbShip>( true ) : null;

	/// <summary>
	/// The part an object belongs to: the object right under its ship, or its root when it isn't in one.
	/// </summary>
	public static GameObject PartOf( GameObject target )
	{
		var ship = Of( target );
		if ( !ship.IsValid() ) return target.IsValid() ? target.Root : null;
		var at = target;
		while ( at.IsValid() && at.Parent != ship.GameObject ) at = at.Parent;
		return at.IsValid() ? at : ship.GameObject;
	}

	/// <summary>
	/// The physics body that moves an object: its own, or its ship's.
	/// </summary>
	public static Rigidbody BodyOf( GameObject target )
	{
		var ship = Of( target );
		if ( ship.IsValid() ) return ship.Body;
		return target.IsValid() ? target.Root.GetComponent<Rigidbody>( true ) : null;
	}

	public List<SbShipPart> Parts()
	{
		var found = new List<SbShipPart>();
		foreach ( var child in GameObject.Children )
		{
			var part = child.IsValid() && !child.IsDestroyed ? child.GetComponent<SbShipPart>( true ) : null;
			if ( part.IsValid() ) found.Add( part );
		}
		return found;
	}

	/// <summary>
	/// Whether this belongs to a player, who hangs under the seat they're in.
	/// </summary>
	public static bool IsPlayers( Component component ) => component.GetComponentInParent<Player>( true ).IsValid();

	/// <summary>
	/// Whether something can be part of a ship. Things that push or steer their own body can't, they'd stop working.
	/// </summary>
	public static bool CanJoin( GameObject part )
	{
		if ( !part.IsValid() || part.IsDestroyed || part.Tags.Has( "player" ) || ToolMode.IsWorldObject( part ) ) return false;
		if ( part.GetComponent<SbShip>( true ).IsValid() ) return false;
		if ( part.GetComponent<SbShipPart>( true ).IsValid() ) return true;

		// Someone sitting in a seat has a body too
		var bodies = part.GetComponentsInChildren<Rigidbody>( true ).Where( x => !IsPlayers( x ) ).ToList();
		if ( bodies.Count != 1 || bodies[0].GameObject != part ) return false;
		if ( part.GetComponentInChildren<ThrusterEntity>( true ).IsValid() || part.GetComponentInChildren<HoverballEntity>( true ).IsValid() ) return false;
		if ( part.GetComponentInChildren<WheelEntity>( true ).IsValid() || part.GetComponentInChildren<BalloonEntity>( true ).IsValid() ) return false;
		return !part.GetComponentInChildren<ModelPhysics>( true ).IsValid() && !part.GetComponentInChildren<DrivenProp>( true ).IsValid();
	}

	/// <summary>
	/// A part and everything welded to it, also through other parts. Host only.
	/// </summary>
	public static List<GameObject> Welded( GameObject start )
	{
		var found = new List<GameObject>();
		var waiting = new List<GameObject> { PartOf( start ) };
		while ( waiting.Count > 0 )
		{
			var part = waiting[waiting.Count - 1];
			waiting.RemoveAt( waiting.Count - 1 );
			if ( !part.IsValid() || found.Contains( part ) || ToolMode.IsWorldObject( part ) ) continue;
			found.Add( part );

			var ship = Of( part );
			if ( ship.IsValid() ) foreach ( var other in ship.Parts() ) waiting.Add( other.GameObject );
			foreach ( var joint in JointsOf( part ) )
			{
				if ( !(joint is FixedJoint) || !joint.Enabled ) continue;
				waiting.Add( PartOf( joint.GameObject ) );
				if ( joint.Body.IsValid() ) waiting.Add( PartOf( joint.Body ) );
			}
		}
		return found;
	}

	/// <summary>
	/// Every joint on a part, wherever its component is.
	/// </summary>
	static List<Joint> JointsOf( GameObject part )
	{
		var joints = part.GetComponentsInChildren<Joint>( true ).ToList();
		var body = BodyOf( part );
		if ( body.IsValid() )
			foreach ( var joint in body.Joints ) if ( joint.IsValid() && !joints.Contains( joint ) ) joints.Add( joint );
		return joints;
	}

	/// <summary>
	/// What a body weighs. A frozen one says 0, so it's let go for a moment to find out.
	/// </summary>
	public static float MassOf( Rigidbody body )
	{
		if ( body.MassOverride > 0f ) return body.MassOverride;
		if ( body.MotionEnabled || body.Mass > 0f ) return body.Mass;
		body.MotionEnabled = true;
		var mass = body.Mass;
		body.MotionEnabled = false;
		return mass;
	}

	static bool IsInside( Joint joint, SbShip ship ) => joint.Body.IsValid() && Of( joint.GameObject ) == ship && Of( joint.Body ) == ship;

	/// <summary>
	/// Off and on again, so it finds the body it's on now.
	/// </summary>
	static void Reattach( Joint joint )
	{
		if ( !joint.IsValid() || !joint.Enabled ) return;
		joint.Enabled = false;
		joint.Enabled = true;
	}

	// ------------------------------------------------------------------ joining

	/// <summary>
	/// Make parts into one ship, or add them to one. Returns null when there's nothing to join. Host only.
	/// </summary>
	public static SbShip Join( List<GameObject> parts, SbShip ship, Connection owner )
	{
		var joining = parts.Where( x => CanJoin( x ) && (!ship.IsValid() || Of( x ) != ship) ).Distinct().ToList();
		if ( joining.Count < (ship.IsValid() ? 1 : 2) ) return null;

		// Parts of another ship leave it first
		foreach ( var other in joining.Select( x => Of( x ) ).Where( x => x.IsValid() ).Distinct().ToList() )
			other.Split( joining.Where( x => Of( x ) == other ).ToList() );

		var joints = new List<Joint>();
		var mass = 0f;
		var push = Vector3.Zero;
		var spin = Vector3.Zero;
		var frozen = false;
		foreach ( var part in joining )
		{
			foreach ( var joint in JointsOf( part ) ) if ( !joints.Contains( joint ) ) joints.Add( joint );
			var body = part.GetComponent<Rigidbody>( true );
			var weight = MathF.Max( MassOf( body ), 1f );
			mass += weight;
			push += body.Velocity * weight;
			spin += body.AngularVelocity * weight;
			if ( !body.MotionEnabled ) frozen = true;
		}

		var frames = joints.Select( x => new SbJointFrames( x ) ).ToList();
		var made = !ship.IsValid();
		if ( made )
		{
			var bounds = joining[0].GetBounds();
			foreach ( var part in joining ) bounds = bounds.AddBBox( part.GetBounds() );
			var go = new GameObject( true, "Ship" );
			go.Tags.Add( "removable" );
			go.WorldPosition = bounds.Center;
			go.WorldRotation = joining[0].WorldRotation;
			var body = go.AddComponent<Rigidbody>();
			body.MotionEnabled = false;
			ship = go.AddComponent<SbShip>();
			Ownable.Set( go, owner );
			go.NetworkSpawn( true, null );
		}
		else if ( !ship.Body.MotionEnabled ) frozen = true;

		foreach ( var part in joining )
		{
			var record = part.AddComponent<SbShipPart>();
			record.Attach( ship );
		}
		foreach ( var frame in frames ) frame.Restore();
		foreach ( var joint in joints )
		{
			if ( !joint.IsValid() || !joint.Enabled ) continue;
			if ( !IsInside( joint, ship ) )
			{
				Reattach( joint );
				Refresh( joint.GameObject );
				continue;
			}
			joint.Enabled = false;
			ship.Resting.Add( joint );
			Refresh( joint.GameObject );
		}

		ship.Weigh();
		ship.Body.MotionEnabled = !frozen;
		if ( made && !frozen )
		{
			ship.Body.Velocity = push / mass;
			ship.Body.AngularVelocity = spin / mass;
		}
		foreach ( var part in joining ) Refresh( part );
		Refresh( ship.GameObject );
		return ship;
	}

	/// <summary>
	/// Take parts off. With fewer than two left the rest comes off too, and the ship is gone. Host only.
	/// </summary>
	public void Split( List<GameObject> parts )
	{
		var all = Parts();
		var leaving = all.Where( x => parts == null || parts.Contains( x.GameObject ) ).ToList();
		if ( all.Count - leaving.Count < 2 ) leaving = all;

		var body = Body;
		var outside = body.IsValid() ? body.Joints.ToList() : new List<Joint>();
		var frames = outside.Concat( Resting ).Where( x => x.IsValid() ).Distinct().Select( x => new SbJointFrames( x ) ).ToList();
		var left = new List<GameObject>();
		foreach ( var part in leaving )
		{
			left.Add( part.GameObject );
			part.Detach( this );
		}
		foreach ( var frame in frames ) frame.Restore();

		var kept = new List<Joint>();
		foreach ( var joint in Resting )
		{
			if ( !joint.IsValid() ) continue;
			if ( IsInside( joint, this ) )
			{
				kept.Add( joint );
				continue;
			}
			joint.Enabled = true;
			Refresh( joint.GameObject );
		}
		Resting = kept;
		foreach ( var joint in outside )
		{
			Reattach( joint );
			if ( joint.IsValid() ) Refresh( joint.GameObject );
		}
		foreach ( var part in left ) Refresh( part );

		if ( leaving.Count == all.Count )
		{
			GameObject.Destroy();
			return;
		}
		Weigh();
		Refresh( GameObject );
	}

	static void Refresh( GameObject target )
	{
		if ( target.IsValid() && target.Network.Active ) target.Network.Refresh();
	}

	// ------------------------------------------------------------------ damage

	// Weapons look for something to hurt on the object with the body. That's the ship, so it takes the hit and passes it
	// on to the part. A Prop does that for scripts, see SbDevice. It only calls back while its health is above 0.
	const float RelayHealth = 1000000f;

	Prop _relay;

	void AddDamageRelay()
	{
		if ( _relay.IsValid() ) return;
		_relay = AddComponent<Prop>();
		_relay.Flags |= ComponentFlags.NotSaved | ComponentFlags.NotNetworked | ComponentFlags.NotCloned;
		_relay.Health = RelayHealth;
		_relay.OnPropTakeDamage = OnRelayDamage;
	}

	void OnRelayDamage( DamageInfo damage )
	{
		if ( !Networking.IsHost || !_relay.IsValid() ) return;
		_relay.Health = RelayHealth;
		// Blasts reach more than one part, OnExploded does those
		if ( damage.Tags != null && damage.Tags.Contains( DamageTags.Explosion ) ) return;

		var shape = damage.Shape;
		var hit = shape.IsValid() && shape.Collider is Collider collider && collider.IsValid() ? PartOf( collider.GameObject ) : null;
		if ( !hit.IsValid() || hit == GameObject )
		{
			if ( damage.Position == Vector3.Zero ) return;
			hit = Parts().OrderBy( x => (x.GameObject.GetBounds().ClosestPoint( damage.Position ) - damage.Position).Length ).Select( x => x.GameObject ).FirstOrDefault();
		}
		if ( hit.IsValid() ) Hurt( hit, damage );
	}

	static void Hurt( GameObject part, DamageInfo damage )
	{
		foreach ( var target in part.GetComponentsInChildren<Component.IDamageable>().ToList() )
			if ( target is Component component && component.IsValid() && !IsPlayers( component ) ) target.OnDamage( damage );
	}

	void Global.IExplosionEvents.OnExploded( ExplosionEvent e, GameObject explosion )
	{
		if ( !Networking.IsHost || e.Damage <= 0f || e.Radius <= 0f ) return;

		// Find everything it reaches first, as parts that blow up don't cover the others any more
		var hurt = new List<KeyValuePair<GameObject, float>>();
		foreach ( var part in Parts() )
		{
			if ( part.GameObject == e.Source ) continue;
			var center = part.GameObject.GetBounds().Center;
			var share = 1f - (center - e.Position).Length / e.Radius;
			if ( share <= 0f ) continue;
			var trace = Scene.Trace.Ray( e.Position, center ).WithoutTags( "player", "trigger", "projectile" ).Run();
			if ( trace.Hit && trace.Collider.IsValid() && PartOf( trace.Collider.GameObject ) != part.GameObject ) continue;
			hurt.Add( new KeyValuePair<GameObject, float>( part.GameObject, share ) );
		}
		foreach ( var pair in hurt )
		{
			if ( !pair.Key.IsValid() || pair.Key.IsDestroyed ) continue;
			var damage = new DamageInfo( e.Damage * pair.Value, e.Attacker.IsValid() ? e.Attacker : explosion, null ) { Origin = e.Position, Position = pair.Key.GetBounds().Center };
			damage.Tags.Add( DamageTags.Explosion );
			Hurt( pair.Key, damage );
		}
	}

	// ------------------------------------------------------------------ host

	/// <summary>
	/// Weigh as much as all parts together. Tanks get heavier when they fill up.
	/// </summary>
	void Weigh()
	{
		var body = Body;
		if ( !body.IsValid() ) return;
		var mass = 0f;
		foreach ( var part in Parts() ) mass += part.CurrentMass;
		if ( mass > 0f && MathF.Abs( body.MassOverride - mass ) > 0.5f ) body.MassOverride = mass;
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost || Time.Now < _nextCheck ) return;
		_nextCheck = Time.Now + 0.5f;

		// Parts can be removed or destroyed one by one
		if ( Parts().Count < 2 )
		{
			Split( null );
			return;
		}
		Weigh();
		Rest();
		AddDamageRelay();
	}

	/// <summary>
	/// Parts can still be welded to each other in here, which would tie the body to itself.
	/// </summary>
	void Rest()
	{
		foreach ( var joint in GetComponentsInChildren<Joint>().ToList() )
		{
			if ( !joint.IsValid() || !joint.Enabled || Resting.Contains( joint ) || !IsInside( joint, this ) ) continue;
			joint.Enabled = false;
			Resting.Add( joint );
			Refresh( joint.GameObject );
		}
	}
}

/// <summary>
/// Where a joint holds on to each part. Most tools save that relative to the physics body, so it has to be worked out
/// again when a part gets another one.
/// </summary>
public sealed class SbJointFrames
{
	readonly Joint _joint;
	readonly Transform _first;
	readonly Transform _second;

	public SbJointFrames( Joint joint )
	{
		_joint = joint;
		if ( joint.Attachment != Joint.AttachmentMode.LocalFrames ) return;
		_first = PartAt( First ).ToLocal( BodyAt( First ).ToWorld( joint.LocalFrame1 ) );
		_second = PartAt( joint.Body ).ToLocal( BodyAt( joint.Body ).ToWorld( joint.LocalFrame2 ) );
	}

	GameObject First => _joint.AnchorBody.IsValid() ? _joint.AnchorBody : _joint.GameObject;

	// Without scale, which bodies don't have
	static Transform PartAt( GameObject target )
	{
		var part = SbShip.PartOf( target );
		return part.IsValid() ? new Transform( part.WorldPosition, part.WorldRotation ) : new Transform( Vector3.Zero, Rotation.Identity );
	}

	static Transform BodyAt( GameObject target )
	{
		var body = target.IsValid() ? target.GetComponentInParent<Rigidbody>() : null;
		return body.IsValid() ? new Transform( body.WorldPosition, body.WorldRotation ) : new Transform( Vector3.Zero, Rotation.Identity );
	}

	/// <summary>
	/// Hold on at the same place of each part, on the body it has now.
	/// </summary>
	public void Restore()
	{
		if ( !_joint.IsValid() || _joint.Attachment != Joint.AttachmentMode.LocalFrames ) return;
		_joint.LocalFrame1 = BodyAt( First ).ToLocal( PartAt( First ).ToWorld( _first ) );
		_joint.LocalFrame2 = BodyAt( _joint.Body ).ToLocal( PartAt( _joint.Body ).ToWorld( _second ) );
	}
}

/// <summary>
/// Remembers what a part was like before it became part of a ship.
/// </summary>
[Hide]
public sealed class SbShipPart : Component
{
	[Property] public float Mass { get; set; }
	[Property] public float GravityScale { get; set; } = 1f;

	/// <summary>
	/// A prop makes and removes its own body, for anything else it's only turned off.
	/// </summary>
	[Property] public bool WasProp { get; set; }

	float _nextCheck;
	int _tries;

	public float CurrentMass
	{
		get
		{
			var device = GetComponent<SbDevice>( true );
			return device.IsValid() && device.CurrentMass > 0f ? device.CurrentMass : Mass;
		}
	}

	/// <summary>
	/// Host only.
	/// </summary>
	public void Attach( SbShip ship )
	{
		var body = GetComponent<Rigidbody>( true );
		Mass = SbShip.MassOf( body );
		GravityScale = 1f;
		var set = GetComponent<PhysicalProperties>( true );
		if ( set.IsValid() )
		{
			// It'd give its weight and gravity to the whole ship
			GravityScale = set.GravityScale;
			set.Enabled = false;
		}

		GameObject.SetParent( ship.GameObject, true );
		var prop = GetComponent<Prop>( true );
		WasProp = prop.IsValid() && !prop.IsStatic;
		if ( WasProp ) prop.IsStatic = true;

		// Props without a collision model got a body from the spawner, which the prop doesn't know about
		body = GetComponent<Rigidbody>( true );
		if ( body.IsValid() ) body.Enabled = false;
		Reattach();
	}

	/// <summary>
	/// Host only.
	/// </summary>
	public void Detach( SbShip ship )
	{
		var from = ship.Body;
		var frozen = from.IsValid() && !from.MotionEnabled;
		var push = from.IsValid() && !frozen ? from.GetVelocityAtPoint( WorldPosition ) : Vector3.Zero;
		var spin = from.IsValid() && !frozen ? from.AngularVelocity : Vector3.Zero;

		GameObject.SetParent( null, true );
		var prop = GetComponent<Prop>( true );
		if ( WasProp && prop.IsValid() ) prop.IsStatic = false;
		var body = GetComponent<Rigidbody>( true );
		if ( body.IsValid() )
		{
			body.Enabled = true;
			if ( CurrentMass > 0f ) body.MassOverride = CurrentMass;
			body.GravityScale = GravityScale;
			body.MotionEnabled = !frozen;
		}
		var set = GetComponent<PhysicalProperties>( true );
		if ( set.IsValid() ) set.Enabled = true;
		Reattach();
		if ( body.IsValid() && !frozen )
		{
			body.Velocity = push;
			body.AngularVelocity = spin;
		}
		Destroy();
	}

	/// <summary>
	/// Colliders only look for their body when they're turned on.
	/// </summary>
	void Reattach()
	{
		foreach ( var collider in GetComponentsInChildren<Collider>( true ).ToList() )
		{
			if ( !collider.Enabled || SbShip.IsPlayers( collider ) ) continue;
			collider.Enabled = false;
			collider.Enabled = true;
		}
	}

	/// <summary>
	/// Other players, saves and duplicates get the parts in any order, so a collider can miss the ship's body.
	/// </summary>
	protected override void OnUpdate()
	{
		if ( Time.Now < _nextCheck || _tries >= 8 ) return;
		_nextCheck = Time.Now + 0.5f;

		var ship = GameObject.Parent.IsValid() ? GameObject.Parent.GetComponent<SbShip>( true ) : null;
		if ( !ship.IsValid() || !ship.Body.IsValid() ) return;
		foreach ( var collider in GetComponentsInChildren<Collider>( true ) )
		{
			if ( !collider.Active || collider.Rigidbody.IsValid() || SbShip.IsPlayers( collider ) ) continue;
			_tries++;
			Reattach();
			return;
		}
		_tries = 0;
	}
}

/// <summary>
/// What one use of the Parent tool added to a ship, so undo can take just that off again.
/// </summary>
[Hide]
public sealed class SbShipStep : Component, Global.IUndoEvents
{
	readonly List<GameObject> _added = new List<GameObject>();
	SbShip _ship;

	/// <summary>
	/// Host only.
	/// </summary>
	public static GameObject Make( SbShip ship, List<GameObject> added )
	{
		var go = new GameObject( ship.GameObject, true, "parenting" );
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		var step = go.AddComponent<SbShipStep>();
		step._ship = ship;
		step._added.AddRange( added );
		return go;
	}

	void Global.IUndoEvents.OnUndone( UndoEvent e )
	{
		if ( Networking.IsHost && _ship.IsValid() && e.Objects.Contains( GameObject ) ) _ship.Split( _added );
	}
}
