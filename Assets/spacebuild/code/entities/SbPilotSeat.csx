/// <summary>
/// A seat that flies the ship it's on, parented or welded. It turns and pushes the ship directly, so it needs no
/// thrusters, only energy. Works like SBEP's advanced gyropod with a seat linked to it.
/// </summary>
[Title( "Pilot Seat" ), Category( "Spacebuild" ), Icon( "flight" )]
public sealed class SbPilotSeat : SbDevice
{
	/// <summary>
	/// In km/h.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Flight" ), Range( 20, 400 ), Step( 10 )] public float TopSpeed { get; set; } = 200f;

	/// <summary>
	/// In degrees a second.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Flight" ), Range( 5, 120 ), Step( 5 )] public float TurnSpeed { get; set; } = 45f;

	/// <summary>
	/// Turn towards where the pilot looks. Without it A and D turn the ship.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Flight" )] public bool MouseSteering { get; set; } = true;

	/// <summary>
	/// Keep the ship upright. The pilot switches it with Reload.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Flight" )] public bool AutoLevel { get; set; } = true;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Pilot" )]
	public SignalOutput PilotOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Speed" )]
	public SignalOutput SpeedOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Ship Mass" )]
	public SignalOutput MassOutput { get; set; } = new SignalOutput();

	// What the instruments show
	[Sync( SyncFlags.FromHost )] public float Speed { get; set; }
	[Sync( SyncFlags.FromHost )] public float ShipMass { get; set; }
	[Sync( SyncFlags.FromHost )] public float Energy { get; set; }
	[Sync( SyncFlags.FromHost )] public float EnergyCapacity { get; set; }
	[Sync( SyncFlags.FromHost )] public string Problem { get; set; } = "";

	/// <summary>
	/// One unit a second in km/h. A unit is an inch.
	/// </summary>
	public const float ToKmh = 0.09144f;

	// Every second. Pushing costs more the heavier the ship is
	const float IdleEnergy = 10f;
	const float MassEnergy = 0.01f;

	// Holding a ship up costs this much of what full thrust does
	const float LiftEffort = 0.25f;

	// Seconds to reach top speed, and to reach full turn speed
	const float SpeedTime = 2f;
	const float TurnTime = 0.4f;

	// How far to look away before the ship turns, and where it turns at full speed. In degrees
	const float LookDead = 4f;
	const float LookFull = 40f;

	// Braking with nobody in the seat, compared to with a pilot
	const float GentleBrake = 0.25f;

	// Time to look around after sitting down
	const float LookDelay = 1.5f;

	List<Rigidbody> _bodies = new List<Rigidbody>();
	BaseChair _chair;
	Player _pilot;
	TimeSince _sincePilot = 0f;
	float _nextBodies;
	float _effort;
	int _ticks;
	bool _wanted;
	bool _frozen;
	Vector3 _signalMove;
	Vector3 _signalTurn;

	protected override float BaseMass => 60f;
	protected override float BaseHealth => 200f;

	// Use sits down
	protected override bool IsUsable => false;
	protected override Component.IPressable PressInstead => GetComponent<BaseChair>();
	protected override string LoopSound => Active ? SbSounds.Regulator : null;
	protected override float LoopPitch => 0.8f + MathF.Min( Speed / MathF.Max( TopSpeed, 1f ), 1.2f ) * 0.6f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Oxygen };

	protected override string StateText
	{
		get
		{
			var text = !Active ? "Off" : _pilot.IsValid() ? "Flying" : "Holding position";
			return Problem.Length > 0 ? text + "\n" + Problem : text;
		}
	}

	/// <summary>
	/// The player in the seat, or null. Works for every player.
	/// </summary>
	public Player Pilot => GetComponentInChildren<Player>();

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	[SignalInput.Bool( Id = "Level" ), Title( "Level" )]
	public void LevelSignal( bool value ) => AutoLevel = value;

	// From -1 to 1, on top of what the pilot does
	[SignalInput( Id = "Forward" ), Title( "Forward" )]
	public void ForwardSignal( float amount ) => _signalMove.x = Math.Clamp( amount, -1f, 1f );

	[SignalInput( Id = "Right" ), Title( "Right" )]
	public void RightSignal( float amount ) => _signalMove.y = -Math.Clamp( amount, -1f, 1f );

	[SignalInput( Id = "Up" ), Title( "Up" )]
	public void UpSignal( float amount ) => _signalMove.z = Math.Clamp( amount, -1f, 1f );

	[SignalInput( Id = "RollRight" ), Title( "Roll Right" )]
	public void RollSignal( float amount ) => _signalTurn.x = Math.Clamp( amount, -1f, 1f );

	[SignalInput( Id = "PitchDown" ), Title( "Pitch Down" )]
	public void PitchSignal( float amount ) => _signalTurn.y = Math.Clamp( amount, -1f, 1f );

	[SignalInput( Id = "TurnRight" ), Title( "Turn Right" )]
	public void TurnSignal( float amount ) => _signalTurn.z = -Math.Clamp( amount, -1f, 1f );

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
			case "Level": LevelSignal( value > 0f ); return true;
			case "Forward": ForwardSignal( value ); return true;
			case "Right": RightSignal( value ); return true;
			case "Up": UpSignal( value ); return true;
			case "RollRight": RollSignal( value ); return true;
			case "PitchDown": PitchSignal( value ); return true;
			case "TurnRight": TurnSignal( value ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	protected override void OnStart()
	{
		base.OnStart();
		_wanted = Active;
	}

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, 0f );
		Holder.AddResource( SbRes.Oxygen, 0f );
		Holder.AddResource( SbRes.Water, 0f );
		Holder.AddResource( SbRes.Nitrogen, 0f );
	}

	// ------------------------------------------------------------------ switching

	public override void SetActive( bool active )
	{
		if ( active ) TurnOn();
		else TurnOff();
	}

	public override void TurnOn()
	{
		_wanted = true;
		if ( Active ) return;
		if ( Amount( SbRes.Energy ) < IdleEnergy )
		{
			Problem = NoEnergy;
			return;
		}

		// Two seats would fight over the same ship
		FindBodies();
		foreach ( var other in Scene.GetAllComponents<SbPilotSeat>().ToList() )
			if ( other != this && other.Active && _bodies.Contains( SbShip.BodyOf( other.GameObject ) ) ) other.TurnOff();

		Problem = "";
		_effort = 0f;
		_ticks = 0;
		Active = true;
		PlaySound( SbSounds.Click );
	}

	public override void TurnOff()
	{
		_wanted = false;
		Problem = "";
		if ( !Active ) return;
		Active = false;
		PlaySound( SbSounds.Click );
	}

	string NoEnergy => Holder.Capacity( SbRes.Energy ) > 0f ? "Out of energy" : "No energy. Link it to a node with a battery";

	// ------------------------------------------------------------------ host, once a second

	public override void Think()
	{
		Energy = Amount( SbRes.Energy );
		EnergyCapacity = Holder.Capacity( SbRes.Energy );

		if ( Active )
		{
			var effort = _ticks > 0 ? _effort / _ticks : 0f;
			_effort = 0f;
			_ticks = 0;
			var need = MathF.Ceiling( IdleEnergy + effort * ShipMass * MassEnergy );
			if ( Consume( SbRes.Energy, need ) < need )
			{
				Active = false;
				Problem = NoEnergy;
				PlaySound( SbSounds.Refuse );
			}
			else Problem = _frozen ? "The ship is frozen" : "";
		}
		else if ( _wanted )
		{
			// It carries on when the power's back, but never by itself with nobody in it
			if ( !_pilot.IsValid() ) TurnOff();
			else TurnOn();
		}

		Send( nameof( OnOutput ), OnOutput, Active );
		Send( nameof( PilotOutput ), PilotOutput, _pilot.IsValid() );
		Send( nameof( SpeedOutput ), SpeedOutput, Speed );
		Send( nameof( MassOutput ), MassOutput, ShipMass );
	}

	// ------------------------------------------------------------------ host, every tick

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Time.Now >= _nextBodies ) FindBodies();
		UpdatePilot();
		Fly( Time.Delta );
	}

	/// <summary>
	/// Everything that moves with the seat. Thrusters and wheels welded to a parented ship have bodies of their own.
	/// </summary>
	void FindBodies()
	{
		_nextBodies = Time.Now + 0.5f;
		_bodies.Clear();
		_frozen = false;
		var mass = 0f;
		foreach ( var part in SbShip.Welded( GameObject ) )
		{
			var body = SbShip.BodyOf( part );
			if ( !body.IsValid() || !body.Active || _bodies.Contains( body ) ) continue;
			_bodies.Add( body );
			mass += SbShip.MassOf( body );
			if ( !body.MotionEnabled ) _frozen = true;
		}
		ShipMass = MathF.Round( mass );
	}

	void UpdatePilot()
	{
		var pilot = Pilot;
		if ( pilot != null && !pilot.IsValid() ) pilot = null;
		if ( pilot == _pilot ) return;
		var left = pilot == null;
		if ( left && _pilot.IsValid() )
		{
			var body = SbShip.BodyOf( GameObject );
			if ( body.IsValid() ) KeepSpeed( _pilot.GameObject, body.Velocity );
		}
		_pilot = pilot;
		_sincePilot = 0f;
		if ( !left ) TurnOn();
		else if ( IsLanded() ) TurnOff();
	}

	/// <summary>
	/// Whoever gets up moves on with the ship, or it would hit them.
	/// </summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void KeepSpeed( GameObject target, Vector3 velocity )
	{
		if ( !target.IsValid() || target.IsProxy ) return;
		var body = target.GetComponent<Rigidbody>( true );
		if ( body.IsValid() ) body.Velocity = velocity;
	}

	/// <summary>
	/// Whether the ship rests on something. Otherwise it keeps its place when the pilot gets up.
	/// </summary>
	bool IsLanded()
	{
		if ( _frozen ) return true;
		if ( Environment != null && Environment.Gravity <= 0f ) return false;
		var roots = _bodies.Where( x => x.IsValid() ).Select( x => x.GameObject.Root ).Distinct().ToList();
		foreach ( var root in roots )
		{
			var bounds = root.GetBounds();
			var trace = Scene.Trace.Ray( bounds.Center, bounds.Center.WithZ( bounds.Mins.z - 24f ) ).WithoutTags( "player", "trigger", "water" );
			foreach ( var own in roots ) trace = trace.IgnoreGameObjectHierarchy( own );
			if ( trace.Run().Hit ) return true;
		}
		return false;
	}

	static float Key( Player pilot, string action )
	{
		var connection = pilot.Network.Owner;
		if ( connection == null || !connection.Down( action ) ) return 0f;
		float amount;
		return pilot.ActionAmounts != null && pilot.ActionAmounts.TryGetValue( action, out amount ) && amount > 0f ? amount : 1f;
	}

	static float Look( float angle )
	{
		var amount = Math.Clamp( (MathF.Abs( angle ) - LookDead) / (LookFull - LookDead), 0f, 1f );
		return angle < 0f ? -amount : amount;
	}

	/// <summary>
	/// Push and turn the ship for one physics tick. Host only.
	/// </summary>
	public void Fly( float delta )
	{
		_bodies.RemoveAll( x => !x.IsValid() || !x.Active );
		var main = SbShip.BodyOf( GameObject );
		if ( !main.IsValid() || _bodies.Count == 0 )
		{
			Speed = 0f;
			return;
		}

		var mass = 0f;
		var center = Vector3.Zero;
		var velocity = Vector3.Zero;
		foreach ( var body in _bodies )
		{
			var weight = MathF.Max( body.Mass, 0.01f );
			mass += weight;
			center += CenterOf( body ) * weight;
			velocity += body.Velocity * weight;
		}
		center /= mass;
		velocity /= mass;
		Speed = _frozen ? 0f : MathF.Round( velocity.Length * ToKmh );
		if ( !Active || _frozen ) return;

		// x is forward, y is left and z is up. Turning is around those
		var move = _signalMove;
		var turn = _signalTurn;
		if ( _pilot.IsValid() ) ReadPilot( ref move, ref turn );
		if ( move.Length > 1f ) move = move.Normal;
		turn = new Vector3( Math.Clamp( turn.x, -1f, 1f ), Math.Clamp( turn.y, -1f, 1f ), Math.Clamp( turn.z, -1f, 1f ) );

		var rotation = WorldRotation;
		var rate = TurnSpeed * MathF.PI / 180f;
		var spin = turn * rate;
		if ( AutoLevel )
		{
			// Where up is from here. The further off, the faster it comes back
			var up = rotation.Inverse * Vector3.Up;
			if ( up.z < 0f && MathF.Abs( up.y ) < 0.05f && MathF.Abs( up.x ) < 0.9f ) up.y = 1f;
			if ( turn.x == 0f ) spin.x = Math.Clamp( -up.y * 2f, -rate, rate );
			if ( turn.y == 0f ) spin.y = Math.Clamp( up.x * 2f, -rate, rate );
		}

		// A damaged seat pushes and turns less
		var power = 1f - Loss( 0f, 0.4f, 0.7f );
		var push = rotation * move * (TopSpeed / ToKmh) - velocity;
		var most = TopSpeed / ToKmh / SpeedTime * power * delta;

		// Easy on people standing in it once nobody holds the controls
		if ( !_pilot.IsValid() && move.Length < 0.01f ) most *= GentleBrake;
		if ( push.Length > most ) push = push.Normal * most;
		var twist = rotation * spin - main.AngularVelocity;
		var mostTwist = rate / TurnTime * power * delta;
		if ( twist.Length > mostTwist ) twist = twist.Normal * mostTwist;

		var gravity = Scene.PhysicsWorld.Gravity;
		var lifted = 0f;
		foreach ( var body in _bodies )
		{
			var change = push + Vector3.Cross( twist, CenterOf( body ) - center );
			if ( body.Gravity )
			{
				change -= gravity * body.GravityScale * delta;
				lifted = MathF.Max( lifted, MathF.Min( MathF.Abs( body.GravityScale ), 2f ) );
			}

			// Nothing to do for a ship that floats still
			if ( change.Length < 0.001f && twist.Length < 0.00001f ) continue;
			body.Sleeping = false;
			body.Velocity += change;
			body.AngularVelocity += twist;
		}

		_effort += MathF.Max( push.Length / most, move.Length ) + twist.Length / mostTwist * 0.25f + lifted * LiftEffort;
		_ticks++;
	}

	static Vector3 CenterOf( Rigidbody body ) => body.WorldPosition + body.WorldRotation * body.MassCenter;

	void ReadPilot( ref Vector3 move, ref Vector3 turn )
	{
		var forward = Key( _pilot, "Forward" ) - Key( _pilot, "Backward" );
		var left = Key( _pilot, "Left" ) - Key( _pilot, "Right" );
		move.z += Key( _pilot, "Jump" ) - Key( _pilot, "Duck" );

		if ( Key( _pilot, "Run" ) > 0f )
		{
			turn.x -= left;
			turn.y += forward;
		}
		else
		{
			move.x += forward;
			if ( MouseSteering ) move.y += left;
			else turn.z += left;
		}

		var connection = _pilot.Network.Owner;
		if ( connection != null && connection.Pressed( "Reload" ) )
		{
			AutoLevel = !AutoLevel;
			PlaySound( SbSounds.Click );
		}

		if ( !MouseSteering || _sincePilot < LookDelay || Key( _pilot, "Walk" ) > 0f || !_pilot.Controller.IsValid() ) return;
		var look = _pilot.Controller.EyeAngles;
		turn.y += Look( look.pitch );
		turn.z += Look( look.yaw );
	}

	// ------------------------------------------------------------------ out of health

	protected override void OnDestroyedByDamage()
	{
		// The pilot is a child of the seat and would be deleted with it
		var pilot = Pilot;
		if ( pilot.IsValid() ) pilot.GameObject.SetParent( null, true );
		base.OnDestroyedByDamage();
	}
}
