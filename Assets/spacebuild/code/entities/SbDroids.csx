/// <summary>
/// Sends out small droids to repair damaged machines on the same ship or network. New in this port.
/// It makes repair parts from energy, carbon dioxide and hydrogen, and the droids use those up with a lot more energy.
/// </summary>
[Title( "Repair Droid Bay" ), Category( "Spacebuild" ), Icon( "smart_toy" ), Pip( PipCategory.Device )]
public sealed class SbDroidBay : SbDevice
{
	/// <summary>
	/// How many droids it runs. Each one uses energy, even while it waits.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Droids" ), Range( 1, 3 ), Step( 1 )] public int Droids { get; set; } = 2;

	/// <summary>
	/// Repair devices with less health than this, in percent.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Droids" ), Range( 10, 100 ), Step( 5 )] public float RepairBelow { get; set; } = 90f;

	/// <summary>
	/// Where the first droid parks, and the gap to the next one.
	/// </summary>
	[Property] public Vector3 Dock { get; set; } = new Vector3( 0f, -22f, 71f );
	[Property] public Vector3 DockSpacing { get; set; } = new Vector3( 0f, 22f, 0f );

	/// <summary>
	/// What each droid is doing, for every player to draw: "home", "lost" or the id of the device it's on.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public string Orders { get; set; } = "";

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Droids Out" )]
	public SignalOutput OutOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Repair Parts" )]
	public SignalOutput PartsOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Damaged Devices" )]
	public SignalOutput DamagedOutput { get; set; } = new SignalOutput();

	/// <summary>
	/// How far from the bay the droids work.
	/// </summary>
	public const float Reach = 2000f;

	const int MostDroids = 3;
	const float PartsCapacity = 60f;

	// Making one repair part
	const float PartEnergy = 400f;
	const float PartGas = 10f;

	// Every second, for each droid
	const float WaitingEnergy = 20f;
	const float FlyingEnergy = 100f;
	const float WorkingEnergy = 100f;

	// For each point of health
	const float HealthEnergy = 10f;
	const float HealthParts = 0.05f;

	// Droids stay in until there's this much. Making parts leaves this much energy for everything else
	const float LaunchEnergy = 1000f;
	const float LaunchParts = 5f;

	// Building a new droid takes a part and this much energy every second
	const int BuildSeconds = 20;
	const float BuildEnergy = 100f;

	sealed class Slot
	{
		public SbDevice Job;
		public int Building;
		public SbDroid Droid;
	}

	readonly List<Slot> _slots = new List<Slot>();
	string _problem = "";
	string _shownOrders;
	List<string> _orders = new List<string>();

	protected override float BaseMass => 200f;
	protected override float BaseHealth => 400f;
	protected override string LoopSound => null;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.RepairParts, SbRes.CarbonDioxide, SbRes.Hydrogen };

	int DroidCount => Math.Clamp( Droids, 1, MostDroids );

	protected override string StateText
	{
		get
		{
			if ( !Active ) return "Off";
			var text = "On, " + _slots.Count( x => x.Job.IsValid() ).ToString() + " of " + DroidCount.ToString() + " droids working";
			return _problem.Length > 0 ? text + "\n" + _problem : text;
		}
	}

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, 2000f );
		Holder.AddResource( SbRes.RepairParts, PartsCapacity );
		Holder.AddResource( SbRes.CarbonDioxide, 0f );
		Holder.AddResource( SbRes.Hydrogen, 0f );
	}

	public override void TurnOn()
	{
		base.TurnOn();
		PlaySound( SbSounds.Click );
	}

	public override void TurnOff()
	{
		base.TurnOff();
		PlaySound( SbSounds.Click );
	}

	// ------------------------------------------------------------------ host

	public override void Think()
	{
		while ( _slots.Count < DroidCount ) _slots.Add( new Slot() );
		while ( _slots.Count > DroidCount ) _slots.RemoveAt( _slots.Count - 1 );

		_problem = "";
		var waiting = Active ? FindDamaged() : new List<SbDevice>();
		var damaged = waiting.Count;

		if ( Active )
		{
			var ready = _slots.Count( x => x.Building <= 0 );
			if ( Consume( SbRes.Energy, WaitingEnergy * ready ) < WaitingEnergy * ready )
			{
				Active = false;
				PlaySound( SbSounds.Warning );
			}
			else MakeParts();
		}

		foreach ( var slot in _slots )
		{
			if ( slot.Building > 0 ) Build( slot );
			else if ( slot.Job.IsValid() ) Work( slot );
			else if ( slot.Droid != null && !slot.Droid.Docked ) Consume( SbRes.Energy, FlyingEnergy );
		}

		if ( Active ) Assign( waiting );

		var orders = "";
		foreach ( var slot in _slots )
			orders += (slot.Building > 0 ? "lost" : slot.Job.IsValid() ? slot.Job.Id.ToString() : "home") + ";";
		if ( Orders != orders ) Orders = orders;

		Send( nameof( OnOutput ), OnOutput, Active );
		Send( nameof( OutOutput ), OutOutput, _slots.Count( x => x.Job.IsValid() ) );
		Send( nameof( PartsOutput ), PartsOutput, Amount( SbRes.RepairParts ) );
		Send( nameof( DamagedOutput ), DamagedOutput, damaged );
	}

	void MakeParts()
	{
		if ( Holder.Capacity( SbRes.RepairParts ) - Amount( SbRes.RepairParts ) < 1f ) return;

		if ( Amount( SbRes.CarbonDioxide ) < PartGas ) _problem = "Needs carbon dioxide to make parts";
		else if ( Amount( SbRes.Hydrogen ) < PartGas ) _problem = "Needs hydrogen to make parts";
		else if ( Amount( SbRes.Energy ) < PartEnergy + LaunchEnergy ) _problem = "Needs energy to make parts";
		if ( _problem.Length > 0 ) return;

		Consume( SbRes.Energy, PartEnergy );
		Consume( SbRes.CarbonDioxide, PartGas );
		Consume( SbRes.Hydrogen, PartGas );
		Supply( SbRes.RepairParts, 1f );
	}

	void Build( Slot slot )
	{
		if ( !Active ) return;
		if ( Amount( SbRes.RepairParts ) < 1f || Amount( SbRes.Energy ) < BuildEnergy )
		{
			_problem = "Needs parts and energy for a new droid";
			return;
		}
		Consume( SbRes.RepairParts, 1f );
		Consume( SbRes.Energy, BuildEnergy );
		slot.Building--;
	}

	/// <summary>
	/// One second of a droid's job.
	/// </summary>
	void Work( Slot slot )
	{
		var device = slot.Job;
		if ( !Active || device.Health <= 0f || device.Health >= device.MaxHealth || (device.WorldPosition - WorldPosition).Length > Reach * 1.1f )
		{
			slot.Job = null;
			return;
		}

		if ( slot.Droid == null || !slot.Droid.Arrived )
		{
			if ( Consume( SbRes.Energy, FlyingEnergy ) < FlyingEnergy ) slot.Job = null;
			return;
		}

		// A damaged bay can't steer them as well
		var health = Math.Clamp( device.MaxHealth * 0.04f, 4f, 60f ) * (1f - Loss( 0f, 0.3f, 0.5f ));
		health = MathF.Min( health, device.MaxHealth - device.Health );
		var energy = WorkingEnergy + health * HealthEnergy;
		var parts = health * HealthParts;
		if ( Amount( SbRes.Energy ) < energy || Amount( SbRes.RepairParts ) < parts )
		{
			slot.Job = null;
			return;
		}
		Consume( SbRes.Energy, energy );
		Consume( SbRes.RepairParts, parts );

		// Fires and critical machines can take the droid with them
		var danger = device.Burning ? 0.06f : device.Stage >= 3 ? 0.02f : 0f;
		device.Burning = false;
		device.RepairBy( health );
		if ( danger > 0f && Fails( danger ) )
		{
			slot.Job = null;
			slot.Building = BuildSeconds;
			PlaySound( SbSounds.Warning );
		}
		else if ( device.Health >= device.MaxHealth ) slot.Job = null;
	}

	void Assign( List<SbDevice> waiting )
	{
		if ( waiting.Count == 0 ) return;
		if ( Amount( SbRes.RepairParts ) < LaunchParts || Amount( SbRes.Energy ) < LaunchEnergy )
		{
			if ( _problem.Length == 0 ) _problem = Amount( SbRes.RepairParts ) < LaunchParts ? "Waiting for repair parts" : "Waiting for energy";
			return;
		}

		foreach ( var slot in _slots )
		{
			if ( slot.Building > 0 || slot.Job.IsValid() ) continue;
			var job = waiting.FirstOrDefault( x => x.IsValid() && x.Health < x.MaxHealth && !_slots.Any( y => y.Job == x ) );
			if ( !job.IsValid() ) return;
			slot.Job = job;
		}
	}

	/// <summary>
	/// Everything they should repair, most urgent first: on the bay's network, or on the same ship.
	/// </summary>
	List<SbDevice> FindDamaged()
	{
		var found = new List<SbDevice>();
		var nets = Holder.Net != null ? Holder.Net.Reachable() : new List<SbNet>();
		List<GameObject> ship = null;

		foreach ( var part in World.Parts )
		{
			var device = part as SbDevice;

			// Plants need water, not a mechanic
			if ( !device.IsValid() || device is SbPlant ) continue;
			if ( device.Health <= 0f || device.Health >= device.MaxHealth * RepairBelow * 0.01f ) continue;
			if ( (device.WorldPosition - WorldPosition).Length > Reach ) continue;

			var node = device as SbNode;
			var net = node.IsValid() ? node.Net : device.Holder.Net;
			if ( device != this && (net == null || !nets.Contains( net )) )
			{
				if ( ship == null )
				{
					var linked = new LinkedGameObjectBuilder();
					linked.AddConnected( GameObject.Root );
					ship = linked.Objects;
				}
				if ( !ship.Contains( device.GameObject.Root ) ) continue;
			}
			found.Add( device );
		}
		return found.OrderByDescending( x => Urgency( x ) ).ToList();
	}

	static float Urgency( SbDevice device )
	{
		var urgency = 1f - device.Health / device.MaxHealth;
		if ( device.Burning ) urgency += 10f;
		urgency += device.Stage * 2f;

		// Leaks first, then whatever keeps everyone alive
		if ( device is SbTank || device is SbFusionReactor ) urgency += 1f;
		else if ( device is SbRegulator ) urgency += 0.8f;
		return urgency;
	}

	// ------------------------------------------------------------------ every player

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( _shownOrders != Orders )
		{
			_shownOrders = Orders;
			_orders = Orders.Split( ';' ).Where( x => x.Length > 0 ).ToList();
		}

		// The host flies them for real, everyone else only draws them
		while ( _droids.Count < _orders.Count ) _droids.Add( new SbDroid() );
		while ( _droids.Count > _orders.Count )
		{
			_droids[_droids.Count - 1].Clear();
			_droids.RemoveAt( _droids.Count - 1 );
		}
		for ( int i = 0; i < _droids.Count; i++ )
		{
			_droids[i].Update( this, WorldTransform.PointToWorld( Dock + DockSpacing * i ), _orders[i] );
			if ( i < _slots.Count ) _slots[i].Droid = _droids[i];
		}
	}

	readonly List<SbDroid> _droids = new List<SbDroid>();

	protected override void OnDisabled()
	{
		base.OnDisabled();
		foreach ( var droid in _droids ) droid.Clear();
		_droids.Clear();
	}
}

/// <summary>
/// One flying repair droid. Every player flies their own copy from the bay's orders, so nothing but the order is sent.
/// </summary>
public sealed class SbDroid
{
	const float Speed = 220f;
	const float Size = 6f;

	/// <summary>
	/// At the device, and working on it.
	/// </summary>
	public bool Arrived;

	/// <summary>
	/// Parked at the bay.
	/// </summary>
	public bool Docked = true;

	GameObject _body;
	GameObject _beam;
	PointLight _light;
	GameObject _spark;
	float _sparkEnd;
	float _nextSpark;

	// Kept relative to the bay, so it keeps up with a moving ship
	Vector3 _local;
	Vector3 _velocity;
	Vector3 _heading;
	string _order = "home";
	SbDevice _target;
	float _nextLook;
	float _giveUp;

	public void Update( SbDroidBay bay, Vector3 dock, string order )
	{
		if ( order != _order ) Obey( bay, dock, order );

		if ( _spark != null && Time.Now > _sparkEnd )
		{
			if ( _spark.IsValid() ) _spark.Destroy();
			_spark = null;
		}

		if ( order == "lost" )
		{
			if ( _body.IsValid() ) _body.Enabled = false;
			if ( _beam.IsValid() ) _beam.Enabled = false;
			return;
		}

		if ( !_body.IsValid() ) Build( bay );
		_body.Enabled = true;

		if ( order != "home" && !_target.IsValid() )
		{
			Guid id;
			if ( Guid.TryParse( order, out id ) )
				_target = bay.Scene.GetAllComponents<SbDevice>().FirstOrDefault( x => x.Id == id );
		}

		var home = order == "home" || !_target.IsValid();
		if ( home && Docked )
		{
			_local = bay.WorldTransform.PointToLocal( dock );
			_body.WorldPosition = dock;
			_body.WorldRotation = bay.WorldRotation;
			_beam.Enabled = false;
			_light.LightColor = Color.Black;
			return;
		}

		Docked = false;
		var position = bay.WorldTransform.PointToWorld( _local );
		var face = dock;
		var goal = dock;
		if ( !home )
		{
			var renderer = _target.GetComponent<ModelRenderer>();
			var bounds = renderer.IsValid() ? renderer.Bounds : BBox.FromPositionAndSize( _target.WorldPosition, 20f );
			face = new Vector3( Math.Clamp( position.x, bounds.Mins.x, bounds.Maxs.x ), Math.Clamp( position.y, bounds.Mins.y, bounds.Maxs.y ), Math.Clamp( position.z, bounds.Mins.z, bounds.Maxs.z ) );
			var away = position - face;
			if ( away.Length < 1f )
			{
				face = bounds.Center.WithZ( bounds.Maxs.z );
				away = Vector3.Up;
			}
			goal = face + away.Normal * 16f;
		}

		var distance = (goal - position).Length;
		if ( home )
		{
			Arrived = false;
			Docked = distance < 3f;
		}
		else Arrived = distance < (Arrived ? 50f : 14f);

		if ( Time.Now >= _nextLook )
		{
			_nextLook = Time.Now + 0.15f;
			_heading = Steer( bay, position, goal );
		}
		var speed = MathF.Min( Speed, distance * 3f + (distance > 2f ? 10f : 0f) );
		_velocity = Vector3.Lerp( _velocity, _heading * speed, MathF.Min( 1f, Time.Delta * 6f ) );
		position += _velocity * MathF.Min( Time.Delta, 0.1f );
		_local = bay.WorldTransform.PointToLocal( position );

		var bob = Arrived ? new Vector3( 0f, 0f, MathF.Sin( Time.Now * 3f ) * 1.5f ) : Vector3.Zero;
		_body.WorldPosition = position + bob;
		var look = Arrived ? face - position : _velocity;
		if ( look.Length > 1f ) _body.WorldRotation = Rotation.Slerp( _body.WorldRotation, Rotation.LookAt( look.Normal ), MathF.Min( 1f, Time.Delta * 8f ) );

		Weld( position + bob, face );
	}

	void Obey( SbDroidBay bay, Vector3 dock, string order )
	{
		if ( order == "lost" )
		{
			if ( _body.IsValid() ) Spark( bay, _body.WorldPosition );
			_velocity = Vector3.Zero;
			_local = bay.WorldTransform.PointToLocal( dock );
			Docked = true;
		}
		_order = order;
		_target = null;
		Arrived = false;
		_nextLook = 0f;

		// If it can't find a way around in this time, it goes straight through
		_giveUp = Time.Now + 15f;
	}

	/// <summary>
	/// Straight there, or around what's in the way.
	/// </summary>
	Vector3 Steer( SbDroidBay bay, Vector3 position, Vector3 goal )
	{
		var way = (goal - position).Normal;
		if ( Time.Now > _giveUp ) return way;
		if ( Free( bay, position, way, MathF.Min( (goal - position).Length, 150f ) ) >= 1f ) return way;

		var best = way;
		var bestScore = -10f;
		for ( int x = -1; x <= 1; x++ )
			for ( int y = -1; y <= 1; y++ )
				for ( int z = -1; z <= 1; z++ )
				{
					if ( x == 0 && y == 0 && z == 0 ) continue;
					var direction = new Vector3( x, y, z ).Normal;
					var score = Free( bay, position, direction, 120f ) * 1.5f + direction.Dot( way ) + direction.Dot( _heading ) * 0.6f;
					if ( score <= bestScore ) continue;
					bestScore = score;
					best = direction;
				}
		return best;
	}

	/// <summary>
	/// How much of the way is clear, from 0 to 1.
	/// </summary>
	float Free( SbDroidBay bay, Vector3 position, Vector3 direction, float distance )
	{
		var trace = bay.Scene.Trace.Sphere( Size, position, position + direction * distance )
			.WithoutTags( "player", "trigger", "water" ).IgnoreGameObjectHierarchy( bay.GameObject );
		if ( _target.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( _target.GameObject );
		var result = trace.Run();
		return result.Hit ? result.Fraction : 1f;
	}

	void Weld( Vector3 from, Vector3 to )
	{
		var on = Arrived && Game.Random.Float( 0f, 1f ) > 0.15f;
		_beam.Enabled = on;
		_light.LightColor = on ? new Color( 0.35f, 0.8f, 1f ) * Game.Random.Float( 1f, 3f ) : Color.Black;
		if ( !on ) return;

		var way = to - from;
		_beam.WorldPosition = from + way * 0.5f;
		_beam.WorldRotation = Rotation.LookAt( way.Normal );
		var size = _beam.GetComponent<ModelRenderer>( true ).Model.Bounds.Size;
		var thick = Game.Random.Float( 0.3f, 0.8f );
		_beam.WorldScale = new Vector3( way.Length / size.x, thick / size.y, thick / size.z );

		if ( Time.Now < _nextSpark ) return;
		_nextSpark = Time.Now + Game.Random.Float( 1.2f, 2.5f );
		Spark( _target, to );
	}

	void Spark( SbDevice device, Vector3 position )
	{
		if ( _spark.IsValid() ) _spark.Destroy();
		_spark = SbDamageEffects.Spawn( device, "particles/sparks_light.prefab", position );
		_sparkEnd = Time.Now + 0.8f;
		SbSounds.Play( SbSounds.Spark, position );
	}

	void Build( SbDroidBay bay )
	{
		_body = Make( null, "repair droid" );
		var shell = new Color( 0.75f, 0.77f, 0.8f );
		var dark = new Color( 0.12f, 0.13f, 0.15f );
		var glow = new Color( 0.35f, 0.85f, 1f );
		Shape( _body, "sphere", new Vector3( 0f, 0f, 0f ), new Vector3( 11f, 10f, 8f ), shell, false );
		Shape( _body, "box", new Vector3( 0f, 0f, 0f ), new Vector3( 7f, 15f, 2f ), dark, false );
		Shape( _body, "box", new Vector3( -1f, 7.5f, 0f ), new Vector3( 9f, 2f, 4f ), new Color( 0.95f, 0.55f, 0.1f ), false );
		Shape( _body, "box", new Vector3( -1f, -7.5f, 0f ), new Vector3( 9f, 2f, 4f ), new Color( 0.95f, 0.55f, 0.1f ), false );
		Shape( _body, "sphere", new Vector3( 4.6f, 0f, 0.6f ), new Vector3( 3.4f, 4.4f, 3.4f ), dark, false );
		Shape( _body, "sphere", new Vector3( 5.8f, 0f, 0.6f ), new Vector3( 2f, 2.4f, 2f ), glow, true );

		var lamp = Make( _body, "light" );
		lamp.LocalPosition = new Vector3( 12f, 0f, 0f );
		_light = lamp.AddComponent<PointLight>();
		_light.Radius = 140f;
		_light.LightColor = Color.Black;

		_beam = Make( null, "repair beam" );
		Render( _beam, "box", glow, true );
		_beam.Enabled = false;
		_body.WorldPosition = bay.WorldPosition;
	}

	static GameObject Make( GameObject parent, string name )
	{
		var go = parent.IsValid() ? new GameObject( parent, true, name ) : new GameObject( true, name );
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		return go;
	}

	static void Shape( GameObject parent, string model, Vector3 position, Vector3 size, Color color, bool glows )
	{
		var go = Make( parent, model );
		var bounds = Render( go, model, color, glows ).Model.Bounds.Size;
		go.LocalPosition = position;
		go.LocalScale = new Vector3( size.x / bounds.x, size.y / bounds.y, size.z / bounds.z );
	}

	static ModelRenderer Render( GameObject go, string model, Color color, bool glows )
	{
		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/" + model + ".vmdl" );
		renderer.MaterialOverride = Material.Load( glows ? "spacebuild/materials/droid_glow.vmat" : "spacebuild/materials/droid.vmat" );
		renderer.Tint = color;
		if ( glows ) renderer.RenderType = ModelRenderer.ShadowRenderType.Off;
		return renderer;
	}

	public void Clear()
	{
		if ( _body.IsValid() ) _body.Destroy();
		if ( _beam.IsValid() ) _beam.Destroy();
		if ( _spark.IsValid() ) _spark.Destroy();
		_body = null;
		_beam = null;
		_spark = null;
	}
}
