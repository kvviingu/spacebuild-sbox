//
// Makes Spacebuild's devices wire devices of S&Wire, so its wires, gates and Expression 2 chips connect right to them.
// It turns every Sandbox signal a device has into a wire port, so new devices need nothing here.
//

/// <summary>
/// The wire ports of one Spacebuild device. The host adds it, see <see cref="SbWireSystem"/>.
/// </summary>
[Title( "Spacebuild Wire Ports" ), Icon( "cable" )]
public sealed class SbWire : SWDevice
{
	sealed class Port
	{
		public string Id;
		public string Name;
		public bool Default;
	}

	static readonly string[] Resources =
	{
		SbRes.Energy, SbRes.Oxygen, SbRes.CarbonDioxide, SbRes.Nitrogen, SbRes.Hydrogen, SbRes.Water, SbRes.HeavyWater,
		SbRes.Steam, SbRes.LiquidNitrogen, SbRes.HotLiquidNitrogen, SbRes.RepairParts
	};

	readonly Dictionary<string, SWOutput> _outputs = new Dictionary<string, SWOutput>();
	List<Port> _in;
	List<Port> _out;
	Component _device;

	/// <summary>
	/// The Spacebuild device on this object.
	/// </summary>
	public Component Device
	{
		get
		{
			if ( !_device.IsValid() ) _device = Find( GameObject );
			return _device;
		}
	}

	public override string DeviceName => Device is SbPart part ? part.DisplayName : Device is SbDoor ? "Ship Door" : "Spacebuild";

	/// <summary>
	/// The device on an object that has something to wire, or null.
	/// </summary>
	public static Component Find( GameObject target )
	{
		foreach ( var component in target.GetComponents<Component>( true ) )
		{
			if ( component is SbSeat ) continue;
			if ( component is SbPart || component is SbDoor ) return component;
		}
		return null;
	}

	static string NameOf( string title ) => string.Concat( title.Split( ' ' ) );

	void ReadPorts()
	{
		if ( _in != null || !Device.IsValid() ) return;
		var inputs = new List<Port>();
		var outputs = new List<Port>();
		foreach ( var input in SignalSystem.GetInputs( Device ) ) inputs.Add( new Port { Id = input.Id, Name = NameOf( input.Title ), Default = input.IsDefault } );
		foreach ( var output in SignalSystem.GetOutputs( Device ) ) outputs.Add( new Port { Id = output.Id, Name = NameOf( output.Title ), Default = output.IsDefault } );
		_in = inputs.OrderByDescending( x => x.Default ).ToList();
		_out = outputs.OrderByDescending( x => x.Default ).ToList();
	}

	SWOutput Out( string name )
	{
		if ( !_outputs.ContainsKey( name ) ) _outputs[name] = new SWOutput();
		return _outputs[name];
	}

	protected override void DefinePorts( SWPorts p )
	{
		base.DefinePorts( p );
		ReadPorts();
		if ( _in == null ) return;

		foreach ( var port in _in )
		{
			if ( !p.Number( port.Name ) || !p.Changed || !Networking.IsHost || !Device.IsValid() ) continue;
			// Without a wire it gets a 0, same as from Sandbox's own wires and in Wiremod
			if ( Device is SbPart part ) part.ReceiveSignal( port.Id, p.Value );
			else ((SbDoor)Device).ReceiveSignal( port.Id, p.Value );
		}

		foreach ( var port in _out ) p.Output( port.Name, Out( port.Name ) );
		if ( Device is SbDevice )
		{
			p.Output( "Health", Out( "Health" ) );
			p.Output( "MaxHealth", Out( "MaxHealth" ) );
		}
		if ( !(Device is SbNode) ) return;
		foreach ( var resource in Resources )
		{
			var name = NameOf( SbRes.Title( resource ) );
			p.Output( name, Out( name ) );
			p.Output( "Max" + name, Out( "Max" + name ) );
		}
	}

	protected override void Step( float dt )
	{
		ReadPorts();
		if ( _out == null || !Device.IsValid() ) return;
		var sent = Device is SbPart part ? part.Sent : ((SbDoor)Device).Sent;
		foreach ( var port in _out ) Send( Out( port.Name ), sent.ContainsKey( port.Id ) ? sent[port.Id] : 0f );
		if ( Device is SbDevice device )
		{
			Send( Out( "Health" ), MathF.Max( 0f, device.Health ) );
			Send( Out( "MaxHealth" ), device.MaxHealth );
		}
		if ( !(Device is SbNode node) ) return;
		foreach ( var resource in Resources )
		{
			var name = NameOf( SbRes.Title( resource ) );
			Send( Out( name ), node.Net.Amount( resource ) );
			Send( Out( "Max" + name ), node.Net.Capacity( resource ) );
		}
	}

	protected override void ReleaseOutputs()
	{
		foreach ( var pair in _outputs ) Send( pair.Value, 0f );
	}
}

/// <summary>
/// Gives every Spacebuild device its wire ports as soon as it's there.
/// </summary>
public sealed class SbWireSystem : GameObjectSystem
{
	float _next;

	public SbWireSystem( Scene scene ) : base( scene )
	{
		Listen( GameObjectSystem.Stage.StartFixedUpdate, 0, AddPorts, "Spacebuild wire ports" );
	}

	void AddPorts()
	{
		if ( Scene.IsEditor || !Networking.IsHost || Time.Now < _next ) return;
		_next = Time.Now + 0.5f;
		foreach ( var part in Scene.GetAllComponents<SbPart>().ToList() ) Add( part );
		foreach ( var door in Scene.GetAllComponents<SbDoor>().ToList() ) Add( door );
	}

	// Returns the ports so that this system, like SbWire itself, isn't there at all without S&Wire
	static SbWire Add( Component device )
	{
		if ( !device.IsValid() || SbWire.Find( device.GameObject ) != device || device.GetComponent<SbWire>( true ).IsValid() ) return null;
		var ports = device.AddComponent<SbWire>();
		if ( device.GameObject.Network.Active ) device.GameObject.Network.Refresh();
		return ports;
	}
}
