/// <summary>
/// What a cable connects.
/// </summary>
public enum SbLinkKind
{
	/// <summary>A device to a resource node.</summary>
	Device,
	/// <summary>Two resource nodes, sharing both ways.</summary>
	Nodes,
	/// <summary>A pump to the node it pumps from and to.</summary>
	PumpNode,
	/// <summary>Two pumps docked together.</summary>
	Pumps,
	/// <summary>A valve to the node on its input side.</summary>
	ValveInput,
	/// <summary>A valve to the node on its output side.</summary>
	ValveOutput,
	/// <summary>An entity valve to the device it switches.</summary>
	ValveDevice
}

/// <summary>
/// One end of a resource cable. Both ends are small objects parented to what they connect, paired with
/// Sandbox's ManualLink. That way the duplicator, saves, undo and the remover all understand cables.
/// </summary>
[Hide]
public sealed class SbLink : Component
{
	[Property, Sync] public GameObject Other { get; set; }
	[Property, Sync] public SbLinkKind Kind { get; set; }

	/// <summary>
	/// Only one end draws the cable and applies the connection.
	/// </summary>
	[Property, Sync] public bool IsPrimary { get; set; }
	[Property, Sync] public Color Tint { get; set; } = Color.White;
	[Property, Sync] public float Width { get; set; } = 2f;

	LineRenderer _line;
	bool _drawnDead;
	SbPart _first;
	SbPart _second;
	bool _attached;

	/// <summary>
	/// Still plugged in, but a damaged node can't pass anything through it.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool Dead { get; set; }

	/// <summary>
	/// The part this end is stuck to.
	/// </summary>
	public SbPart Part => GameObject.Parent.IsValid() ? GameObject.Parent.GetComponentInParent<SbPart>( true ) : null;

	public SbPart OtherPart
	{
		get
		{
			if ( !Other.IsValid() ) return null;
			var end = Other.GetComponent<SbLink>( true );
			return end.IsValid() ? end.Part : null;
		}
	}

	/// <summary>
	/// Connect two parts with a cable. Host only.
	/// </summary>
	public static SbLink Create( SbPart first, SbPart second, Vector3 firstPosition, Vector3 secondPosition, SbLinkKind kind, Color tint, float width )
	{
		var firstEnd = new GameObject( first.GameObject, false, "resource cable" );
		var secondEnd = new GameObject( second.GameObject, false, "resource cable" );
		firstEnd.WorldPosition = firstPosition;
		secondEnd.WorldPosition = secondPosition;

		firstEnd.AddComponent<ManualLink>().Body = secondEnd;
		secondEnd.AddComponent<ManualLink>().Body = firstEnd;

		var link = firstEnd.AddComponent<SbLink>();
		link.Other = secondEnd;
		link.Kind = kind;
		link.IsPrimary = true;
		link.Tint = tint;
		link.Width = width;

		var otherLink = secondEnd.AddComponent<SbLink>();
		otherLink.Other = firstEnd;
		otherLink.Kind = kind;

		secondEnd.NetworkSpawn();
		firstEnd.NetworkSpawn();
		firstEnd.Enabled = true;
		secondEnd.Enabled = true;
		return link;
	}

	/// <summary>
	/// Every cable attached to a part, as the end that applies it.
	/// </summary>
	public static List<SbLink> On( SbPart part )
	{
		var found = new List<SbLink>();
		if ( !part.IsValid() ) return found;

		foreach ( var end in part.GameObject.GetComponentsInChildren<SbLink>( true ) )
		{
			var link = end;
			if ( !end.IsPrimary && end.Other.IsValid() ) link = end.Other.GetComponent<SbLink>( true );
			if ( link.IsValid() && link.IsPrimary && !link.GameObject.IsDestroyed && !found.Contains( link ) ) found.Add( link );
		}
		return found;
	}

	/// <summary>
	/// The part at the far side of this cable from the one given.
	/// </summary>
	public SbPart FarSide( SbPart part )
	{
		var mine = Part;
		return mine == part ? OtherPart : mine;
	}

	/// <summary>
	/// Disconnect and remove both ends.
	/// </summary>
	public void Cut()
	{
		Detach();
		var other = Other;
		GameObject.Destroy();
		if ( other.IsValid() ) other.Destroy();
	}

	/// <summary>
	/// Apply the connection when both sides are ready, and snap the cable when they get too far apart.
	/// </summary>
	public void HostThink()
	{
		if ( !IsPrimary || GameObject.IsDestroyed ) return;

		if ( !_attached )
		{
			var first = Part;
			var second = OtherPart;
			if ( !first.IsValid() || !second.IsValid() ) return;
			first.Prepare();
			second.Prepare();
			Attach( first, second );
		}

		if ( !_first.IsValid() || !_second.IsValid() )
		{
			Cut();
			return;
		}

		if ( (_first.WorldPosition - _second.WorldPosition).Length > Reach( _first, _second, Kind ) )
		{
			_first.PlaySound( SbSounds.Snap );
			_second.PlaySound( SbSounds.Snap );
			Cut();
			return;
		}

		var dead = IsDead();
		if ( dead == Dead ) return;
		Dead = dead;
		if ( dead ) Disconnect();
		else Connect();
	}

	/// <summary>
	/// Only the cables a node shares its pool through can go dead. Pumps and valves break in their own way.
	/// </summary>
	bool IsDead()
	{
		if ( Kind != SbLinkKind.Device && Kind != SbLinkKind.Nodes ) return false;
		var first = _first as SbNode;
		var second = _second as SbNode;
		if ( first != null && first.Dropped ) return true;
		if ( second != null && second.Dropped ) return true;

		var range = 0f;
		if ( first != null ) range = MathF.Max( range, first.CurrentRange );
		if ( second != null ) range = MathF.Max( range, second.CurrentRange );
		return (_first.WorldPosition - _second.WorldPosition).Length > range;
	}

	/// <summary>
	/// How long a cable between these can be. Two nodes use whichever reaches further.
	/// </summary>
	public static float Reach( SbPart first, SbPart second, SbLinkKind kind )
	{
		if ( kind == SbLinkKind.Pumps ) return 768f;
		if ( kind == SbLinkKind.ValveDevice ) return 512f;

		var range = 0f;
		if ( first is SbNode ) range = MathF.Max( range, ((SbNode)first).Range );
		if ( second is SbNode ) range = MathF.Max( range, ((SbNode)second).Range );
		return range;
	}

	void Attach( SbPart first, SbPart second )
	{
		_first = first;
		_second = second;
		_attached = true;
		Dead = false;
		Connect();
	}

	void Connect()
	{
		var first = _first;
		var second = _second;
		if ( Kind == SbLinkKind.Device )
		{
			var node = first as SbNode ?? second as SbNode;
			var device = first is SbNode ? second : first;
			if ( node != null ) device.Holder.Link( node.Net );
		}
		else if ( Kind == SbLinkKind.Nodes )
		{
			var node = first as SbNode;
			var other = second as SbNode;
			if ( node != null && other != null ) node.Net.Join( other.Net );
		}
		else
		{
			first.OnLinked( second, Kind );
			second.OnLinked( first, Kind );
		}
	}

	void Detach()
	{
		if ( !_attached ) return;
		_attached = false;
		if ( !Dead ) Disconnect();
	}

	void Disconnect()
	{
		// Plain references: the parts may already be destroyed, their networks still need settling
		if ( Kind == SbLinkKind.Device )
		{
			var device = _first is SbNode ? _second : _first;
			device.Holder.Unlink();
		}
		else if ( Kind == SbLinkKind.Nodes )
		{
			var node = _first as SbNode;
			var other = _second as SbNode;
			if ( node != null && other != null ) node.Net.Part( other.Net );
		}
		else
		{
			_first.OnUnlinked( _second, Kind );
			_second.OnUnlinked( _first, Kind );
		}
	}

	protected override void OnDestroy()
	{
		Detach();
	}

	protected override void OnUpdate()
	{
		if ( !IsPrimary || !Other.IsValid() )
		{
			if ( _line.IsValid() ) _line.Enabled = false;
			return;
		}

		if ( !_line.IsValid() )
		{
			var go = new GameObject( GameObject, true, "cable line" );
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			_line = go.AddComponent<LineRenderer>();
			_line.Points = new List<GameObject> { GameObject, Other };
			_line.Color = Tint;
			_line.Width = Width;
		}

		_line.Enabled = true;
		if ( _drawnDead == Dead ) return;
		_drawnDead = Dead;
		_line.Color = Dead ? new Color( 0.15f, 0.15f, 0.15f ) : Tint;
	}
}
