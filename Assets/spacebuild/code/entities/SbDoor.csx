/// <summary>
/// One model a door can have, with its timing and sounds from SBEP.
/// </summary>
public sealed class SbDoorStyle
{
	public string Model;

	/// <summary>
	/// Seconds after it starts opening until you can walk through.
	/// </summary>
	public float ClearAfter;

	/// <summary>
	/// Seconds after it starts closing until it blocks the way again.
	/// </summary>
	public float SolidAfter;

	public List<SbDoorCue> Opening;
	public List<SbDoorCue> Closing;
}

/// <summary>
/// A sound at a moment of a door's movement.
/// </summary>
public sealed class SbDoorCue
{
	public float Time;
	public string Sound;
}

/// <summary>
/// Where a door goes in a frame, and which models fit there.
/// </summary>
public sealed class SbDoorSlot
{
	public List<SbDoorStyle> Styles;
	public Vector3 Position;
	public Rotation Rotation;
}

/// <summary>
/// The door frames of the Spacebuild Enhancement Pack and the doors that go in them. Ported from
/// autorun/sbep_model_lists.lua and entities/sbep_base_door/init.lua by Hysteria, see licenses/SBEP.md.
/// </summary>
public static class SbDoorFrames
{
	static readonly Dictionary<string, List<SbDoorSlot>> Known = new Dictionary<string, List<SbDoorSlot>>();

	/// <summary>
	/// The doors of a frame, or null when this model isn't one.
	/// </summary>
	public static List<SbDoorSlot> For( Model model )
	{
		if ( model == null ) return null;
		if ( Known.Count == 0 ) Read();
		List<SbDoorSlot> slots;
		return Known.TryGetValue( SbPartPoints.KeyOf( model ), out slots ) ? slots : null;
	}

	public static List<SbDoorSlot> For( GameObject target )
	{
		var renderer = SbPartPoints.RendererOf( target );
		return renderer.IsValid() ? For( renderer.Model ) : null;
	}

	static void Read()
	{
		var kinds = new Dictionary<string, List<SbDoorStyle>>();
		foreach ( var line in Kinds.Split( '\n' ) )
		{
			var fields = line.Trim().Split( '|' );
			if ( fields.Length < 2 ) continue;
			var styles = new List<SbDoorStyle>();
			for ( var i = 1; i < fields.Length; i++ )
			{
				var parts = fields[i].Split( ';' );
				styles.Add( new SbDoorStyle
				{
					Model = "spacebuild/models/sbep/" + parts[0] + ".vmdl",
					ClearAfter = SbPartPoints.Numbers( parts[1], 1 )[0],
					SolidAfter = SbPartPoints.Numbers( parts[2], 1 )[0],
					Opening = Cues( parts[3] ),
					Closing = Cues( parts[4] )
				} );
			}
			kinds[fields[0]] = styles;
		}

		foreach ( var line in Frames.Split( '\n' ) )
		{
			var fields = line.Trim().Split( '|' );
			if ( fields.Length < 2 ) continue;
			var slots = new List<SbDoorSlot>();
			for ( var i = 1; i < fields.Length; i++ )
			{
				var parts = fields[i].Split( ';' );
				var position = SbPartPoints.Numbers( parts.Length > 1 ? parts[1] : "", 3 );
				var angles = SbPartPoints.Numbers( parts.Length > 2 ? parts[2] : "", 3 );
				slots.Add( new SbDoorSlot
				{
					Styles = kinds[parts[0]],
					Position = new Vector3( position[0], position[1], position[2] ),
					Rotation = Rotation.From( angles[0], angles[1], angles[2] )
				} );
			}
			Known[fields[0]] = slots;
		}
	}

	static List<SbDoorCue> Cues( string text )
	{
		var cues = new List<SbDoorCue>();
		foreach ( var cue in text.Split( ' ' ) )
		{
			var sound = SbSounds.DoorMove;
			if ( cue.EndsWith( "K" ) ) sound = SbSounds.DoorKnock;
			else if ( cue.EndsWith( "E" ) ) sound = SbSounds.DoorEnd;
			else if ( cue.EndsWith( "F" ) ) sound = SbSounds.DoorField;
			cues.Add( new SbDoorCue { Time = SbPartPoints.Numbers( cue.Substring( 0, cue.Length - 1 ), 1 )[0], Sound = sound } );
		}
		return cues;
	}

	// kind|model;clear after;solid after;opening sounds;closing sounds|...
	const string Kinds = @"
AnimS1|smallbridge/sents/sbadoors1a;2;1;0M 1.45K 2.75E;0M 1.45K 2.75E|smallbridge/sents/sbadoors1;2;1;0M 1.45K 2.75E;0M 1.45K 2.75E|smallbridge/sents/forcedoor;0.52;0.88;0F 0.4K 0.95E;0M 0.4K 0.95F
AnimS2|smallbridge/sents/sbadoors2a;1;1;0M 1.95E;0M 1.95E|smallbridge/sents/sbadoors2;1;1;0M 1.95E;0M 1.95E|smallbridge/sents/sbadoors3;1.5;0.5;0M 1.95E;0M 1.95E|smallbridge/sents/forcesquare;0.52;0.88;0F 0.4K 0.95E;0M 0.4K 0.95F
AnimT|smallbridge/sents/sbadoort;1;1;0M 1.95E;0M 1.95E|smallbridge/sents/sbadoort2;1.5;0.5;0M 1.95E;0M 1.95E|smallbridge/sents/forcetall;0.52;0.88;0F 0.4K 0.95E;0M 0.4K 0.95F
SIris|smallbridge/sents/sbadoorsirisa;2;1;0M 0.9K 2.65E;0M 1.95K 2.75E|smallbridge/sents/sbadoorsiris;2;1;0M 0.9K 2.65E;0M 1.95K 2.75E
AnimW|smallbridge/sents/sbadoorwb;1.5;1.5;0M 0.95K 1.95K 2.95E;0M 0.95K 1.95K 2.95E|smallbridge/sents/sbadoorwa;1.5;1.5;0M 0.95K 1.95K 2.95E;0M 0.95K 1.95K 2.95E|smallbridge/sents/forcewide;0.52;0.88;0F 0.4K 0.95E;0M 0.4K 0.95F
AnimL|smallbridge/sents/sbadoorla;1.5;1.5;0M 0.8K 1.6K 2.4K 2.9E;0M 1.35K 2.15K 2.9E|smallbridge/sents/sbadoorl;1.5;1.5;0M 0.8K 1.6K 2.4K 2.9E;0M 1.35K 2.15K 2.9E
Insert|smallbridge/sents/insertdoor;1;1;0M 1.95E;0M 1.95E
Sly1|slyfo/slyadoor1;0.5;1.5;0M 1.8E;0M 1.8E
SlyDHatch|slyfo/doublehatchdoor;1;1;0M 1.95E;0M 1.95E|slyfo/doublehatchdoor2;1;1;0M 1.95E;0M 1.95E|slyfo/doublehatchdoor3;2;1;0M 1.95E;0M 1.95E
d12MBSFrame|slyfo/d12mbdoorn;2;3;0M 1.8E;0M 1.8E
DBS|smallbridge/sents/sbadoordbs;4;1.5;0M 1.3K 2.6K 3.9E 4.9K;0M 2.6K 3.95K 4.9E
Hull|smallbridge/sents/sbahulldse;1.5;1.5;0M 0.95K 1.95K 2.85E;0M 0.95K 1.95K 2.9E
ElevHatch_S|smallbridge/sents/sbahatchelevs;0.6;0.4;0M 0.4K 0.95E;0M 0.4K 0.95E
ElevHatch_L|smallbridge/sents/sbahatchelevl;0.6;1;0M 1K 1.9E;0M 1K 1.9E
ModBridge_11a|cerus/modbridge/misc/doors/door11a_anim;1.5;2;0K 0.5M 1.5K 3.4E;0M 1.5K 2.3E 3M 3.6K
ModBridge_11b|cerus/modbridge/misc/doors/door11b_anim;0.52;0.88;0F 0.4K 0.95E;0M 0.4K 0.95F
ModBridge_12b|cerus/modbridge/misc/doors/door12b_anim;0.52;0.88;0F 0.4K 0.95E;0M 0.4K 0.95F
ModBridge_12a|cerus/modbridge/misc/doors/door12a_anim;1.5;1.5;0M 0.9K 1.9K 2.7E;0M 0.9K 1.9K 2.7E
ModBridge_13a|cerus/modbridge/misc/doors/door13a_anim;2;3.5;0M 1K 1.9E;0M 1K 1.9E
ModBridge_23a|cerus/modbridge/misc/doors/door23a_anim;4;1.5;0M 0.9M 2.8K 5E;0K 2.4K 3.4M 4.4K 5.2E
ModBridge_33a|cerus/modbridge/misc/doors/door33a_anim;1.6;1.2;0M 1K 1.9E;0M 1K 1.9E
ACC_Furnace1|cerus/modbridge/misc/accessories/acc_furnace1_anim;0.2;0.8;0M 1E;0K 1M
";

	// frame|kind;position;angles|...
	const string Frames = @"
cerus/modbridge/misc/accessories/acc_furnace1|ACC_Furnace1
cerus/modbridge/misc/doors/door11a|ModBridge_11a
cerus/modbridge/misc/doors/door11b|ModBridge_11b
cerus/modbridge/misc/doors/door12a|ModBridge_12a
cerus/modbridge/misc/doors/door12b|ModBridge_12b
cerus/modbridge/misc/doors/door13a|ModBridge_13a
cerus/modbridge/misc/doors/door23a|ModBridge_23a
cerus/modbridge/misc/doors/door33a|ModBridge_33a
mandrac/smallbridgeaddon/2room|Insert;34.5,7.62,65.1|Insert;-34.5,7.62,65.1
sbep_community/d12mbsframe|d12MBSFrame
slyfo/doublehatch|SlyDHatch
slyfo/slypaneldoor1|Sly1
smallbridge/elevators_large/sblelevb|ElevHatch_L;0,0,60.45|AnimW;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevbe|ElevHatch_L;0,0,60.45|AnimW;176.7,0,0|AnimW;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevbedh|ElevHatch_L;0,0,190.65|AnimL;176.7,0,0|AnimL;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevbr|ElevHatch_L;0,0,60.45|AnimW;176.7,0,0|AnimW;0,176.7,0;0,90,0
smallbridge/elevators_large/sblelevbt|ElevHatch_L;0,0,60.45|AnimW;176.7,0,0|AnimW;0,176.7,0;0,90,0|AnimW;0,-176.7,0;0,-90,0
smallbridge/elevators_large/sblelevbx|ElevHatch_L;0,0,60.45|AnimW;176.7,0,0|AnimW;-176.7,0,0;0,180,0|AnimW;0,176.7,0;0,90,0|AnimW;0,-176.7,0;0,-90,0
smallbridge/elevators_large/sblelevm|ElevHatch_L;0,0,60.45|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevme|ElevHatch_L;0,0,60.45|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevmedh|ElevHatch_L;0,0,190.65|ElevHatch_L;0,0,-60.45;0,180,0|AnimL;176.7,0,0|AnimL;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevmr|ElevHatch_L;0,0,60.45|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;0,176.7,0;0,90,0
smallbridge/elevators_large/sblelevmt|ElevHatch_L;0,0,60.45|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;0,176.7,0;0,90,0|AnimW;0,-176.7,0;0,-90,0
smallbridge/elevators_large/sblelevmx|ElevHatch_L;0,0,60.45|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;-176.7,0,0;0,180,0|AnimW;0,176.7,0;0,90,0|AnimW;0,-176.7,0;0,-90,0
smallbridge/elevators_large/sblelevt|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevte|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevtedh|ElevHatch_L;0,0,-60.45;0,180,0|AnimL;176.7,0,0|AnimL;-176.7,0,0;0,180,0
smallbridge/elevators_large/sblelevtr|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;0,176.7,0;0,90,0
smallbridge/elevators_large/sblelevtt|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;0,176.7,0;0,90,0|AnimW;0,-176.7,0;0,-90,0
smallbridge/elevators_large/sblelevtx|ElevHatch_L;0,0,-60.45;0,180,0|AnimW;176.7,0,0|AnimW;-176.7,0,0;0,180,0|AnimW;0,176.7,0;0,90,0|AnimW;0,-176.7,0;0,-90,0
smallbridge/elevators_small/sbselevb|ElevHatch_S;0,0,60.45|AnimS2;60.45,0,0
smallbridge/elevators_small/sbselevbe|ElevHatch_S;0,0,60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevbedh|ElevHatch_S;0,0,190.65|AnimT;60.45,0,0|AnimT;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevbedw|ElevHatch_S;0,0,60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevbr|ElevHatch_S;0,0,60.45|AnimS2;60.45,0,0|AnimS2;0,60.45,0;0,270,0
smallbridge/elevators_small/sbselevbt|ElevHatch_S;0,0,60.45|AnimS2;60.45,0,0|AnimS2;0,60.45,0;0,90,0|AnimS2;0,-60.45,0;0,-90,0
smallbridge/elevators_small/sbselevbx|ElevHatch_S;0,0,60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0|AnimS2;0,60.45,0;0,90,0|AnimS2;0,-60.45,0;0,-90,0
smallbridge/elevators_small/sbselevm|ElevHatch_S;0,0,60.45|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0
smallbridge/elevators_small/sbselevme|ElevHatch_S;0,0,60.45|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevmedh|ElevHatch_S;0,0,190.65|ElevHatch_S;0,0,-60.45|AnimT;60.45,0,0|AnimT;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevmedw|ElevHatch_S;0,0,60.45|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevmr|ElevHatch_S;0,0,60.45|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;0,60.45,0;0,270,0
smallbridge/elevators_small/sbselevmt|ElevHatch_S;0,0,60.45|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;0,60.45,0;0,90,0|AnimS2;0,-60.45,0;0,-90,0
smallbridge/elevators_small/sbselevmx|ElevHatch_S;0,0,60.45|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0|AnimS2;0,60.45,0;0,90,0|AnimS2;0,-60.45,0;0,-90,0
smallbridge/elevators_small/sbselevt|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0
smallbridge/elevators_small/sbselevte|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevtedh|ElevHatch_S;0,0,-60.45|AnimT;60.45,0,0|AnimT;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevtedw|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0
smallbridge/elevators_small/sbselevtr|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;0,60.45,0;0,270,0
smallbridge/elevators_small/sbselevtt|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;0,60.45,0;0,90,0|AnimS2;0,-60.45,0;0,-90,0
smallbridge/elevators_small/sbselevtx|ElevHatch_S;0,0,-60.45|AnimS2;60.45,0,0|AnimS2;-60.45,0,0;0,180,0|AnimS2;0,60.45,0;0,90,0|AnimS2;0,-60.45,0;0,-90,0
smallbridge/panels/sbpaneldbsmall|DBS
smallbridge/panels/sbpaneldockin|AnimS2
smallbridge/panels/sbpaneldockout|AnimS2
smallbridge/panels/sbpaneldoor|AnimS1
smallbridge/panels/sbpaneldoordh|AnimT
smallbridge/panels/sbpaneldoordhdw|AnimL
smallbridge/panels/sbpaneldoordw|AnimS1
smallbridge/panels/sbpaneldoordw2|AnimS1;0,111.6,0;0,180,0|AnimS1;0,-111.6,0
smallbridge/panels/sbpaneldooriris|SIris
smallbridge/panels/sbpaneldoorsquare|AnimS2
smallbridge/panels/sbpaneldoorsquaredw|AnimS2
smallbridge/panels/sbpaneldoorsquaredw2|AnimS2;0,111.6,0;0,180,0|AnimS2;0,-111.6,0
smallbridge/panels/sbpaneldoorwide|AnimW
smallbridge/panels/sbpaneliris|SIris
smallbridge/ship_parts/sbhulldsdwe|Hull;0,111.6,0|Hull;0,-111.6,0;0,180,0
smallbridge/ship_parts/sbhulldse|Hull|Hull;0,0,0;0,180,0
smallbridge/ship_parts/sbhulldseb|Hull
smallbridge/ship_parts/sbhulldst|Hull
smallbridge/station_parts/sbbaydps|AnimS2;51.15,0,0|SIris;-37.2,0,-60.45;90,0,0
";
}

/// <summary>
/// Working doors and hatches in an SBEP door frame, ship part or lift section. Use it to open and close all its doors,
/// or wire them up one by one. Replaces sbep_base_door and sbep_base_door_controller.
/// </summary>
[Title( "SBEP Door" ), Category( "Spacebuild" ), Icon( "door_sliding" )]
public sealed class SbDoor : Component, Component.IPressable
{
	/// <summary>
	/// Which doors are open or opening, one bit each.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide] public int OpenDoors { get; set; }

	/// <summary>
	/// Which doors are locked, one bit each. Locked doors are closed.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide] public int LockedDoors { get; set; }

	/// <summary>
	/// Which model each door has, two bits each.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide] public int StyleBits { get; set; }

	/// <summary>
	/// Open and close by pressing use. Turn it off for doors only a button or a wire should move.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Door" ), Title( "Opens By Hand" )] public bool OpensByHand { get; set; } = true;

	/// <summary>
	/// 0 is closed, 0.5 moving and 1 open, as in SBEP. The average when there are more doors.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Open" )]
	public SignalOutput OpenOutput { get; set; } = new SignalOutput();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Locked" )]
	public SignalOutput LockedOutput { get; set; } = new SignalOutput();

	readonly List<SbDoorLeaf> _leaves = new List<SbDoorLeaf>();
	List<SbDoorSlot> _slots;
	Model _model;
	ModelRenderer _frame;

	int All => _slots == null ? 0 : (1 << _slots.Count) - 1;

	/// <summary>
	/// How many doors this frame has.
	/// </summary>
	public int Count => _slots == null ? 0 : _slots.Count;

	public bool IsOpen( int door ) => (OpenDoors & (1 << door)) != 0;

	/// <summary>
	/// Whether you can walk through this door right now.
	/// </summary>
	public bool IsClear( int door ) => door >= 0 && door < _leaves.Count && !_leaves[door].Solid;

	public int StyleOf( int door ) => (StyleBits >> (door * 2)) & 3;

	/// <summary>
	/// The door this object is, or -1.
	/// </summary>
	public int IndexOf( GameObject target )
	{
		for ( var i = 0; i < _leaves.Count; i++ )
			if ( _leaves[i].Object.IsValid() && _leaves[i].Object == target ) return i;
		return -1;
	}

	// ------------------------------------------------------------------ host

	/// <summary>
	/// Open or close some doors, one bit each. Locked ones stay closed. Host only.
	/// </summary>
	public void SetOpen( int doors, bool open )
	{
		if ( !Networking.IsHost ) return;
		OpenDoors = open ? OpenDoors | (doors & All & ~LockedDoors) : OpenDoors & ~doors;
	}

	/// <summary>
	/// Lock or unlock some doors. Locking closes them. Host only.
	/// </summary>
	public void SetLocked( int doors, bool locked )
	{
		if ( !Networking.IsHost ) return;
		LockedDoors = locked ? LockedDoors | (doors & All) : LockedDoors & ~doors;
		if ( locked ) SetOpen( doors, false );
		Send( nameof( LockedOutput ), LockedOutput, All != 0 && (LockedDoors & All) == All );
	}

	/// <summary>
	/// Open every door that isn't locked, or close them all when one is open. Host only.
	/// </summary>
	public void Toggle() => SetOpen( All, (OpenDoors & ~LockedDoors & All) == 0 );

	/// <summary>
	/// Give a door the next model that fits, or all of them when there's no such door. Host only.
	/// </summary>
	public void NextStyle( int door )
	{
		if ( !Networking.IsHost || _slots == null ) return;
		for ( var i = 0; i < _slots.Count; i++ )
		{
			if ( door >= 0 && door != i ) continue;
			var style = (StyleOf( i ) + 1) % _slots[i].Styles.Count;
			StyleBits = (StyleBits & ~(3 << (i * 2))) | (style << (i * 2));
		}
	}

	/// <summary>
	/// The last value of every signal output, by property name. Sandbox keeps its own private. Host only.
	/// </summary>
	public Dictionary<string, float> Sent { get; set; } = new Dictionary<string, float>();

	private void Send( string name, SignalOutput output, float value )
	{
		Sent[name] = value;
		output.Emit( this, value );
	}

	private void Send( string name, SignalOutput output, bool value )
	{
		Sent[name] = value ? 1f : 0f;
		output.Emit( this, value );
	}

	[SignalInput.Bool( Default = true, Id = "Open" ), Title( "Open" )]
	public void OpenSignal( bool value ) => SetOpen( All, value );

	[SignalInput.Bool( Id = "Lock" ), Title( "Lock" )]
	public void LockSignal( bool value ) => SetLocked( All, value );

	[SignalInput.Bool( Id = "Open1" ), Title( "Open Door 1" )]
	public void OpenFirstSignal( bool value ) => SetOpen( 1, value );

	[SignalInput.Bool( Id = "Open2" ), Title( "Open Door 2" )]
	public void OpenSecondSignal( bool value ) => SetOpen( 2, value );

	[SignalInput.Bool( Id = "Open3" ), Title( "Open Door 3" )]
	public void OpenThirdSignal( bool value ) => SetOpen( 4, value );

	[SignalInput.Bool( Id = "Open4" ), Title( "Open Door 4" )]
	public void OpenFourthSignal( bool value ) => SetOpen( 8, value );

	[SignalInput.Bool( Id = "Open5" ), Title( "Open Door 5" )]
	public void OpenFifthSignal( bool value ) => SetOpen( 16, value );

	[SignalInput.Bool( Id = "Open6" ), Title( "Open Door 6" )]
	public void OpenSixthSignal( bool value ) => SetOpen( 32, value );

	public bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "Open": OpenSignal( value > 0f ); return true;
			case "Lock": LockSignal( value > 0f ); return true;
			case "Open1": OpenFirstSignal( value > 0f ); return true;
			case "Open2": OpenSecondSignal( value > 0f ); return true;
			case "Open3": OpenThirdSignal( value > 0f ); return true;
			case "Open4": OpenFourthSignal( value > 0f ); return true;
			case "Open5": OpenFifthSignal( value > 0f ); return true;
			case "Open6": OpenSixthSignal( value > 0f ); return true;
		}
		return false;
	}

	// ------------------------------------------------------------------ use

	bool CanUse => OpensByHand && Count > 0 && (LockedDoors & All) != All;

	bool Component.IPressable.CanPress( Component.IPressable.Event e ) => CanUse;

	bool Component.IPressable.Press( Component.IPressable.Event e )
	{
		if ( !CanUse ) return false;
		RequestUse();
		return true;
	}

	Component.IPressable.Tooltip? Component.IPressable.GetTooltip( Component.IPressable.Event e )
	{
		if ( Count == 0 || !OpensByHand ) return null;
		if ( !CanUse ) return new Component.IPressable.Tooltip( "Locked", "lock", null );
		return new Component.IPressable.Tooltip( (OpenDoors & All) != 0 ? "Close" : "Open", "door_sliding", null );
	}

	[Rpc.Host]
	public void RequestUse()
	{
		var player = Player.FindForConnection( Rpc.Caller );
		if ( !player.IsValid() || player.Health < 1f || !CanUse ) return;
		if ( (player.WorldPosition - WorldPosition).Length > 1024f ) return;
		Toggle();
	}

	// ------------------------------------------------------------------ every player

	protected override void OnUpdate()
	{
		if ( !_frame.IsValid() ) _frame = GetComponent<ModelRenderer>( true );
		var model = _frame.IsValid() ? _frame.Model : null;
		if ( model != _model )
		{
			_model = model;
			_slots = SbDoorFrames.For( model );
			Clear();
		}
		if ( _slots == null ) return;

		while ( _leaves.Count < _slots.Count ) _leaves.Add( new SbDoorLeaf() );

		var open = 0f;
		for ( var i = 0; i < _slots.Count; i++ )
		{
			_leaves[i].Update( this, _frame, _slots[i], i );
			open += _leaves[i].Moving ? 0.5f : _leaves[i].Open ? 1f : 0f;
		}
		if ( Networking.IsHost ) Send( nameof( OpenOutput ), OpenOutput, open / _slots.Count );
	}

	protected override void OnDisabled()
	{
		Clear();
		_model = null;
		_slots = null;
	}

	void Clear()
	{
		foreach ( var leaf in _leaves ) leaf.Clear();
		_leaves.Clear();
	}
}

/// <summary>
/// The moving part of a door. Every player makes and animates their own, only what's open is networked.
/// </summary>
public sealed class SbDoorLeaf
{
	/// <summary>
	/// The object with the door's model and collision. Always the same id for everyone, so tools can point at it.
	/// </summary>
	public GameObject Object;

	/// <summary>
	/// Open or opening.
	/// </summary>
	public bool Open;

	/// <summary>
	/// Blocking the way.
	/// </summary>
	public bool Solid = true;

	public bool Moving;

	SkinnedModelRenderer _renderer;
	ModelCollider _collider;
	SbDoorStyle _style;
	float _time;
	float _duration;
	int _cue;

	public void Update( SbDoor door, ModelRenderer frame, SbDoorSlot slot, int index )
	{
		var style = slot.Styles[door.StyleOf( index ) % slot.Styles.Count];
		var open = door.IsOpen( index );
		if ( style != _style || !Object.IsValid() )
		{
			Build( door, slot, style, index );
			Open = open;
			Finish();
		}

		if ( open != Open )
		{
			// Turning around halfway starts the other animation where this one is
			var left = Moving && _duration > 0f ? 1f - Math.Clamp( _time / _duration, 0f, 1f ) : 0f;
			Open = open;
			Play( open ? "open" : "close" );
			_time = _duration * left;
			Moving = true;
			_cue = 0;
			var cues = Cues;
			while ( _cue < cues.Count && cues[_cue].Time < _time ) _cue++;
		}

		if ( Moving ) Advance();
		Match( frame );
	}

	List<SbDoorCue> Cues => Open ? _style.Opening : _style.Closing;

	void Advance()
	{
		_time += Time.Delta;
		var cues = Cues;
		while ( _cue < cues.Count && cues[_cue].Time <= _time )
		{
			SbSounds.Play( cues[_cue].Sound, Object.WorldPosition );
			_cue++;
		}

		var end = _duration;
		if ( _cue < cues.Count ) end = MathF.Max( end, cues[cues.Count - 1].Time );
		end = MathF.Max( end, Open ? _style.ClearAfter : _style.SolidAfter );

		if ( Open && _time >= _style.ClearAfter ) SetSolid( false );
		if ( !Open && _time >= _style.SolidAfter ) SetSolid( true );
		if ( _time >= end ) Finish();
		else Pose( _duration > 0f ? Math.Clamp( _time / _duration, 0f, 1f ) : 1f );
	}

	void Finish()
	{
		Moving = false;
		Play( Open ? "open" : "close" );
		_time = _duration;
		Pose( 1f );
		SetSolid( !Open );
	}

	void SetSolid( bool solid )
	{
		Solid = solid;
		if ( _collider.IsValid() && _collider.Enabled != solid ) _collider.Enabled = solid;
		// One model has no animation, so it goes away instead
		if ( _renderer.IsValid() && _duration < 0.1f ) _renderer.Enabled = solid;
	}

	void Play( string animation )
	{
		if ( !_renderer.IsValid() ) return;
		var model = _renderer.Model;
		if ( model == null || model.AnimationCount == 0 )
		{
			_duration = 0f;
			return;
		}
		_renderer.Sequence.Name = animation;
		_duration = _renderer.Sequence.Duration;
	}

	void Pose( float share )
	{
		if ( !_renderer.IsValid() || _duration <= 0f ) return;
		_renderer.Sequence.TimeNormalized = share;
	}

	void Build( SbDoor door, SbDoorSlot slot, SbDoorStyle style, int index )
	{
		Clear();
		_style = style;
		var model = Model.Load( style.Model );

		Object = new GameObject( door.GameObject, false, "door " + (index + 1).ToString() );
		// The only way a script can choose an object's id
		Object.Deserialize( Json.ParseToJsonObject( "{\"__guid\":\"" + IdFor( door.GameObject.Id, index ).ToString() + "\",\"Name\":\"" + Object.Name + "\",\"Enabled\":false}" ) );
		Object.NetworkMode = NetworkMode.Never;
		Object.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		Object.LocalPosition = slot.Position;
		Object.LocalRotation = slot.Rotation;

		_renderer = Object.AddComponent<SkinnedModelRenderer>();
		_renderer.UseAnimGraph = false;
		_renderer.Model = model;
		_renderer.Sequence.Looping = false;
		_renderer.Sequence.PlaybackRate = 0f;

		_collider = Object.AddComponent<ModelCollider>();
		_collider.Model = model;
		Object.Enabled = true;
	}

	static Guid IdFor( Guid frame, int index )
	{
		var bytes = frame.ToByteArray();
		bytes[15] = (byte)(bytes[15] ^ (0xD0 + index));
		bytes[14] = (byte)(bytes[14] ^ 0x5B);
		return new Guid( bytes );
	}

	/// <summary>
	/// Wear the frame's skin and colour.
	/// </summary>
	void Match( ModelRenderer frame )
	{
		if ( !_renderer.IsValid() || !frame.IsValid() ) return;
		if ( _renderer.Tint != frame.Tint ) _renderer.Tint = frame.Tint;
		if ( _skinOf == frame.MaterialGroup && _skinned ) return;
		_skinned = true;
		_skinOf = frame.MaterialGroup;
		_renderer.MaterialGroup = SkinFor( frame.Model, _renderer.Model, _skinOf );
	}

	bool _skinned;
	string _skinOf;

	static string SkinFor( Model frame, Model door, string skin )
	{
		if ( string.IsNullOrEmpty( skin ) || frame == null || door == null ) return null;
		for ( var i = 0; i < door.MaterialGroupCount; i++ )
			if ( door.GetMaterialGroupName( i ) == skin ) return skin;

		// Frames with windows have every skin twice, with and without glass
		var index = frame.GetMaterialGroupIndex( skin );
		if ( frame.MaterialGroupCount > 5 ) index /= 2;
		return index > 0 && index < door.MaterialGroupCount ? door.GetMaterialGroupName( index ) : null;
	}

	public void Clear()
	{
		if ( Object.IsValid() ) Object.Destroy();
		Object = null;
		_renderer = null;
		_collider = null;
		_style = null;
		_skinned = false;
	}
}
