/// <summary>
/// Runs Spacebuild. One of these is made automatically as soon as a scene has a planet, a star or a device.
/// The host simulates resources and life support once a second. Every machine applies gravity to what it owns.
/// Ported from lua/caf/addons/server/spacebuild.lua.
/// </summary>
[Hide]
public sealed class SbWorld : Component
{
	const float ThinkInterval = 1f;
	const float GravityInterval = 0.25f;

	/// <summary>
	/// Objects this hot burn up, which only happens inside a star.
	/// </summary>
	const float BurnTemperature = 10000f;

	public SbField Space = new SbField();
	public List<SbPlanet> Planets = new List<SbPlanet>();
	public List<SbStar> Stars = new List<SbStar>();
	public List<SbRegulator> Regulators = new List<SbRegulator>();
	public List<SbPart> Parts = new List<SbPart>();
	public List<SbLink> Links = new List<SbLink>();
	public List<Collider> Water = new List<Collider>();

	TimeSince _sinceThink = 0f;
	TimeSince _sinceGravity = 0f;
	TimeSince _sinceBodies = 0f;
	readonly Dictionary<Rigidbody, float> _naturalGravity = new Dictionary<Rigidbody, float>();
	readonly Dictionary<Rigidbody, float> _appliedGravity = new Dictionary<Rigidbody, float>();

	/// <summary>
	/// True on a map with a planet or star. Without one there's no space, so nobody needs a suit.
	/// </summary>
	public bool HasSpace => Planets.Count > 0 || Stars.Count > 0;

	/// <summary>
	/// The Spacebuild world of a scene, made on first use.
	/// </summary>
	public static SbWorld For( Scene scene )
	{
		if ( !scene.IsValid() || scene.IsEditor ) return null;
		var world = scene.GetAllComponents<SbWorld>().FirstOrDefault();
		if ( world.IsValid() ) return world;

		var go = new GameObject( true, "Spacebuild" );
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		world = go.AddComponent<SbWorld>();
		world.Collect();
		return world;
	}

	/// <summary>
	/// Refresh the lists of everything Spacebuild cares about.
	/// </summary>
	public void Collect()
	{
		Planets = Scene.GetAllComponents<SbPlanet>().ToList();
		Stars = Scene.GetAllComponents<SbStar>().ToList();
		Regulators = Scene.GetAllComponents<SbRegulator>().ToList();
		Parts = Scene.GetAllComponents<SbPart>().ToList();
		Links = Scene.GetAllComponents<SbLink>().ToList();
		Water = Scene.GetAllComponents<Collider>().Where( x => x.Tags.Has( "water" ) ).ToList();

		var rules = Scene.GetAllComponents<SbRules>().FirstOrDefault();
		SbAir.Settings.Infinite = rules.IsValid() && rules.InfiniteAir;
	}

	protected override void OnFixedUpdate()
	{
		if ( _sinceGravity > GravityInterval )
		{
			_sinceGravity = 0f;
			ApplyPlayerGravity();
		}

		if ( _sinceBodies > ThinkInterval )
		{
			_sinceBodies = 0f;
			if ( !Networking.IsHost ) Collect();
			ApplyBodyGravity();
		}

		if ( _sinceThink > ThinkInterval )
		{
			_sinceThink = 0f;
			if ( Networking.IsHost ) Think();
		}
	}

	/// <summary>
	/// One second of simulation, on the host.
	/// </summary>
	public void Think()
	{
		Collect();

		foreach ( var link in Links ) link.HostThink();

		foreach ( var regulator in Regulators )
			regulator.Field.Parent = FindField( regulator.WorldPosition, regulator );

		foreach ( var part in Parts.ToList() )
		{
			if ( !part.IsValid() ) continue;
			part.Prepare();
			part.Environment = HasSpace ? FindField( part.WorldPosition, part ) : null;
			part.BeforeThink();
			if ( !part.IsValid() ) continue;
			part.Think();
			if ( part.IsValid() ) part.UpdateReadout();
		}

		UpdateSuits();
		if ( Stars.Count > 0 ) BurnObjects();
	}

	/// <summary>
	/// What environment a position is in. Regulators skip themselves, so they find what's around them.
	/// Regulators on any of the ignored objects are skipped too.
	/// </summary>
	public SbField FindField( Vector3 position, Component skip = null, List<GameObject> ignored = null )
	{
		var best = Space;

		foreach ( var planet in Planets )
		{
			if ( !planet.IsValid() || planet == skip ) continue;
			if ( planet.Field.Contains( position ) && planet.Field.Beats( best, position ) ) best = planet.Field;
		}

		// A planet shields you from the star it's in
		if ( best.IsSpace )
		{
			foreach ( var star in Stars )
			{
				if ( !star.IsValid() || star == skip ) continue;
				if ( star.Field.Contains( position ) && star.Field.Beats( best, position ) ) best = star.Field;
			}
		}

		foreach ( var regulator in Regulators )
		{
			if ( !regulator.IsValid() || regulator == skip ) continue;
			if ( ignored != null && ignored.Contains( regulator.GameObject.Root ) ) continue;
			if ( regulator.Field.Contains( position ) && regulator.Field.Beats( best, position ) ) best = regulator.Field;
		}

		return best;
	}

	/// <summary>
	/// Which way the light comes from, for a map with a sun in the sky instead of a star.
	/// </summary>
	Vector3 SkySunDirection()
	{
		var sun = Scene.GetAllComponents<DirectionalLight>().FirstOrDefault();
		return sun.IsValid() ? -sun.WorldRotation.Forward : Vector3.Up;
	}

	/// <summary>
	/// Directions towards every sun that isn't blocked, from a position.
	/// </summary>
	public List<Vector3> VisibleSuns( Vector3 position, GameObject ignore )
	{
		var found = new List<Vector3>();
		var directions = new List<Vector3>();
		foreach ( var star in Stars )
		{
			if ( star.IsValid() ) directions.Add( (star.WorldPosition - position).Normal );
		}
		if ( directions.Count == 0 ) directions.Add( SkySunDirection() );

		foreach ( var direction in directions )
		{
			var trace = Scene.Trace.Ray( position, position + direction * 4096f ).WithoutTags( "water", "trigger" );
			if ( ignore.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( ignore );
			if ( !trace.Run().Hit ) found.Add( direction );
		}
		return found;
	}

	/// <summary>
	/// Temperature at an object, in kelvin.
	/// </summary>
	public float TemperatureAt( GameObject target, SbField field )
	{
		var position = target.WorldPosition + Vector3.Up * 16f;
		var planet = field.IsPlanet || (field.Kind == SbFieldKind.Gravity && field.Planet != null);
		var sunlit = planet && VisibleSuns( position, target ).Count > 0;
		return field.TemperatureAt( position, sunlit );
	}

	/// <summary>
	/// How far under water something is: 0 dry, 1 feet, 2 waist, 3 completely.
	/// </summary>
	public int WaterLevel( Vector3 bottom, float height )
	{
		if ( Water.Count == 0 ) return 0;
		var level = 0;
		if ( InWater( bottom + Vector3.Up * height * 0.1f ) ) level++;
		if ( InWater( bottom + Vector3.Up * height * 0.5f ) ) level++;
		if ( InWater( bottom + Vector3.Up * height * 0.9f ) ) level++;
		return level;
	}

	bool InWater( Vector3 position )
	{
		foreach ( var collider in Water )
		{
			var box = collider as BoxCollider;
			if ( !box.IsValid() ) continue;
			var local = box.WorldTransform.PointToLocal( position ) - box.Center;
			var half = box.Scale * 0.5f;
			if ( MathF.Abs( local.x ) <= half.x && MathF.Abs( local.y ) <= half.y && MathF.Abs( local.z ) <= half.z ) return true;
		}
		return false;
	}

	/// <summary>
	/// The object with gravity plating under a position, if there is one.
	/// </summary>
	GameObject PlatingUnder( Vector3 position, GameObject target )
	{
		var trace = Scene.Trace.Ray( position + Vector3.Up * 8f, position - Vector3.Up * 512f )
			.IgnoreGameObjectHierarchy( target ).WithoutTags( "water", "trigger", "player" ).Run();
		if ( !trace.Hit || !trace.GameObject.IsValid() ) return null;
		var root = SbShip.PartOf( trace.GameObject );
		return root.GetComponent<SbGravPlate>().IsValid() ? root : null;
	}

	/// <summary>
	/// Gravity where a player is, counting gravity plating under them.
	/// </summary>
	float GravityAt( Vector3 position, GameObject target )
	{
		var gravity = FindField( position ).Gravity;
		if ( gravity > 0f ) return gravity;
		return PlatingUnder( position, target ) != null ? 1f : 0f;
	}

	/// <summary>
	/// Gravity for a prop or device. A ship doesn't feel its own regulators or plating, or it would fall forever.
	/// </summary>
	float BodyGravityAt( Rigidbody body, Dictionary<GameObject, List<GameObject>> builds )
	{
		var position = body.WorldPosition;
		var root = body.GameObject.Root;
		var field = FindField( position );
		var plating = field.Gravity > 0f ? null : PlatingUnder( position, root );
		if ( plating == null && !(field.Source is SbRegulator) ) return field.Gravity;

		List<GameObject> build;
		if ( !builds.TryGetValue( root, out build ) )
		{
			var linked = new LinkedGameObjectBuilder();
			linked.AddConnected( root );
			build = linked.Objects;
			foreach ( var part in build ) builds[part] = build;
		}

		var gravity = FindField( position, null, build ).Gravity;
		if ( gravity > 0f ) return gravity;
		if ( plating == null ) plating = PlatingUnder( position, root );
		return plating != null && !build.Contains( plating.Root ) ? 1f : 0f;
	}

	void SetGravity( Rigidbody body, float gravity )
	{
		// If something else changed the scale since we last did, like the inflator tool, that's its new natural scale
		var current = body.GravityScale;
		float applied;
		if ( !_appliedGravity.TryGetValue( body, out applied ) || MathF.Abs( applied - current ) > 0.0001f )
			_naturalGravity[body] = current;

		var scale = _naturalGravity[body] * gravity;
		_appliedGravity[body] = scale;
		if ( MathF.Abs( scale - current ) > 0.0001f )
		{
			body.GravityScale = scale;
			body.Sleeping = false;
		}
	}

	void ApplyPlayerGravity()
	{
		if ( !HasSpace ) return;

		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || !player.Controller.IsValid() || !player.Controller.Body.IsValid() ) return;

		SetGravity( player.Controller.Body, GravityAt( player.WorldPosition, player.GameObject ) );

		// Nobody flies through space for free
		var rules = Scene.GetAllComponents<SbRules>().FirstOrDefault();
		var blocked = !rules.IsValid() || rules.BlockSpaceNoclip;
		if ( blocked && player.IsNoclipping && !Networking.IsHost && FindField( player.WorldPosition ).IsSpace )
			ConsoleSystem.Run( "noclip" );
	}

	void ApplyBodyGravity()
	{
		if ( !HasSpace ) return;

		var builds = new Dictionary<GameObject, List<GameObject>>();
		foreach ( var body in Scene.GetAllComponents<Rigidbody>() )
		{
			if ( !body.IsValid() || body.IsProxy || !body.MotionEnabled ) continue;
			if ( body.GameObject.Tags.Has( "player" ) ) continue;
			SetGravity( body, BodyGravityAt( body, builds ) );
		}

		if ( _appliedGravity.Count < 256 ) return;
		foreach ( var body in _appliedGravity.Keys.Where( x => !x.IsValid() ).ToList() )
		{
			_appliedGravity.Remove( body );
			_naturalGravity.Remove( body );
		}
	}

	bool Burns( Vector3 position )
	{
		var field = FindField( position );
		return field.IsStar && field.TemperatureAt( position, true ) > BurnTemperature;
	}

	void BurnObjects()
	{
		foreach ( var body in Scene.GetAllComponents<Rigidbody>().ToList() )
		{
			if ( !body.IsValid() ) continue;
			var root = body.GameObject.Root;

			// A ship made with the Parent tool burns part by part, like a welded one
			var ship = root.GetComponent<SbShip>( true );
			if ( ship.IsValid() )
			{
				foreach ( var part in ship.Parts() )
					if ( Burns( part.WorldPosition ) && !part.GetComponentInChildren<Player>().IsValid() ) part.GameObject.Destroy();
				continue;
			}
			if ( root.Tags.Has( "player" ) || root.Tags.Has( "world" ) || root.GetComponentInChildren<Player>().IsValid() ) continue;
			if ( Burns( body.WorldPosition ) ) root.Destroy();
		}
	}

	void UpdateSuits()
	{
		var suits = Scene.GetAllComponents<SbSuit>().ToList();

		foreach ( var player in Scene.GetAllComponents<Player>().ToList() )
		{
			if ( !player.IsValid() || player.Health < 1f ) continue;
			if ( suits.Any( x => x.IsValid() && x.Wearer == player ) ) continue;

			var go = new GameObject( true, "Spacesuit" );
			var suit = go.AddComponent<SbSuit>();
			suit.Wearer = player;
			go.NetworkSpawn( true, null );
			suits.Add( suit );
		}

		foreach ( var suit in suits )
		{
			if ( !suit.IsValid() ) continue;
			if ( !suit.Wearer.IsValid() || suit.Wearer.Health < 1f )
			{
				suit.GameObject.Destroy();
				continue;
			}
			suit.HostThink( this );
		}
	}

	protected override void OnUpdate()
	{
		SbHud.Draw( this );
	}
}

/// <summary>
/// Optional rules for a map. Put one anywhere in the scene. The Lua version had these as console variables.
/// </summary>
[Title( "Spacebuild Rules" ), Category( "Spacebuild" ), Icon( "rule" )]
public sealed class SbRules : Component
{
	/// <summary>
	/// Planets never run out of air. This was SB_StaticEnvironment.
	/// </summary>
	[Property] public bool InfiniteAir { get; set; }

	/// <summary>
	/// Turns noclip off for guests in open space. This was SB_NoClip.
	/// </summary>
	[Property] public bool BlockSpaceNoclip { get; set; } = true;

	/// <summary>
	/// Whether a fusion reactor full of energy takes the base with it. This was LS_AllowNukeEffect.
	/// </summary>
	[Property] public bool AllowReactorMeltdown { get; set; } = true;

	/// <summary>
	/// Devices get worse in three stages as they lose health: worn, damaged and critical. Off is how Spacebuild 3
	/// did it, where most devices only cared about being below half.
	/// </summary>
	[Property] public bool DamageStages { get; set; } = true;

	/// <summary>
	/// How hard the stages hit. 0 has no effect, 1 is normal and 2 is twice as bad.
	/// </summary>
	[Property, Range( 0f, 2f ), Step( 0.1f )] public float DamageSeverity { get; set; } = 1f;
}
