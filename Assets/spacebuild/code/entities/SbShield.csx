//
// The Ship Shield. New in this port.
//

/// <summary>
/// Wraps everything it's welded or parented to in a shell. The shell takes damage from outside for whatever is in it
/// and throws back what flies at it fast.
/// </summary>
[Title( "Ship Shield" ), Category( "Spacebuild" ), Icon( "shield" )]
public sealed class SbShipShield : SbDevice, Component.IDamageable.IEvents
{
	/// <summary>
	/// The damage it can still take.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide] public float Strength { get; set; }

	/// <summary>
	/// The middle of the shell and half its size, seen from this device.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public Vector3 Center { get; set; }
	[Sync( SyncFlags.FromHost )] public Vector3 Half { get; set; }

	/// <summary>
	/// Whether the shell is there right now. It can be on and still down.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool Up { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Up" )]
	public SignalOutput UpOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Strength" )]
	public SignalOutput StrengthOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Hit" )]
	public SignalOutput HitOutput { get; set; } = new SignalOutput();

	const float Full = 1000f;
	const float ChargePerSecond = 25f;
	const float EnergyPerPoint = 2f;
	const float DownTime = 12f;

	// Things slower than this go through, so you can dock, load cargo and walk out
	const float ThrowSpeed = 300f;
	const float Smallest = 90f;
	const float Biggest = 6000f;

	/// <summary>
	/// Something close enough to fly into the shell soon.
	/// </summary>
	sealed class Threat
	{
		public List<Rigidbody> Bodies;
		public Vector3 At;
		public bool Known;
	}

	readonly Dictionary<Guid, Threat> _threats = new Dictionary<Guid, Threat>();
	List<GameObject> _ship = new List<GameObject>();
	float _nextLook;
	float _downUntil;
	float _lastHit = -100f;
	float _nextSound;
	float _taken;
	bool _tooBig;

	// The last blast, and how much of it the shell took
	float _blastTime;
	Vector3 _blastAt;
	float _blast;

	public float MostStrength => Full * (1f - Loss( 0.1f, 0.4f, 0.7f ));

	/// <summary>
	/// Energy a second just to keep it up. A bigger shell takes more.
	/// </summary>
	public float Upkeep => MathF.Round( 10f + (Half.x + Half.y + Half.z) * 0.03f );

	protected override float BaseMass => 200f;
	protected override float BaseHealth => 500f;
	protected override string LoopSound => Up ? SbSounds.Regulator : null;
	protected override float LoopPitch => 1.4f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy };

	protected override string StateText
	{
		get
		{
			if ( !Active ) return "Off";
			if ( _tooBig ) return "The ship is too big";
			if ( !Up ) return Time.Now < _downUntil ? "Broken, back in " + MathF.Ceiling( _downUntil - Time.Now ).ToString() + " s" : "Not enough energy";
			return "Shield: " + MathF.Ceiling( Strength ).ToString( "N0" ) + " / " + MathF.Round( MostStrength ).ToString( "N0" );
		}
	}

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	public override bool ReceiveSignal( string id, float value )
	{
		if ( id != "On" ) return base.ReceiveSignal( id, value );
		OnSignal( value > 0f );
		return true;
	}

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, 0f );
	}

	public override void Think()
	{
		var energy = false;
		if ( Active )
		{
			Measure();
			energy = !_tooBig && Time.Now >= _downUntil && Consume( SbRes.Energy, Upkeep ) >= Upkeep;
			if ( energy && Stage >= 3 && Fails( 0.2f ) ) energy = false;
		}
		if ( energy != Up ) Switch( energy );
		if ( Up )
		{
			Strength = MathF.Min( Strength, MostStrength );
			// Hits hold the charging back for a moment
			var wanted = Time.Now - _lastHit < 3f ? 0f : MathF.Min( ChargePerSecond, MostStrength - Strength );
			if ( wanted > 0f ) Strength += Consume( SbRes.Energy, wanted * EnergyPerPoint ) / EnergyPerPoint;
		}
		Send( nameof( UpOutput ), UpOutput, Up );
		Send( nameof( StrengthOutput ), StrengthOutput, Up ? MathF.Round( Strength / Full * 100f ) : 0f );
		Send( nameof( HitOutput ), HitOutput, MathF.Round( _taken ) );
		_taken = 0f;
	}

	void Switch( bool up )
	{
		Up = up;
		_threats.Clear();
		PlaySound( up ? SbSounds.ShieldUp : SbSounds.ShieldDown );
	}

	/// <summary>
	/// Fit the shell around everything this is attached to.
	/// </summary>
	void Measure()
	{
		_ship = SbShip.Welded( GameObject );
		var low = new Vector3( 1e9f, 1e9f, 1e9f );
		var high = -low;
		foreach ( var part in _ship )
		{
			SbShieldedProp.Add( part );
			foreach ( var renderer in part.GetComponentsInChildren<ModelRenderer>() )
			{
				if ( renderer.Model == null || renderer.GameObject.Name == "shell" || SbShip.IsPlayers( renderer ) ) continue;
				var at = renderer.WorldTransform;
				foreach ( var corner in renderer.Model.Bounds.Corners )
				{
					var place = ToShield( at.PointToWorld( corner ) );
					low = Vector3.Min( low, place );
					high = Vector3.Max( high, place );
				}
			}
		}
		if ( low.x > high.x ) return;
		// The shell is round at its corners, so it has to be 1.32 times bigger to hold a box
		var half = (high - low) * 0.66f + new Vector3( 24f, 24f, 24f );
		half = Vector3.Max( half, new Vector3( Smallest, Smallest, Smallest ) );
		_tooBig = MathF.Max( half.x, MathF.Max( half.y, half.z ) ) > Biggest;
		var center = (low + high) * 0.5f;
		if ( (half - Half).Length > 1f ) Half = half;
		if ( (center - Center).Length > 1f ) Center = center;
	}

	Vector3 ToShield( Vector3 position ) => WorldRotation.Inverse * (position - WorldPosition);
	Vector3 FromShield( Vector3 place ) => WorldPosition + WorldRotation * place;

	/// <summary>
	/// How far out a place is: below 1 is inside, 1 is on the shell. The model has the same shape.
	/// </summary>
	float Out( Vector3 position )
	{
		if ( Half.x <= 0f ) return 1000f;
		var place = ToShield( position ) - Center;
		var x = place.x / Half.x;
		var y = place.y / Half.y;
		var z = place.z / Half.z;
		return MathF.Pow( x * x * x * x + y * y * y * y + z * z * z * z, 0.25f );
	}

	/// <summary>
	/// The spot on the shell between a place outside and one inside.
	/// </summary>
	Vector3 Crossing( Vector3 outside, Vector3 inside )
	{
		for ( int i = 0; i < 12; i++ )
		{
			var middle = (outside + inside) * 0.5f;
			if ( Out( middle ) > 1f ) outside = middle;
			else inside = middle;
		}
		return inside;
	}

	// ------------------------------------------------------------------ damage

	void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( !Networking.IsHost || e.Cancelled || e.AcceptedDamage <= 0f || !e.Victim.IsValid() ) return;
		var left = Absorb( e.Victim, e.DamageInfo, e.AcceptedDamage );
		if ( left >= e.AcceptedDamage ) return;
		e.AcceptedDamage = left;
		if ( left <= 0f ) e.Cancelled = true;
	}

	/// <summary>
	/// What's left of damage after every shield around the victim took its part. Props and devices don't raise damage
	/// events, so they ask here. Host only.
	/// </summary>
	public static float Guard( GameObject victim, DamageInfo damage, float amount )
	{
		foreach ( var shield in victim.Scene.GetAllComponents<SbShipShield>().ToList() )
			if ( amount > 0f ) amount = shield.Absorb( victim, damage, amount );
		return amount;
	}

	/// <summary>
	/// Take damage from outside for something inside. Gives back what's left of it. Host only.
	/// </summary>
	public float Absorb( GameObject victim, DamageInfo damage, float amount )
	{
		if ( !Up || Strength <= 0f ) return amount;
		var spot = victim.GetBounds().Center;
		if ( Out( spot ) >= 1f ) return amount;
		// Falling, choking and freezing aren't attacks
		if ( damage.Tags != null && damage.Tags.Contains( "fall" ) ) return amount;
		var attacker = damage.Attacker;
		if ( attacker.IsValid() && (attacker.GetComponent<SbSuit>( true ).IsValid() || attacker.Root == victim.Root) ) return amount;
		var from = damage.Origin;
		if ( from == Vector3.Zero )
		{
			if ( !attacker.IsValid() || ToolMode.IsWorldObject( attacker ) ) return amount;
			from = attacker.WorldPosition;
		}
		if ( Out( from ) <= 1f ) return amount;

		// A blast hits everything in the ship at once, but it's one hit on the shell
		if ( damage.Tags == null || !damage.Tags.Contains( "explosion" ) ) return amount - Take( MathF.Min( amount, Strength ), Crossing( from, spot ) );
		if ( Time.Now - _blastTime > 0.2f || (from - _blastAt).Length > 1f ) _blast = 0f;
		_blastTime = Time.Now;
		_blastAt = from;
		var more = amount - _blast;
		if ( more <= 0f ) return 0f;
		_blast = amount;
		return more - Take( MathF.Min( more, Strength ), Crossing( from, spot ) );
	}

	/// <summary>
	/// Lose strength to a hit. Gives back how much it took.
	/// </summary>
	float Take( float amount, Vector3 at )
	{
		Strength -= amount;
		_taken += amount;
		_lastHit = Time.Now;
		ShowHit( ToShield( at ) );
		if ( Time.Now >= _nextSound )
		{
			_nextSound = Time.Now + 0.08f;
			PlaySoundAt( SbSounds.ShieldHit, at );
		}
		if ( Strength > 0f ) return amount;
		// It comes back weak
		_downUntil = Time.Now + DownTime;
		Strength = MostStrength * 0.25f;
		Switch( false );
		return amount;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void PlaySoundAt( string sound, Vector3 position ) => SbSounds.Play( sound, position );

	// ------------------------------------------------------------------ throwing things back

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Up ) return;
		if ( Time.Now >= _nextLook )
		{
			_nextLook = Time.Now + 0.1f;
			Look();
		}
		foreach ( var id in _threats.Keys.ToList() )
		{
			var threat = _threats[id];
			if ( threat.Bodies.Any( x => !x.IsValid() ) )
			{
				_threats.Remove( id );
				continue;
			}
			var now = SbTransporter.Middle( threat.Bodies );
			var before = threat.At;
			var known = threat.Known;
			threat.At = ToShield( now );
			threat.Known = true;
			if ( !known || Out( now ) >= 1f || Out( FromShield( before ) ) < 1f ) continue;
			Throw( threat, now, FromShield( before ) );
			if ( !Up ) return;
		}
	}

	void Look()
	{
		var middle = FromShield( Center );
		var done = new List<Rigidbody>();
		var seen = new List<Guid>();
		foreach ( var body in Scene.GetAllComponents<Rigidbody>().ToList() )
		{
			if ( !body.MotionEnabled || done.Contains( body ) ) continue;
			if ( (body.WorldPosition - middle).Length > Half.Length + 200f + body.Velocity.Length * 0.3f ) continue;
			if ( body.GameObject.Parent.IsValid() && !(body.GameObject.Parent is Scene) ) continue;
			if ( body.GetComponent<Player>( true ).IsValid() ) continue;
			var bodies = SbTransporter.Group( body );
			if ( bodies == null ) continue;
			done.AddRange( bodies );
			if ( bodies.Any( x => _ship.Contains( x.GameObject ) || x.GetComponentsInChildren<SbShipShield>( true ).Contains( this ) ) ) continue;
			var id = bodies.Select( x => x.Id ).Min();
			seen.Add( id );
			Threat threat;
			if ( !_threats.TryGetValue( id, out threat ) ) _threats[id] = threat = new Threat();
			threat.Bodies = bodies;
		}
		foreach ( var id in _threats.Keys.ToList() ) if ( !seen.Contains( id ) ) _threats.Remove( id );
	}

	void Throw( Threat threat, Vector3 now, Vector3 before )
	{
		var mine = SbShip.BodyOf( GameObject );
		var own = mine.IsValid() && mine.MotionEnabled ? mine.GetVelocityAtPoint( now ) : Vector3.Zero;
		var mass = threat.Bodies.Sum( x => MathF.Max( 1f, x.Mass ) );
		var velocity = Vector3.Zero;
		foreach ( var body in threat.Bodies ) velocity += body.Velocity * (MathF.Max( 1f, body.Mass ) / mass);
		var closing = velocity - own;
		// Something that was put inside, by a gate or a tool, didn't fly in
		if ( (now - before).Length > closing.Length * Time.Delta * 3f + 5f ) return;

		var place = threat.At - Center;
		var normal = new Vector3( MathF.Pow( place.x / Half.x, 3f ) / Half.x, MathF.Pow( place.y / Half.y, 3f ) / Half.y, MathF.Pow( place.z / Half.z, 3f ) / Half.z );
		normal = WorldRotation * normal.Normal;
		var speed = -closing.Dot( normal );
		if ( speed < ThrowSpeed ) return;

		// A 100 kg prop at 1000 units a second takes 50
		var shot = threat.Bodies[0].GetComponent<RpgProjectile>( true );
		var hit = shot.IsValid() ? shot.ExplosionDamage : Math.Clamp( mass * speed / 2000f, 5f, 500f );
		if ( Take( MathF.Min( hit, Strength ), now ) < hit ) return;

		// A rocket steers itself, so throwing it back does nothing. It bursts on the shell
		if ( shot.IsValid() )
		{
			_blastTime = Time.Now;
			_blastAt = before;
			_blast = shot.ExplosionDamage;
			Explosion.Spawn( new ExplosionEvent
			{
				Source = shot.GameObject,
				Attacker = shot.Instigator.IsValid() ? shot.Instigator.GameObject : null,
				Position = before,
				Rotation = Rotation.Identity,
				Radius = shot.ExplosionRadius,
				Damage = shot.ExplosionDamage,
				ForceScale = 0f
			} );
			shot.GameObject.Destroy();
			return;
		}
		var push = normal * (speed * 1.6f);
		foreach ( var body in threat.Bodies ) Push( body.GameObject, before - now, body.Velocity + push );
		threat.At = ToShield( before );
	}

	/// <summary>
	/// Whoever simulates an object has to change its speed.
	/// </summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void Push( GameObject target, Vector3 back, Vector3 velocity )
	{
		if ( !target.IsValid() || target.IsProxy ) return;
		var body = target.GetComponent<Rigidbody>( true );
		if ( !body.IsValid() ) return;
		target.WorldPosition += back;
		body.Velocity = velocity;
	}

	// ------------------------------------------------------------------ every player

	static readonly Color Good = new Color( 0.15f, 1f, 0.75f );
	static readonly Color Bad = new Color( 1f, 0.25f, 0.06f );
	static readonly string[] HitNames = { "HitA", "HitB", "HitC", "HitD" };

	readonly Vector3[] _hits = new Vector3[4];
	readonly float[] _hitTimes = { -100f, -100f, -100f, -100f };
	int _nextHit;
	float _shown;
	float _spin;
	ModelRenderer _shell;
	ModelRenderer _core;

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void ShowHit( Vector3 place )
	{
		_hits[_nextHit] = place;
		_hitTimes[_nextHit] = Time.Now;
		_nextHit = (_nextHit + 1) % _hits.Length;
	}

	ModelRenderer AddPart( string name, string model )
	{
		var go = new GameObject( GameObject, true, name );
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		var part = go.AddComponent<ModelRenderer>();
		part.Model = Model.Load( "spacebuild/models/fold/" + model + ".vmdl" );
		return part;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		var share = Math.Clamp( Strength / Full, 0f, 1f );
		if ( !_core.IsValid() ) _core = AddPart( "core", "shield_core" );
		_spin = (_spin + Time.Delta * (Up ? 90f : 6f)) % 360f;
		_core.LocalPosition = Vector3.Up * (28f + (Up ? MathF.Sin( Time.Now * 2f ) * 1.5f : 0f));
		_core.LocalRotation = Rotation.FromYaw( _spin );
		_core.Tint = Up ? Color.Lerp( Bad, Good, Math.Clamp( share * 2f, 0f, 1f ) ) : new Color( 0.05f, 0.08f, 0.07f );

		_shown = Math.Clamp( _shown + (Up ? 1.5f : -4f) * Time.Delta, 0f, 1f );
		if ( !_shell.IsValid() )
		{
			if ( _shown <= 0f ) return;
			_shell = AddPart( "shell", "shield_shell" );
			_shell.RenderType = ModelRenderer.ShadowRenderType.Off;
		}
		_shell.GameObject.Enabled = _shown > 0f;
		if ( _shown <= 0f ) return;
		_shell.LocalPosition = Center;
		_shell.LocalScale = Half;
		_shell.Attributes.Set( "Strength", share );
		_shell.Attributes.Set( "Shown", _shown );
		_shell.Attributes.Set( "HalfSize", Half );
		_shell.Attributes.Set( "WaveSize", MathF.Max( 120f, Half.Length * 0.6f ) );
		for ( int i = 0; i < _hits.Length; i++ )
		{
			var at = FromShield( _hits[i] );
			_shell.Attributes.Set( HitNames[i], new Vector4( at.x, at.y, at.z, Time.Now - _hitTimes[i] ) );
		}
	}
}

/// <summary>
/// On a breakable prop of a shielded ship. The prop calls this right before it loses health, so it gets back what the shield takes.
/// </summary>
[Hide]
public sealed class SbShieldedProp : Component
{
	Prop _prop;

	/// <summary>
	/// Host only.
	/// </summary>
	public static void Add( GameObject part )
	{
		// Devices ask the shield themselves
		if ( part.GetComponent<SbDevice>( true ).IsValid() || part.GetComponent<SbShieldedProp>( true ).IsValid() ) return;
		var prop = part.GetComponent<Prop>( true );
		if ( !prop.IsValid() || prop.Health <= 0f ) return;
		var guard = part.AddComponent<SbShieldedProp>();
		guard.Flags |= ComponentFlags.NotSaved | ComponentFlags.NotNetworked | ComponentFlags.NotCloned;
		guard._prop = prop;
		prop.OnPropTakeDamage += guard.OnHit;
	}

	void OnHit( DamageInfo damage )
	{
		if ( !Networking.IsHost || !_prop.IsValid() ) return;
		_prop.Health += damage.Damage - SbShipShield.Guard( GameObject, damage, damage.Damage );
	}

	protected override void OnDestroy()
	{
		if ( _prop.IsValid() ) _prop.OnPropTakeDamage -= OnHit;
	}
}
