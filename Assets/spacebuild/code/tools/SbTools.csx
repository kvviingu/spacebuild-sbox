//
// The tool gun modes. Ported from lua/weapons/gmod_tool/stools.
// Spawning devices is done from Sandbox's own spawn menu, so there are no spawner tools here.
//

/// <summary>
/// Shared by every Spacebuild tool. This isn't a base class: scripts have no abstract classes, so the
/// toolgun would offer it as a tool of its own, and hiding it would hide every tool deriving from it too.
/// </summary>
public static class SbToolHelpers
{
	/// <summary>
	/// The Spacebuild part that was clicked. Seats become one when they're clicked on the host.
	/// </summary>
	public static SbPart FindPart( GameObject target )
	{
		if ( !target.IsValid() ) return null;
		var part = target.GetComponentInParent<SbPart>( true );
		if ( part.IsValid() ) return part;
		return SbShip.PartOf( target ).GetComponentInChildren<SbPart>( true );
	}

	public static bool IsLinkable( GameObject target )
	{
		if ( FindPart( target ).IsValid() ) return true;
		return target.IsValid() && target.GetComponentInParent<BaseChair>( true ).IsValid();
	}

	/// <summary>
	/// Same as <see cref="FindPart"/>, but turns a plain seat into one that can be linked. Host only.
	/// </summary>
	public static SbPart FindOrMakePart( GameObject target )
	{
		var part = FindPart( target );
		if ( part.IsValid() || !target.IsValid() ) return part;

		var chair = target.GetComponentInParent<BaseChair>( true );
		if ( !chair.IsValid() ) return null;
		var seat = chair.GameObject.AddComponent<SbSeat>();
		SbShip.PartOf( chair.GameObject ).Network.Refresh();
		return seat;
	}

	public static void Tell( Player player, string message, bool bad )
	{
		var owner = player.IsValid() ? player.Network.Owner : null;
		if ( owner == null ) return;
		Sandbox.UI.Notices.SendNotice( owner, bad ? "error" : "hub", bad ? Color.Red : Color.Cyan, message, 4f );
	}

	/// <summary>
	/// A message only the player using the tool sees. Call it on their side, not the host's.
	/// </summary>
	public static void TellMe( string message ) => Sandbox.UI.Notices.AddNotice( "error", Color.Red, message, 6f );

	public const string NeedsNode = "No resource node reaches this. Place one from the spawn menu: Entities > Spacebuild Network.";

	/// <summary>
	/// The node closest to these parts that reaches the most of them, or null when none reaches any.
	/// </summary>
	public static SbNode FindNodeFor( Scene scene, List<GameObject> targets, Connection user )
	{
		SbNode best = null;
		var bestCount = 0;
		var bestDistance = 0f;
		foreach ( var node in scene.GetAllComponents<SbNode>() )
		{
			if ( !IsMine( node.GameObject, user ) ) continue;
			var count = 0;
			var distance = 0f;
			foreach ( var target in targets )
			{
				if ( !target.IsValid() ) continue;
				var away = (target.WorldPosition - node.WorldPosition).Length;
				if ( away > node.CurrentRange ) continue;
				count++;
				distance += away;
			}
			if ( count == 0 || count < bestCount || (count == bestCount && distance >= bestDistance) ) continue;
			best = node;
			bestCount = count;
			bestDistance = distance;
		}
		return best;
	}

	/// <summary>
	/// Work out what cable goes between two parts. Returns false when they can't be connected.
	/// </summary>
	public static bool FindKind( SbPart first, SbPart second, bool valveOutput, out SbLinkKind kind )
	{
		kind = SbLinkKind.Device;
		if ( !first.IsValid() || !second.IsValid() || first == second ) return false;

		if ( first is SbPump && second is SbPump )
		{
			kind = SbLinkKind.Pumps;
			return true;
		}

		var valve = first as SbValve ?? second as SbValve;
		var other = first is SbValve ? second : first;
		if ( valve != null )
		{
			if ( other is SbValve || other is SbPump ) return false;
			if ( valve is SbEntityValve )
			{
				kind = other is SbNode ? SbLinkKind.ValveInput : SbLinkKind.ValveDevice;
				return true;
			}
			kind = valveOutput ? SbLinkKind.ValveOutput : SbLinkKind.ValveInput;
			return other is SbNode;
		}

		if ( first is SbNode && second is SbNode )
		{
			kind = SbLinkKind.Nodes;
			return true;
		}

		if ( !(first is SbNode) && !(second is SbNode) ) return false;
		kind = first is SbPump || second is SbPump ? SbLinkKind.PumpNode : SbLinkKind.Device;
		return true;
	}

	/// <summary>
	/// Connect two parts, replacing whatever was in the way. Host only.
	/// </summary>
	public static SbLink Connect( Player player, SbPart first, SbPart second, Vector3 firstPosition, Vector3 secondPosition, bool valveOutput, Color tint, float width, bool quiet )
	{
		SbLinkKind kind;
		if ( !FindKind( first, second, valveOutput, out kind ) )
		{
			if ( !quiet ) Tell( player, "Those can't be connected. Devices link to a resource node.", true );
			return null;
		}

		if ( (first.WorldPosition - second.WorldPosition).Length > SbLink.Reach( first, second, kind ) )
		{
			if ( !quiet ) Tell( player, "Too far apart.", true );
			return null;
		}

		// A device is on one node at a time, and a valve has one cable per side
		foreach ( var link in SbLink.On( first ) )
			if ( IsReplaced( link, first, second, kind ) ) link.Cut();
		foreach ( var link in SbLink.On( second ) )
			if ( IsReplaced( link, second, first, kind ) ) link.Cut();

		var made = SbLink.Create( first, second, firstPosition, secondPosition, kind, tint, width );
		// Prop protection reads the owner from the first snapshot
		var owner = player.IsValid() ? player.Network.Owner : null;
		if ( made.GameObject.IsValid() ) Ownable.Set( made.GameObject, owner );
		if ( made.Other.IsValid() ) Ownable.Set( made.Other, owner );
		return made;
	}

	static bool IsReplaced( SbLink link, SbPart part, SbPart other, SbLinkKind kind )
	{
		if ( link.Kind != kind ) return false;
		if ( part is SbNode ) return link.FarSide( part ) == other;
		return true;
	}

	public static bool IsMine( GameObject target, Connection caller )
	{
		var ownable = SbShip.PartOf( target ).GetComponent<Ownable>( true );
		return !ownable.IsValid() || ownable.Owner == null || ownable.Owner == caller;
	}
}

/// <summary>
/// Connects devices, nodes, valves, pumps and seats with resource cables.
/// This one tool replaces the Link, Valve Link and Entity Valve Link tools.
/// </summary>
[Title( "Resource Link" ), Icon( "🔌" ), ClassName( "sb_link" ), Group( "Spacebuild" )]
public sealed class SbLinkTool : ToolMode
{
	/// <summary>
	/// Link nodes to the output side of a node valve instead of its input side.
	/// </summary>
	[Property, Title( "Valve Output Side" )] public bool ValveOutput { get; set; }
	[Property, Title( "Cable Colour" )] public Color Tint { get; set; } = new Color( 0.35f, 0.65f, 1f );
	[Property, Title( "Cable Width" ), Range( 0.5f, 8f ), Step( 0.5f )] public float Width { get; set; } = 2f;

	SelectionPoint _first;

	public override string Description => "Connect devices to a resource node so they share resources";

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => _first.IsValid() ? "Connect to this" : "Pick the first thing", OnPick );
		RegisterAction( ToolInput.Secondary, () => _first.IsValid() ? "Cancel" : "Unlink everything", OnUnlink );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		_first = default;
	}

	public override void OnControl()
	{
		var hit = TraceSelect();
		IsValidState = hit.IsValid() && SbToolHelpers.IsLinkable( hit.GameObject );
		base.OnControl();
		if ( _first.IsValid() && hit.IsValid() ) DebugOverlay.Line( _first.WorldPosition(), hit.WorldPosition(), Tint );
	}

	void OnPick()
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() || !SbToolHelpers.IsLinkable( hit.GameObject ) ) return;

		ShootEffects( hit );
		if ( !_first.IsValid() )
		{
			_first = hit;
			return;
		}

		RequestLink( _first, hit, ValveOutput, Tint, Width );
		_first = default;
	}

	void OnUnlink()
	{
		if ( _first.IsValid() )
		{
			_first = default;
			return;
		}

		var hit = TraceSelect();
		if ( !hit.IsValid() || !SbToolHelpers.FindPart( hit.GameObject ).IsValid() ) return;
		RequestUnlink( hit );
		ShootEffects( hit );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestLink( SelectionPoint from, SelectionPoint to, bool valveOutput, Color tint, float width )
	{
		if ( !from.IsValid() || !to.IsValid() || !CanTarget( from ) || !CanTarget( to ) ) return;
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var first = SbToolHelpers.FindOrMakePart( from.GameObject );
		var second = SbToolHelpers.FindOrMakePart( to.GameObject );
		var link = SbToolHelpers.Connect( Player, first, second, from.WorldPosition(), to.WorldPosition(), valveOutput, tint, Math.Clamp( width, 0.5f, 8f ), false );
		if ( !link.IsValid() ) return;

		AddUndoObject( link.GameObject, "Resource Link" );
		Track( link.GameObject );
		FirePostToolAction( ToolInput.Primary );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestUnlink( SelectionPoint target )
	{
		if ( !target.IsValid() || !CanTarget( target ) || !FireToolAction( ToolInput.Secondary ) ) return;
		foreach ( var link in SbLink.On( SbToolHelpers.FindPart( target.GameObject ) ) ) link.Cut();
		FirePostToolAction( ToolInput.Secondary );
	}
}

/// <summary>
/// Pick many devices, then link them all to one node.
/// </summary>
[Title( "Smart Link" ), Icon( "🕸️" ), ClassName( "sb_smartlink" ), Group( "Spacebuild" )]
public sealed class SbSmartLinkTool : ToolMode
{
	[Property, Title( "Cable Colour" )] public Color Tint { get; set; } = new Color( 0.35f, 0.65f, 1f );
	[Property, Title( "Cable Width" ), Range( 0.5f, 8f ), Step( 0.5f )] public float Width { get; set; } = 2f;

	readonly List<GameObject> _picked = new List<GameObject>();
	bool _onNode;
	int _batch;

	public override string Description => "Link many devices to one node at once";

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => _onNode && _picked.Count > 0 ? "Link " + _picked.Count.ToString() + " picked to this node" : "Pick or unpick a device", OnPick );
		RegisterAction( ToolInput.Secondary, () => "Link " + _picked.Count.ToString() + (_onNode ? " picked to this node" : " picked to the nearest node"), OnLink );
		RegisterAction( ToolInput.Reload, () => "Forget picked", OnForget );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		_picked.Clear();
	}

	public override void OnControl()
	{
		var hit = TraceSelect();
		IsValidState = hit.IsValid() && SbToolHelpers.IsLinkable( hit.GameObject );
		_onNode = hit.IsValid() && SbToolHelpers.FindPart( hit.GameObject ) is SbNode;
		base.OnControl();

		_picked.RemoveAll( x => !x.IsValid() );
		foreach ( var target in _picked ) DebugOverlay.Box( target.GetBounds(), Color.Cyan );
	}

	void OnPick()
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() || !SbToolHelpers.IsLinkable( hit.GameObject ) ) return;
		var part = SbToolHelpers.FindPart( hit.GameObject );
		if ( part is SbNode )
		{
			if ( _picked.Count == 0 ) SbToolHelpers.TellMe( "Click the devices first, then the node." );
			else LinkTo( part, hit );
			return;
		}
		var target = part.IsValid() ? part.GameObject : hit.GameObject;
		if ( !_picked.Remove( target ) ) _picked.Add( target );
		ShootEffects( hit );
	}

	void OnLink()
	{
		if ( _picked.Count == 0 )
		{
			SbToolHelpers.TellMe( "Nothing picked yet. Click the devices first." );
			return;
		}

		var hit = TraceSelect();
		SbPart node = hit.IsValid() ? SbToolHelpers.FindPart( hit.GameObject ) as SbNode : null;
		if ( !node.IsValid() ) node = SbToolHelpers.FindNodeFor( Scene, _picked, Player.Network.Owner );
		if ( !node.IsValid() )
		{
			SbToolHelpers.TellMe( SbToolHelpers.NeedsNode );
			return;
		}
		LinkTo( node, hit );
	}

	void LinkTo( SbPart node, SelectionPoint hit )
	{
		RequestLink( new List<GameObject>( _picked ), node.GameObject, Tint, Width );
		_picked.Clear();
		if ( hit.IsValid() ) ShootEffects( hit );
	}

	void OnForget() => _picked.Clear();

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestLink( List<GameObject> targets, GameObject target, Color tint, float width )
	{
		var node = SbToolHelpers.FindPart( target ) as SbNode;
		if ( targets == null || !node.IsValid() || !CanTarget( target ) ) return;
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		// One undo takes back the whole batch
		_batch++;
		var linked = 0;
		var far = 0;
		var failed = 0;
		foreach ( var picked in targets )
		{
			if ( !picked.IsValid() ) continue;
			var part = CanTarget( picked ) ? SbToolHelpers.FindOrMakePart( picked ) : null;
			SbLinkKind kind;
			if ( !SbToolHelpers.FindKind( part, node, false, out kind ) )
			{
				failed++;
				continue;
			}
			if ( (part.WorldPosition - node.WorldPosition).Length > SbLink.Reach( part, node, kind ) )
			{
				far++;
				continue;
			}

			var link = SbToolHelpers.Connect( Player, part, node, part.WorldPosition, node.WorldPosition, false, tint, Math.Clamp( width, 0.5f, 8f ), true );
			if ( !link.IsValid() )
			{
				failed++;
				continue;
			}
			AddUndoObject( link.GameObject, "Smart Link", _batch );
			Track( link.GameObject );
			linked++;
		}

		var message = "Linked " + linked.ToString() + (linked == 1 ? " device" : " devices");
		if ( far > 0 ) message += ", " + far.ToString() + " too far away (this node reaches " + node.CurrentRange.ToString( "0" ) + ")";
		if ( failed > 0 ) message += ", " + failed.ToString() + " can't be linked";
		SbToolHelpers.Tell( Player, message, far > 0 || failed > 0 );
		FirePostToolAction( ToolInput.Secondary );
	}
}

/// <summary>
/// Links every unlinked device you own within a node's range.
/// </summary>
[Title( "Auto Link" ), Icon( "✨" ), ClassName( "sb_autolink" ), Group( "Spacebuild" )]
public sealed class SbAutoLinkTool : ToolMode
{
	[Property, Title( "Cable Colour" )] public Color Tint { get; set; } = new Color( 0.35f, 0.65f, 1f );
	[Property, Title( "Cable Width" ), Range( 0.5f, 8f ), Step( 0.5f )] public float Width { get; set; } = 2f;

	bool _onNode;
	int _batch;

	public override string Description => "Link everything you own near a node";

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => _onNode ? "Link everything in range of this node" : "Link everything near the closest node", OnLink );
	}

	public override void OnControl()
	{
		var hit = TraceSelect();
		_onNode = hit.IsValid() && SbToolHelpers.FindPart( hit.GameObject ) is SbNode;
		IsValidState = hit.IsValid() && SbToolHelpers.FindPart( hit.GameObject ).IsValid();
		base.OnControl();
	}

	void OnLink()
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() ) return;
		var part = SbToolHelpers.FindPart( hit.GameObject );
		if ( !part.IsValid() )
		{
			SbToolHelpers.TellMe( "Aim at a resource node, or at a device near one." );
			return;
		}
		SbPart node = part as SbNode;
		if ( !node.IsValid() ) node = SbToolHelpers.FindNodeFor( Scene, new List<GameObject> { part.GameObject }, Player.Network.Owner );
		if ( !node.IsValid() )
		{
			SbToolHelpers.TellMe( SbToolHelpers.NeedsNode );
			return;
		}
		RequestAutoLink( node.GameObject, Tint, Width );
		ShootEffects( hit );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestAutoLink( GameObject target, Color tint, float width )
	{
		var node = SbToolHelpers.FindPart( target ) as SbNode;
		if ( !node.IsValid() || !CanTarget( target ) || !FireToolAction( ToolInput.Primary ) ) return;

		// One undo takes back the whole batch
		_batch++;
		var count = 0;
		foreach ( var part in Scene.GetAllComponents<SbPart>().ToList() )
		{
			if ( part is SbNode || part is SbValve || part is SbPump || part is SbDevTree ) continue;
			if ( part.Holder.Net != null || SbLink.On( part ).Count > 0 ) continue;
			if ( !SbToolHelpers.IsMine( part.GameObject, Rpc.Caller ) ) continue;

			var link = SbToolHelpers.Connect( Player, part, node, part.WorldPosition, node.WorldPosition, false, tint, Math.Clamp( width, 0.5f, 8f ), true );
			if ( !link.IsValid() ) continue;
			AddUndoObject( link.GameObject, "Auto Link", _batch );
			Track( link.GameObject );
			count++;
		}
		SbToolHelpers.Tell( Player, count == 0 ? "Nothing unlinked in range" : "Linked " + count.ToString() + " devices", count == 0 );
		FirePostToolAction( ToolInput.Primary );
	}
}

/// <summary>
/// Puts gravity plating on props, so you can walk on them in space.
/// </summary>
[Title( "Gravity Plating" ), Icon( "🧲" ), ClassName( "sb_gravplate" ), Group( "Spacebuild" )]
public sealed class SbGravPlateTool : ToolMode
{
	public override string Description => "Walk on props in zero gravity";

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => "Add gravity plating", () => OnPlate( true ) );
		RegisterAction( ToolInput.Secondary, () => "Remove gravity plating", () => OnPlate( false ) );
	}

	public override void OnControl()
	{
		var hit = TraceSelect();
		IsValidState = hit.IsValid() && !hit.IsWorld && !hit.IsPlayer;
		base.OnControl();
	}

	void OnPlate( bool add )
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() || hit.IsWorld || hit.IsPlayer ) return;
		RequestPlate( hit.GameObject, add );
		ShootEffects( hit );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestPlate( GameObject target, bool add )
	{
		if ( !target.IsValid() || IsWorldObject( target ) || !CanTarget( target ) ) return;
		var input = add ? ToolInput.Primary : ToolInput.Secondary;
		if ( !FireToolAction( input ) ) return;

		var root = SbShip.PartOf( target );
		var plate = root.GetComponent<SbGravPlate>( true );
		if ( add && !plate.IsValid() ) root.AddComponent<SbGravPlate>();
		if ( !add && plate.IsValid() ) plate.Destroy();
		root.Network.Refresh();
		FirePostToolAction( input );
	}
}

/// <summary>
/// Repairs devices, and prints everything about one to the host's console.
/// </summary>
[Title( "Device Repair" ), Icon( "🔧" ), ClassName( "sb_repair" ), Group( "Spacebuild" )]
public sealed class SbRepairTool : ToolMode
{
	public override string Description => "Repair Spacebuild devices";

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => "Repair", OnRepair );
		RegisterAction( ToolInput.Secondary, () => "Print details to the host console", OnInspect );
	}

	public override void OnControl()
	{
		var hit = TraceSelect();
		IsValidState = hit.IsValid() && SbToolHelpers.FindPart( hit.GameObject ).IsValid();
		base.OnControl();
	}

	void OnRepair()
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() || !SbToolHelpers.FindPart( hit.GameObject ).IsValid() ) return;
		RequestRepair( hit.GameObject );
		ShootEffects( hit );
	}

	void OnInspect()
	{
		var hit = TraceSelect();
		if ( hit.IsValid() ) RequestInspect( hit.GameObject );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestRepair( GameObject target )
	{
		var device = SbToolHelpers.FindPart( target ) as SbDevice;
		if ( !device.IsValid() || !CanTarget( target ) || !FireToolAction( ToolInput.Primary ) ) return;
		device.StartRepair();
		FirePostToolAction( ToolInput.Primary );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestInspect( GameObject target )
	{
		var part = SbToolHelpers.FindPart( target );
		if ( !part.IsValid() || !CanTarget( target ) ) return;
		Log.Info( "[Spacebuild] " + part.DisplayName + " in " + (part.Environment != null ? part.Environment.Name : "no environment") );
		foreach ( var pair in part.Holder.Stores )
			Log.Info( "  own " + pair.Key + ": " + pair.Value.Value.ToString( "0" ) + " / " + pair.Value.Max.ToString( "0" ) + ", reachable " + part.Holder.Amount( pair.Key ).ToString( "0" ) );
		foreach ( var link in SbLink.On( part ) )
			Log.Info( "  " + link.Kind.ToString() + " cable to " + (link.FarSide( part ).IsValid() ? link.FarSide( part ).DisplayName : "nothing") );
	}
}
