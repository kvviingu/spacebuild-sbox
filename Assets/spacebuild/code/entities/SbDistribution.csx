//
// Nodes, valves and pumps. Ported from lua/entities/resource_node and lua/entities/rd_*.
//

/// <summary>
/// The hub everything links to. Devices within range share one pool of resources.
/// </summary>
[Title( "Resource Node" ), Category( "Spacebuild" ), Icon( "hub" ), Pip( PipCategory.Device )]
public sealed class SbNode : SbDevice
{
	/// <summary>
	/// How far cables from this node reach.
	/// </summary>
	[Property] public float Range { get; set; } = 512f;

	[Property, Sync, ClientEditable, Group( "Node" )] public string NodeName { get; set; } = "";

	/// <summary>
	/// The middle of the screen on top and how wide it is. Pipes and tiny nodes have none, same as the original.
	/// </summary>
	[Property] public Vector3 ScreenCenter { get; set; }
	[Property] public float ScreenWidth { get; set; }

	/// <summary>
	/// The number of this node's network, for telling nodes apart.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int NetId { get; set; }

	/// <summary>
	/// What the screen says. The first line is the title.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public string ScreenText { get; set; } = "";

	SbPanel _panel;
	bool _dropped;

	/// <summary>
	/// How far it reaches right now. A damaged node reaches less far, but its cables only snap past <see cref="Range"/>.
	/// Host only.
	/// </summary>
	public float CurrentRange => Range * (1f - Loss( 0f, 0.25f, 0.25f ));

	/// <summary>
	/// Critical and not passing anything on until it's repaired. Host only.
	/// </summary>
	public bool Dropped => _dropped;

	public override void Think()
	{
		if ( Stage < 3 ) _dropped = false;
		else if ( !_dropped && Fails( 0.1f ) )
		{
			_dropped = true;
			PlaySound( SbSounds.Disconnect );
		}
	}

	/// <summary>
	/// The pool. Only filled in on the host.
	/// </summary>
	public SbNet Net = new SbNet();

	public override string DisplayName => string.IsNullOrWhiteSpace( NodeName ) ? Title : NodeName;
	protected override bool IsUsable => false;
	protected override float BaseVolume => 2958f;
	protected override float BaseMass => 20f;
	protected override float BaseHealth => 300f;

	public override void UpdateReadout()
	{
		var text = Net.Holders.Count.ToString() + " linked, range " + CurrentRange.ToString( "0" );
		if ( _dropped ) text += "\nLinks down, needs repair";
		else if ( ConditionText.Length > 0 ) text += "\n" + ConditionText;
		var resources = new List<string>();
		foreach ( var net in Net.Reachable() )
		{
			foreach ( var pair in net.Stores )
				if ( pair.Value.Max > 0f && !resources.Contains( pair.Key ) ) resources.Add( pair.Key );
		}
		foreach ( var resource in resources )
			text += "\n" + SbRes.Title( resource ) + ": " + MathF.Round( Net.Amount( resource ) ).ToString( "N0" ) + " / " + MathF.Round( Net.Capacity( resource ) ).ToString( "N0" );
		if ( Readout != text ) Readout = text;
		if ( ScreenWidth > 0f ) UpdateScreenText( resources );
	}

	/// <summary>
	/// The original's overlay text, line by line.
	/// </summary>
	void UpdateScreenText( List<string> resources )
	{
		var nodes = Scene.GetAllComponents<SbNode>().ToList();
		if ( NetId == 0 )
		{
			var last = 0;
			foreach ( var node in nodes ) last = Math.Max( last, node.NetId );
			NetId = last + 1;
		}

		var ownable = SbShip.PartOf( GameObject ).GetComponent<Ownable>( true );
		var owner = ownable.IsValid() ? ownable.Owner : null;
		var text = "Network " + NetId.ToString();
		text += "\nOwner: " + (owner != null ? owner.DisplayName : "World");
		if ( !string.IsNullOrWhiteSpace( NodeName ) ) text += "\nNodename: " + NodeName;
		text += "\nRange: " + CurrentRange.ToString( "0" );

		var connected = "";
		foreach ( var node in nodes )
			if ( node != this && Net.Links.Contains( node.Net ) ) connected += node.NetId.ToString() + " ";
		if ( connected.Length > 0 ) text += "\nConnected to networks: " + connected;

		if ( resources.Count == 0 ) text += "\nNo resources connected";
		else
		{
			// Up to three to a line, as long as they fit
			text += "\nResources: ";
			var line = "";
			var count = 0;
			foreach ( var resource in resources )
			{
				var item = "[" + SbRes.Title( resource ) + ": " + MathF.Round( Net.Amount( resource ) ).ToString( "0" ) + "/" + MathF.Round( Net.Capacity( resource ) ).ToString( "0" ) + "] ";
				if ( count == 3 || (count > 0 && line.Length + item.Length > SbPanel.LineLength) )
				{
					text += "\n   " + line;
					line = "";
					count = 0;
				}
				line += item;
				count++;
			}
			text += "\n   " + line;
		}
		if ( ScreenText != text ) ScreenText = text;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( ScreenWidth <= 0f ) return;
		if ( _panel == null ) _panel = new SbPanel();
		_panel.Draw( GameObject, ScreenCenter, ScreenWidth, new Color( 0.608f, 0.608f, 0.608f ), true, ScreenText );
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost ) Net.Clear();
		base.OnDestroy();
	}
}

/// <summary>
/// Shared by the three kinds of valve.
/// </summary>
[Hide]
public class SbValve : SbDevice
{
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Open" )]
	public SignalOutput OpenOutput { get; set; } = new SignalOutput();

	protected override float BaseVolume => 2272f;
	protected override float BaseMass => 10f;
	protected override float BaseHealth => 50f;
	protected override string UseIcon => "valve";

	/// <summary>
	/// Whether both sides are connected.
	/// </summary>
	public virtual bool IsConnected => false;

	// A critical valve sticks shut
	protected override void OnStageChanged()
	{
		if ( Stage >= 3 && Severity > 0f ) TurnOff();
	}

	protected override string StateText => !IsConnected ? "Not connected" : Active ? "Open" : "Closed";

	[SignalInput.Bool( Default = true, Id = "Open" ), Title( "Open" )]
	public void OpenSignal( bool value ) => SetActive( value );

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "Open": OpenSignal( value > 0f ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	protected virtual void Open() { }
	protected virtual void Close() { }

	public override void TurnOn()
	{
		if ( Active || !IsConnected ) return;
		if ( Stage >= 3 && Severity > 0f )
		{
			PlaySound( SbSounds.Refuse );
			return;
		}
		Active = true;
		Open();
	}

	public override void TurnOff()
	{
		if ( !Active ) return;
		Close();
		Active = false;
	}

	public override void Think()
	{
		if ( Active && !IsConnected ) TurnOff();
		Send( nameof( OpenOutput ), OpenOutput, Active );
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Active ) Close();
		base.OnDestroy();
	}
}

/// <summary>
/// Joins two nodes while it's open, one way or both ways.
/// </summary>
[Title( "Node Valve" ), Category( "Spacebuild" ), Icon( "valve" ), Pip( PipCategory.Control )]
public sealed class SbNodeValve : SbValve
{
	/// <summary>
	/// The input node can use the output node, but not the other way around.
	/// </summary>
	[Property] public bool OneWay { get; set; }

	SbNode _input;
	SbNode _output;
	SbNet _joinedInput;
	SbNet _joinedOutput;
	bool _wasOpen;

	public override bool IsConnected => _input.IsValid() && _output.IsValid();

	protected override void Setup()
	{
		base.Setup();
		// A pasted or loaded valve that was open opens again once its cables are back
		_wasOpen = Active;
		Active = false;
	}

	protected override void Open()
	{
		_joinedInput = _input.Net;
		_joinedOutput = _output.Net;
		_joinedInput.Join( _joinedOutput, OneWay );
	}

	protected override void Close()
	{
		if ( _joinedInput != null ) _joinedInput.Part( _joinedOutput, OneWay );
		_joinedInput = null;
		_joinedOutput = null;
	}

	public override void OnLinked( SbPart other, SbLinkKind kind )
	{
		if ( kind == SbLinkKind.ValveInput ) _input = other as SbNode;
		if ( kind == SbLinkKind.ValveOutput ) _output = other as SbNode;
		if ( _wasOpen && IsConnected )
		{
			_wasOpen = false;
			TurnOn();
		}
	}

	public override void OnUnlinked( SbPart other, SbLinkKind kind )
	{
		TurnOff();
		if ( kind == SbLinkKind.ValveInput ) _input = null;
		if ( kind == SbLinkKind.ValveOutput ) _output = null;
	}
}

/// <summary>
/// Links one device to a node while it's open.
/// </summary>
[Title( "Entity Valve" ), Category( "Spacebuild" ), Icon( "valve" ), Pip( PipCategory.Control )]
public sealed class SbEntityValve : SbValve
{
	SbNode _node;
	SbPart _device;
	SbHolder _linked;
	bool _wasOpen;

	public override bool IsConnected => _node.IsValid() && _device.IsValid();

	protected override void Setup()
	{
		base.Setup();
		_wasOpen = Active;
		Active = false;
	}

	protected override void Open()
	{
		_linked = _device.Holder;
		_linked.Link( _node.Net );
	}

	protected override void Close()
	{
		if ( _linked != null ) _linked.Unlink();
		_linked = null;
	}

	public override void OnLinked( SbPart other, SbLinkKind kind )
	{
		if ( kind == SbLinkKind.ValveInput ) _node = other as SbNode;
		if ( kind == SbLinkKind.ValveDevice ) _device = other;
		if ( _wasOpen && IsConnected )
		{
			_wasOpen = false;
			TurnOn();
		}
	}

	public override void OnUnlinked( SbPart other, SbLinkKind kind )
	{
		TurnOff();
		if ( kind == SbLinkKind.ValveInput ) _node = null;
		if ( kind == SbLinkKind.ValveDevice ) _device = null;
	}
}

/// <summary>
/// Sends resources to another pump, for example between two docked ships. Link each pump to a node, link the two
/// pumps to each other, then choose how much of each resource to send every second in the inspector.
/// </summary>
[Title( "Resource Pump" ), Category( "Spacebuild" ), Icon( "sync_alt" ), Pip( PipCategory.Control )]
public sealed class SbPump : SbDevice
{
	[Property, Sync, ClientEditable, Group( "Pump" )] public string PumpName { get; set; } = "";
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float Energy { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float Oxygen { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float CarbonDioxide { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float Nitrogen { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float Hydrogen { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float Water { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float HeavyWater { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float Steam { get; set; }
	[Property, Sync, ClientEditable, Group( "Send per second" ), Range( 0, 10000 )] public float LiquidNitrogen { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Connected" )]
	public SignalOutput ConnectedOutput { get; set; } = new SignalOutput();

	SbNode _node;
	SbPump _other;

	public override string DisplayName => string.IsNullOrWhiteSpace( PumpName ) ? Title : PumpName;
	protected override float BaseVolume => 2272f;
	protected override float BaseMass => 10f;
	protected override float BaseHealth => 50f;

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	[SignalInput( Id = "Disconnect" ), Title( "Disconnect" )]
	public void DisconnectSignal()
	{
		if ( !Networking.IsHost ) return;
		foreach ( var link in SbLink.On( this ) )
			if ( link.Kind == SbLinkKind.Pumps ) link.Cut();
	}

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
			case "Disconnect": if ( value > 0f ) DisconnectSignal(); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	public override void OnLinked( SbPart other, SbLinkKind kind )
	{
		if ( kind == SbLinkKind.PumpNode ) _node = other as SbNode;
		if ( kind != SbLinkKind.Pumps ) return;
		_other = other as SbPump;
		PlaySound( SbSounds.Connect );
	}

	public override void OnUnlinked( SbPart other, SbLinkKind kind )
	{
		if ( kind == SbLinkKind.PumpNode ) _node = null;
		if ( kind != SbLinkKind.Pumps ) return;
		_other = null;
		if ( IsValid ) PlaySound( SbSounds.Disconnect );
	}

	void Send( string resource, float rate )
	{
		if ( rate <= 0f ) return;
		var amount = MathF.Min( rate * (1f - Loss( 0f, 0.25f, 0.6f )), _node.Net.Amount( resource ) );
		if ( amount <= 0f ) return;
		var left = _other._node.Net.Supply( resource, amount );
		_node.Net.Consume( resource, amount - left );
	}

	public override void Think()
	{
		if ( Active && !_other.IsValid() )
		{
			Active = false;
			PlaySound( SbSounds.Refuse );
		}

		// A critical pump skips a beat now and then
		if ( Active && _node.IsValid() && _other._node.IsValid() && !(Stage >= 3 && Fails( 0.3f )) )
		{
			Send( SbRes.Energy, Energy );
			Send( SbRes.Oxygen, Oxygen );
			Send( SbRes.CarbonDioxide, CarbonDioxide );
			Send( SbRes.Nitrogen, Nitrogen );
			Send( SbRes.Hydrogen, Hydrogen );
			Send( SbRes.Water, Water );
			Send( SbRes.HeavyWater, HeavyWater );
			Send( SbRes.Steam, Steam );
			Send( SbRes.LiquidNitrogen, LiquidNitrogen );
		}

		Send( nameof( OnOutput ), OnOutput, Active );
		Send( nameof( ConnectedOutput ), ConnectedOutput, _other.IsValid() );
	}

	public override void UpdateReadout()
	{
		var text = Active ? "Pumping" : "Off";
		if ( ConditionText.Length > 0 ) text += ", " + ConditionText;
		text += _other.IsValid() ? "\nConnected to " + _other.DisplayName : "\nNo other pump";
		text += _node.IsValid() ? "\nOn " + _node.DisplayName : "\nNo node";
		if ( Readout != text ) Readout = text;
	}
}
