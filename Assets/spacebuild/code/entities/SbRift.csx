//
// Rift Gates and what goes with them. New in this port.
//

public enum SbRiftState
{
	Closed,
	Charging,
	Open
}

/// <summary>
/// A gate that opens a way to another one. Players, props and whole ships go through, in both directions.
/// </summary>
[Title( "Rift Gate" ), Category( "Spacebuild" ), Icon( "door_sliding" )]
public sealed class SbRiftGate : SbDevice
{
	/// <summary>
	/// How much bigger than the small gate this one is.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost )] public float Size { get; set; } = 1f;

	/// <summary>
	/// What other gates call this one.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Gate" )] public string GateName { get; set; } = "";

	/// <summary>
	/// Other gates don't see this one and can't open a way to it.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Gate" )] public bool Locked { get; set; }

	/// <summary>
	/// It closes by itself after this many seconds.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Gate" ), Range( 10, 120 ), Step( 5 )] public float OpenTime { get; set; } = 45f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Open" )]
	public SignalOutput OpenOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Charging" )]
	public SignalOutput ChargingOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Incoming" )]
	public SignalOutput IncomingOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Travelers" )]
	public SignalOutput TravelersOutput { get; set; } = new SignalOutput();

	[Sync( SyncFlags.FromHost )] public SbRiftState State { get; set; }
	[Sync( SyncFlags.FromHost )] public SbRiftGate Target { get; set; }

	/// <summary>
	/// The other gate opened this way and pays for it.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool Incoming { get; set; }

	public const float ChargeTime = 4f;

	// Opening costs this much plus more for every unit of distance. Keeping it open costs this much a second
	const float OpenEnergy = 400f;
	const float DistanceEnergy = 0.04f;
	const float HoldEnergy = 20f;

	// The opening of a small gate: half its width from the floor to the tip, its height, and where its floor is.
	// The models are made from the same numbers.
	static readonly float[] Widths = { 36f, 43f, 48f, 51.5f, 54f, 54.5f, 53.5f, 51f, 47f, 42f, 36f, 29f, 21.5f, 14f, 7f };
	const float High = 150f;
	const float Floor = 6f;

	/// <summary>
	/// Something near the open gate: one object or a ship, and which side of the sheet its middle is on.
	/// </summary>
	sealed class Traveler
	{
		public List<Rigidbody> Bodies;
		public float Side;
		public bool Fits;
		public bool Warned;
		public float Seen;
	}

	readonly Dictionary<Guid, Traveler> _near = new Dictionary<Guid, Traveler>();
	float _nextLook;
	float _stateEnds;
	int _travelers;
	int _wanted;
	SbRiftGate _last;

	protected override float BaseMass => Size > 1f ? 6000f : 400f;
	protected override float BaseHealth => Size > 1f ? 3000f : 600f;
	protected override string UseIcon => State == SbRiftState.Closed ? "door_open" : "door_front";
	protected override List<string> ShownResources => new List<string> { SbRes.Energy };
	protected override string LoopSound => State == SbRiftState.Closed ? null : State == SbRiftState.Charging ? SbSounds.RiftCharge : SbSounds.Regulator;
	protected override float LoopPitch => State == SbRiftState.Charging ? 0.7f + Math.Clamp( _shownSince / ChargeTime, 0f, 1f ) * 0.8f : 0.55f;

	public override string DisplayName => string.IsNullOrEmpty( GateName ) ? Title : GateName;

	/// <summary>
	/// What it's doing, in words.
	/// </summary>
	public string StateLine
	{
		get
		{
			if ( State == SbRiftState.Closed ) return "Closed";
			var other = Target.IsValid() ? Target.DisplayName : "nowhere";
			return (State == SbRiftState.Charging ? "Charging, " : "Open, ") + (Incoming ? "from " : "to ") + other;
		}
	}

	protected override string StateText => StateLine;

	[SignalInput.Bool( Default = true, Id = "Open" ), Title( "Open" )]
	public void OpenSignal( bool value )
	{
		if ( !value ) Close();
		else if ( State == SbRiftState.Closed ) TryOpen( Wanted() );
	}

	/// <summary>
	/// Which gate Open goes to: its number in the console's list, from 1. 0 is the last one used.
	/// </summary>
	[SignalInput.Analog( Id = "Destination" ), Title( "Destination" )]
	public void DestinationSignal( float value ) => _wanted = (int)value;

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "Open": OpenSignal( value > 0f ); return true;
			case "Destination": DestinationSignal( value ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, 0f );
	}

	protected override void OnStart()
	{
		base.OnStart();
		if ( Networking.IsHost ) NameIt();
	}

	/// <summary>
	/// Every gate gets a name of its own, also a pasted one. Host only.
	/// </summary>
	void NameIt()
	{
		var others = Scene.GetAllComponents<SbRiftGate>().Where( x => x != this ).Select( x => x.GateName ).ToList();
		if ( !string.IsNullOrEmpty( GateName ) && !others.Contains( GateName ) ) return;
		var start = GateName;
		if ( string.IsNullOrEmpty( start ) )
		{
			var field = World.FindField( WorldPosition );
			start = field != null && !string.IsNullOrEmpty( field.Name ) ? field.Name : "Gate";
		}
		else
		{
			// A copy of "Europa 2" is "Europa 3", not "Europa 2 1"
			var cut = start.LastIndexOf( ' ' );
			int old;
			if ( cut > 0 && int.TryParse( start.Substring( cut + 1 ), out old ) ) start = start.Substring( 0, cut );
		}
		var number = 1;
		while ( others.Contains( start + " " + number.ToString() ) ) number++;
		GateName = start + " " + number.ToString();
	}

	// ------------------------------------------------------------------ opening

	/// <summary>
	/// Every gate this one can open a way to, by name.
	/// </summary>
	public List<SbRiftGate> Destinations() => Scene.GetAllComponents<SbRiftGate>().Where( x => x != this && !x.Locked ).OrderBy( x => x.DisplayName ).ToList();

	SbRiftGate Wanted()
	{
		var gates = Destinations();
		if ( _wanted >= 1 ) return _wanted <= gates.Count ? gates[_wanted - 1] : null;
		return _last.IsValid() && gates.Contains( _last ) ? _last : gates.FirstOrDefault();
	}

	float CostFactor => (Size > 1f ? 4f : 1f) * (1f + Loss( 0.15f, 0.4f, 0.8f ));

	/// <summary>
	/// The energy it takes to open a way there.
	/// </summary>
	public float CostTo( SbRiftGate other ) => MathF.Round( (OpenEnergy + (other.WorldPosition - WorldPosition).Length * DistanceEnergy) * CostFactor );

	/// <summary>
	/// Why it can't open a way there, or an empty text when it can. Host only.
	/// </summary>
	public string ProblemWith( SbRiftGate other )
	{
		if ( State != SbRiftState.Closed ) return "Already in use";
		if ( !other.IsValid() || other == this || other.Locked ) return "No such gate";
		if ( other.State != SbRiftState.Closed ) return "Busy";
		if ( Amount( SbRes.Energy ) < CostTo( other ) ) return "Not enough energy";
		return "";
	}

	/// <summary>
	/// Start opening a way to another gate. Host only.
	/// </summary>
	public bool TryOpen( SbRiftGate other )
	{
		if ( ProblemWith( other ).Length > 0 )
		{
			PlaySound( SbSounds.Refuse );
			return false;
		}
		Consume( SbRes.Energy, CostTo( other ) );
		_last = other;
		Enter( SbRiftState.Charging, other, false );
		other.Enter( SbRiftState.Charging, this, true );
		return true;
	}

	/// <summary>
	/// Close the way, from either end. Host only.
	/// </summary>
	public void Close()
	{
		var other = Target;
		if ( State == SbRiftState.Closed ) return;
		Enter( SbRiftState.Closed, null, false );
		if ( other.IsValid() && other.Target == this ) other.Close();
	}

	void Enter( SbRiftState state, SbRiftGate other, bool incoming )
	{
		if ( state == SbRiftState.Open ) PlaySound( SbSounds.RiftOpen );
		else if ( state == SbRiftState.Closed && State == SbRiftState.Open ) PlaySound( SbSounds.RiftClose );
		State = state;
		Target = other;
		Incoming = incoming;
		Active = state != SbRiftState.Closed;
		_stateEnds = Time.Now + (state == SbRiftState.Charging ? ChargeTime : OpenTime);
		_near.Clear();
		_nextLook = 0f;
		if ( state == SbRiftState.Charging ) _travelers = 0;
	}

	protected override void OnUsed( Player player )
	{
		if ( State == SbRiftState.Closed ) TryOpen( Wanted() );
		else Close();
	}

	public override void SetActive( bool active ) => OpenSignal( active );

	public override void Think()
	{
		if ( State == SbRiftState.Open && !Incoming )
		{
			var need = MathF.Round( HoldEnergy * CostFactor );
			if ( Consume( SbRes.Energy, need ) < need || (Stage >= 3 && Fails( 0.1f )) )
			{
				PlaySound( SbSounds.Warning );
				Close();
			}
		}
		Send( nameof( OpenOutput ), OpenOutput, State == SbRiftState.Open );
		Send( nameof( ChargingOutput ), ChargingOutput, State == SbRiftState.Charging );
		Send( nameof( IncomingOutput ), IncomingOutput, State != SbRiftState.Closed && Incoming );
		Send( nameof( TravelersOutput ), TravelersOutput, _travelers );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || State == SbRiftState.Closed ) return;
		if ( !Target.IsValid() || Target.Target != this )
		{
			Close();
			return;
		}
		if ( !Incoming && Time.Now >= _stateEnds )
		{
			if ( State == SbRiftState.Open )
			{
				Close();
				return;
			}
			var other = Target;
			Enter( SbRiftState.Open, other, false );
			other.Enter( SbRiftState.Open, this, true );
		}
		if ( State == SbRiftState.Open ) Watch();
	}

	// ------------------------------------------------------------------ travel

	/// <summary>
	/// Half the width of the opening of a small gate at this height above its floor, or 0 outside it.
	/// </summary>
	static float HalfWidth( float height )
	{
		var at = height / High * (Widths.Length - 1);
		if ( at < 0f || at > Widths.Length - 1 ) return 0f;
		var i = Math.Min( (int)at, Widths.Length - 2 );
		return Widths[i] + (Widths[i + 1] - Widths[i]) * (at - i);
	}

	/// <summary>
	/// A place seen from this gate, in units of a small one: forward, left, and up from the floor.
	/// </summary>
	Vector3 ToGate( Vector3 position ) => WorldRotation.Inverse * (position - WorldPosition) / Size - Vector3.Up * Floor;

	Vector3 FromGate( Vector3 place ) => WorldPosition + WorldRotation * ((place + Vector3.Up * Floor) * Size);

	/// <summary>
	/// Everything that moves together with a body, through any kind of joint. Null if part of it can't move or is a gate in use.
	/// </summary>
	List<Rigidbody> Group( Rigidbody start )
	{
		var found = new List<Rigidbody>();
		var waiting = new List<Rigidbody> { start };
		while ( waiting.Count > 0 )
		{
			var body = waiting[waiting.Count - 1];
			waiting.RemoveAt( waiting.Count - 1 );
			if ( !body.IsValid() || found.Contains( body ) ) continue;
			if ( !body.MotionEnabled ) return null;
			found.Add( body );
			foreach ( var gate in body.GetComponentsInChildren<SbRiftGate>( true ) )
				if ( gate == this || gate == Target ) return null;
			foreach ( var joint in body.Joints )
			{
				if ( !joint.IsValid() || !joint.Enabled ) continue;
				waiting.Add( SbShip.BodyOf( joint.GameObject ) );
				if ( joint.Body.IsValid() ) waiting.Add( SbShip.BodyOf( joint.Body ) );
			}
		}
		return found;
	}

	static Vector3 Middle( List<Rigidbody> bodies )
	{
		var sum = Vector3.Zero;
		var mass = 0f;
		foreach ( var body in bodies )
		{
			var weight = MathF.Max( body.Mass, 1f );
			sum += (SbShip.IsPlayers( body ) ? body.WorldPosition + Vector3.Up * 36f : body.WorldTransform.PointToWorld( body.MassCenter )) * weight;
			mass += weight;
		}
		return sum / mass;
	}

	/// <summary>
	/// Look for things around the gate now and then. Going through all joints every tick would be slow.
	/// </summary>
	void Look()
	{
		var reach = 400f * Size;
		var done = new List<Rigidbody>();
		foreach ( var body in Scene.GetAllComponents<Rigidbody>().ToList() )
		{
			if ( done.Contains( body ) || (body.WorldPosition - WorldPosition).Length > reach ) continue;
			// Someone in a seat goes with the seat
			if ( body.GameObject.Parent.IsValid() && !(body.GameObject.Parent is Scene) ) continue;
			var bodies = Group( body );
			if ( bodies == null ) continue;
			done.AddRange( bodies );
			var id = bodies.Select( x => x.Id ).Min();
			Traveler traveler;
			if ( !_near.TryGetValue( id, out traveler ) )
			{
				traveler = new Traveler { Side = ToGate( Middle( bodies ) ).x };
				_near[id] = traveler;
			}
			traveler.Bodies = bodies;
			traveler.Seen = Time.Now;
			traveler.Fits = FitsTarget( bodies );
		}
		foreach ( var id in _near.Keys.ToList() ) if ( Time.Now - _near[id].Seen > 1f ) _near.Remove( id );
	}

	void Watch()
	{
		if ( Time.Now >= _nextLook )
		{
			_nextLook = Time.Now + 0.2f;
			Look();
		}
		foreach ( var id in _near.Keys.ToList() )
		{
			var traveler = _near[id];
			if ( traveler.Bodies.Any( x => !x.IsValid() ) )
			{
				_near.Remove( id );
				continue;
			}
			var middle = ToGate( Middle( traveler.Bodies ) );
			var before = traveler.Side;
			traveler.Side = middle.x;
			if ( before * middle.x > 0f ) continue;
			// Something that was put on the other side, by a respawn or a tool, didn't go through
			var stride = traveler.Bodies.Max( x => x.Velocity.Length ) * Time.Delta * 3f / Size + 5f;
			if ( MathF.Abs( before - middle.x ) > stride ) continue;
			if ( MathF.Abs( middle.y ) > HalfWidth( middle.z ) ) continue;
			if ( !traveler.Fits )
			{
				if ( !traveler.Warned ) PlaySound( SbSounds.Refuse );
				traveler.Warned = true;
				continue;
			}
			_near.Remove( id );
			Target.Receive( id, traveler, this, middle );
			_travelers++;
		}
	}

	/// <summary>
	/// Whether something from a bigger gate fits through the one it comes out of.
	/// </summary>
	bool FitsTarget( List<Rigidbody> bodies )
	{
		if ( Target.Size >= Size ) return true;
		var low = new Vector3( 1e9f, 1e9f, 1e9f );
		var high = -low;
		foreach ( var body in bodies )
			foreach ( var corner in body.GameObject.GetBounds().Corners )
			{
				var place = WorldRotation.Inverse * (corner - WorldPosition);
				low = Vector3.Min( low, place );
				high = Vector3.Max( high, place );
			}
		return high.y - low.y <= Widths.Max() * 2f * Target.Size && high.z - low.z <= High * Target.Size;
	}

	/// <summary>
	/// Something comes out here. What goes in at the front comes out at the front. Host only.
	/// </summary>
	void Receive( Guid id, Traveler traveler, SbRiftGate from, Vector3 middle )
	{
		var ratio = from.Size / Size;
		// It has gone a little past the sheet already, so it comes out just as far on this side
		var place = new Vector3( -middle.x * ratio, -middle.y * ratio, middle.z * ratio );
		if ( from.Size > Size ) place = new Vector3( place.x, 0f, Math.Clamp( place.z, 0f, High * 0.5f ) );

		var turn = WorldRotation * Rotation.FromYaw( 180f ) * from.WorldRotation.Inverse;
		var center = Middle( traveler.Bodies );
		var arrive = FromGate( place );

		foreach ( var body in traveler.Bodies )
		{
			var position = arrive + turn * (body.WorldPosition - center);
			var player = body.GetComponent<Player>( true );
			// Players stay upright, so their feet are straight below
			if ( player.IsValid() ) position = arrive - Vector3.Up * (center.z - body.WorldPosition.z);
			Move( body.GameObject, position, player.IsValid() ? body.WorldRotation : turn * body.WorldRotation, turn * body.Velocity, turn * body.AngularVelocity, turn );
		}

		_near[id] = new Traveler { Bodies = traveler.Bodies, Side = place.x, Fits = false, Warned = true, Seen = Time.Now };
		_nextLook = MathF.Max( _nextLook, Time.Now + 0.2f );
		_travelers++;
		PlaySound( SbSounds.RiftTravel );
		from.PlaySound( SbSounds.RiftTravel );
		Flash();
		from.Flash();
	}

	/// <summary>
	/// Whoever simulates an object has to move it.
	/// </summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void Move( GameObject target, Vector3 position, Rotation rotation, Vector3 velocity, Vector3 spin, Rotation turn )
	{
		if ( !target.IsValid() || target.IsProxy ) return;
		target.WorldPosition = position;
		target.WorldRotation = rotation;
		target.Transform.ClearInterpolation();
		target.Network.ClearInterpolation();
		var body = target.GetComponent<Rigidbody>( true );
		if ( body.IsValid() )
		{
			body.Velocity = velocity;
			body.AngularVelocity = spin;
		}
		var controller = target.GetComponent<PlayerController>( true );
		if ( !controller.IsValid() ) return;
		var ahead = turn * controller.EyeAngles.ToRotation().Forward;
		controller.EyeAngles = Rotation.LookAt( ahead ).Angles().WithRoll( 0f );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void Flash() => _pulse = 1f;

	protected override void OnDestroy()
	{
		if ( Networking.IsHost ) Close();
		base.OnDestroy();
	}

	// ------------------------------------------------------------------ every player

	static readonly Color Idle = new Color( 0.09f, 0.04f, 0.015f );
	static readonly Color Lit = new Color( 1f, 0.46f, 0.1f );
	static readonly Color Through = new Color( 0.5f, 0.2f, 1f );

	readonly List<ModelRenderer> _vanes = new List<ModelRenderer>();
	ModelRenderer _sheet;
	ModelRenderer _back;
	PointLight _light;
	SbRiftState _shown;
	TimeSince _shownSince = 0f;
	float _open;
	float _pulse;

	ModelRenderer AddPart( string model )
	{
		var go = new GameObject( GameObject, true, "rift" );
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.LocalScale = new Vector3( Size, Size, Size );
		var part = go.AddComponent<ModelRenderer>();
		part.Model = Model.Load( "spacebuild/models/rift/" + model + ".vmdl" );
		return part;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( _shown != State )
		{
			_shown = State;
			_shownSince = 0f;
		}

		if ( _vanes.Count == 0 || !_vanes[0].IsValid() )
		{
			_vanes.Clear();
			for ( int i = 1; i <= 5; i++ ) _vanes.Add( AddPart( "rift_vane" + i.ToString() ) );
		}
		for ( int i = 0; i < _vanes.Count; i++ )
		{
			// They light up one after the other from the ground
			var lit = State == SbRiftState.Open ? 1f : State == SbRiftState.Charging ? Math.Clamp( _shownSince / ChargeTime * 5f - i, 0f, 1f ) : 0f;
			var full = State == SbRiftState.Open ? Through : Lit;
			_vanes[i].Tint = Color.Lerp( Idle, full, lit );
		}

		_pulse = MathF.Max( 0f, _pulse - Time.Delta * 2.5f );
		_open = Math.Clamp( _open + (State == SbRiftState.Open ? 1.6f : -2.5f) * Time.Delta, 0f, 1f );
		if ( _open <= 0f )
		{
			if ( _sheet.IsValid() ) _sheet.GameObject.Enabled = false;
			if ( _back.IsValid() ) _back.GameObject.Enabled = false;
			return;
		}
		if ( !_sheet.IsValid() )
		{
			_sheet = AddPart( "rift_sheet" );
			_sheet.RenderType = ModelRenderer.ShadowRenderType.Off;
			_back = AddPart( "rift_back" );
			_back.RenderType = ModelRenderer.ShadowRenderType.Off;
			_light = _sheet.AddComponent<PointLight>();
			_light.Shadows = false;
		}
		_sheet.GameObject.Enabled = true;
		var eased = _open * _open * (3f - 2f * _open);
		// The backing unfolds along with the light in front of it
		_back.GameObject.Enabled = eased > 0.02f;
		_back.LocalScale = new Vector3( Size, Size * MathF.Max( eased, 0.02f ), Size );
		_sheet.Attributes.Set( "Open", eased );
		_sheet.Attributes.Set( "Pulse", _pulse );
		_sheet.Attributes.Set( "Detail", Size > 1f ? 2.5f : 1f );
		_light.Radius = 350f * Size;
		_light.LightColor = Through * (eased * 3f + _pulse * 4f);
	}
}

/// <summary>
/// A list of every gate in reach. It works the nearest Rift Gate: use a line to open the way there.
/// </summary>
[Title( "Rift Console" ), Category( "Spacebuild" ), Icon( "list_alt" )]
public sealed class SbRiftConsole : SbDevice
{
	/// <summary>
	/// The text on the screen: a title, how the gate is doing, five gates, and a line to turn the page.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public string ScreenText { get; set; } = "";

	const float Reach = 2500f;
	const int Rows = 5;
	const float ScreenWidth = 44f;

	SbPanel _panel;
	int _page;

	protected override float BaseMass => 60f;
	protected override float BaseHealth => 150f;
	protected override string StateText => "";
	protected override string UseIcon => "touch_app";

	GameObject Screen => GameObject.Children.FirstOrDefault( x => x.IsValid() && x.Name == "screen" );

	/// <summary>
	/// The gate this works, or null.
	/// </summary>
	public SbRiftGate Gate => Scene.GetAllComponents<SbRiftGate>().Where( x => (x.WorldPosition - WorldPosition).Length < Reach )
		.OrderBy( x => (x.WorldPosition - WorldPosition).Length ).FirstOrDefault();

	/// <summary>
	/// The line of the screen someone looks at, from 0, or -1. The spacing is <see cref="SbPanel"/>'s for eight lines.
	/// </summary>
	int LineAt( Vector3 eye, Vector3 look )
	{
		var screen = Screen;
		if ( !screen.IsValid() ) return -1;
		var from = screen.WorldRotation.Inverse * (eye - screen.WorldPosition);
		var along = screen.WorldRotation.Inverse * look;
		if ( from.z <= 0f || along.z >= -0.01f ) return -1;
		var hit = (from + along * (from.z / -along.z)) * (1250f / ScreenWidth);
		if ( MathF.Abs( hit.y ) > 625f || MathF.Abs( hit.x ) > 337f ) return -1;
		var top = 337.5f - hit.x - 10f;
		return top < 70f ? 0 : Math.Min( 7, 1 + (int)((top - 70f) / 70f) );
	}

	protected override void OnUsed( Player player )
	{
		var eye = player.EyeTransform;
		Pick( LineAt( eye.Position, eye.Rotation.Forward ) );
	}

	/// <summary>
	/// Use a line of the screen. Host only.
	/// </summary>
	public void Pick( int line )
	{
		var gate = Gate;
		if ( line < 0 || !gate.IsValid() ) return;
		if ( line == 7 )
		{
			_page++;
			PlaySound( SbSounds.Click );
		}
		else if ( gate.State != SbRiftState.Closed )
		{
			PlaySound( SbSounds.Click );
			gate.Close();
		}
		else if ( line >= 2 )
		{
			var gates = gate.Destinations();
			var index = _page * Rows + line - 2;
			if ( index >= gates.Count ) return;
			PlaySound( SbSounds.Click );
			gate.TryOpen( gates[index] );
		}
		UpdateReadout();
	}

	public override void UpdateReadout()
	{
		base.UpdateReadout();
		var gate = Gate;
		var lines = new List<string>();
		if ( !gate.IsValid() )
		{
			lines.Add( "RIFT CONSOLE" );
			lines.Add( "No Rift Gate nearby" );
		}
		else
		{
			var gates = gate.Destinations();
			var pages = Math.Max( 1, (gates.Count + Rows - 1) / Rows );
			_page = _page % pages;
			lines.Add( gate.DisplayName );
			var cell = gate.Holder.Amount( SbRes.Energy );
			lines.Add( gate.State == SbRiftState.Closed ? "Energy: " + MathF.Round( cell ).ToString( "N0" ) + (gates.Count == 0 ? "   No other gates" : "") : gate.StateLine + "   [Use to close]" );
			for ( int i = 0; i < Rows; i++ )
			{
				var index = _page * Rows + i;
				if ( index >= gates.Count )
				{
					lines.Add( " " );
					continue;
				}
				var other = gates[index];
				var cost = gate.CostTo( other );
				var metres = (other.WorldPosition - gate.WorldPosition).Length * 0.0254f;
				var note = other.State != SbRiftState.Closed ? "busy" : cost.ToString( "N0" ) + " energy" + (cell < cost ? " (too much)" : "");
				lines.Add( other.DisplayName + "   " + metres.ToString( "N0" ) + " m   " + note );
			}
			lines.Add( pages > 1 ? "Next page (" + (_page + 1).ToString() + "/" + pages.ToString() + ")" : " " );
		}
		while ( lines.Count < 8 ) lines.Add( " " );
		var text = string.Join( "\n", lines );
		if ( ScreenText != text ) ScreenText = text;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		var screen = Screen;
		var camera = Scene.Camera;
		if ( !screen.IsValid() || !camera.IsValid() ) return;
		if ( _panel == null ) _panel = new SbPanel();

		var text = ScreenText;
		if ( (camera.WorldPosition - screen.WorldPosition).Length < 120f )
		{
			var line = LineAt( camera.WorldPosition, camera.WorldRotation.Forward );
			var lines = text.Split( '\n' );
			if ( line >= 1 && line < lines.Length && lines[line].Trim().Length > 0 )
			{
				lines[line] = "> " + lines[line];
				text = string.Join( "\n", lines );
			}
		}
		_panel.Draw( screen, Vector3.Zero, ScreenWidth, new Color( 1f, 0.46f, 0.1f ), true, text );
	}
}

/// <summary>
/// Holds more energy than ten large batteries, for gates. It breaks like any other battery.
/// </summary>
[Title( "Rift Condenser" ), Category( "Spacebuild" ), Icon( "battery_charging_full" )]
public sealed class SbRiftCondenser : SbTank
{
	const float Full = 40000f;

	protected override string Stores => SbRes.Energy;
	protected override float BaseMass => 150f;
	protected override float BaseHealth => 300f;
	protected override string LoopSound => null;

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, Full );
	}

	protected override void OnStageChanged() => Holder.SetCapacity( SbRes.Energy, MathF.Round( Full * (1f - Loss( 0.1f, 0.1f, 0.1f )) ) );

	protected override void Leak()
	{
		Consume( SbRes.Energy, 200f * LeakStrength );
		if ( Damaged && Roll( 1, 4 ) == 1 ) PlaySound( SbSounds.Spark );
	}
}

/// <summary>
/// Makes energy out of nothing, so the less there is around it the better. Air gets in its way.
/// </summary>
[Title( "Void Tap" ), Category( "Spacebuild" ), Icon( "blur_on" )]
public sealed class SbVoidTap : SbPassiveGenerator
{
	const float Most = 150f;

	ModelRenderer _core;
	float _spin;

	protected override float BaseMass => 80f;
	protected override float BaseHealth => 200f;

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, Most );
	}

	public override void Think()
	{
		// A map without space is all air
		var air = Environment != null ? Environment.Atmosphere : 1f;
		var energy = Most * Math.Clamp( 1f - air, 0f, 1f );
		if ( WaterLevel > 1 ) energy = 0f;
		energy = RoundLoss( energy * (1f - WearLoss) );
		if ( Stalls() ) energy = 0f;
		Active = energy >= 1f;
		if ( Active ) Supply( SbRes.Energy, energy );
		Send( nameof( Output ), Output, Active ? energy : 0f );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( !_core.IsValid() )
		{
			var go = new GameObject( GameObject, true, "core" );
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			_core = go.AddComponent<ModelRenderer>();
			_core.Model = Model.Load( "spacebuild/models/rift/void_core.vmdl" );
		}
		_spin = (_spin + Time.Delta * (Active ? 120f : 8f)) % 360f;
		_core.LocalPosition = Vector3.Up * (36f + MathF.Sin( Time.Now * 1.5f ) * (Active ? 2f : 0f));
		_core.LocalRotation = Rotation.FromYaw( _spin );
		_core.Tint = Active ? Color.White : new Color( 0.12f, 0.12f, 0.12f );
	}
}
