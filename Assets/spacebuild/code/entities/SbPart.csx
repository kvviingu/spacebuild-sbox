/// <summary>
/// Anything that can be on a resource network.
/// </summary>
[Hide]
public class SbPart : Component, Global.ISaveEvents
{
	/// <summary>
	/// What this holds. Only filled in on the host.
	/// </summary>
	public SbHolder Holder = new SbHolder();

	/// <summary>
	/// Where this is. Null on a map without space. Host only.
	/// </summary>
	public SbField Environment;

	/// <summary>
	/// A line or two about this device for players looking at it, refreshed by the host every second.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public string Readout { get; set; } = "";

	/// <summary>
	/// The last value of every signal output, by property name. Sandbox keeps its own private. Host only.
	/// </summary>
	public Dictionary<string, float> Sent { get; set; } = new Dictionary<string, float>();

	protected void Send( string name, SignalOutput output, float value )
	{
		Sent[name] = value;
		output.Emit( this, value );
	}

	protected void Send( string name, SignalOutput output, bool value )
	{
		Sent[name] = value ? 1f : 0f;
		output.Emit( this, value );
	}

	/// <summary>
	/// Hands a value to one of the signal inputs by its id, for scripts outside Sandbox's own wires. False when there's no such input.
	/// </summary>
	public virtual bool ReceiveSignal( string id, float value ) => false;

	bool _prepared;

	/// <summary>
	/// Name shown to players.
	/// </summary>
	public virtual string DisplayName => GameObject.Name;

	/// <summary>
	/// The scene's Spacebuild world.
	/// </summary>
	public SbWorld World => SbWorld.For( Scene );

	protected override void OnStart()
	{
		SbWorld.For( Scene );
		if ( Networking.IsHost ) Prepare();
	}

	/// <summary>
	/// Declare resources once, before the first link or tick.
	/// </summary>
	public void Prepare()
	{
		if ( _prepared ) return;
		_prepared = true;
		Setup();
	}

	/// <summary>
	/// Declare what this stores. Runs once on the host.
	/// </summary>
	protected virtual void Setup() { }

	/// <summary>
	/// Runs right before <see cref="Think"/>.
	/// </summary>
	public virtual void BeforeThink() { }

	/// <summary>
	/// Runs once a second on the host.
	/// </summary>
	public virtual void Think() { }

	/// <summary>
	/// A cable to a pump or valve was connected. Host only.
	/// </summary>
	public virtual void OnLinked( SbPart other, SbLinkKind kind ) { }

	/// <summary>
	/// A cable to a pump or valve was removed. The other part may already be gone. Host only.
	/// </summary>
	public virtual void OnUnlinked( SbPart other, SbLinkKind kind ) { }

	/// <summary>
	/// Refresh <see cref="Readout"/>.
	/// </summary>
	public virtual void UpdateReadout()
	{
		var text = DescribeResources( Holder.Stores.Keys.ToList() );
		if ( Readout != text ) Readout = text;
	}

	protected string DescribeResources( List<string> resources )
	{
		var text = "";
		foreach ( var resource in resources )
		{
			if ( text.Length > 0 ) text += "\n";
			text += SbRes.Title( resource ) + ": " + MathF.Round( Holder.Amount( resource ) ).ToString( "N0" ) + " / " + MathF.Round( Holder.Capacity( resource ) ).ToString( "N0" );
		}
		return text;
	}

	/// <summary>
	/// Play a sound here for everyone. Call it on the host.
	/// </summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void PlaySound( string sound )
	{
		if ( string.IsNullOrEmpty( sound ) ) return;
		SbSounds.Play( sound, WorldPosition );
	}

	// Networks aren't part of the scene, so what's in the tanks goes in the save separately. Dupes always start empty.
	void Global.ISaveEvents.BeforeSave( string filename )
	{
		if ( !Networking.IsHost ) return;
		var text = "";
		foreach ( var resource in Holder.Stores.Keys )
			text += resource + "=" + ((int)MathF.Round( Holder.ShareOf( resource ) )).ToString() + ";";
		Global.SetSaveData( "spacebuild." + Id.ToString(), text );
	}

	void Global.ISaveEvents.AfterLoad( string filename )
	{
		if ( !Networking.IsHost ) return;
		Prepare();
		var text = Global.GetSaveData( "spacebuild." + Id.ToString(), "" );
		foreach ( var entry in text.Split( ';' ) )
		{
			var pair = entry.Split( '=' );
			int value;
			if ( pair.Length == 2 && int.TryParse( pair[1], out value ) ) Holder.Supply( pair[0], value );
		}
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost ) Holder.Unlink();
	}
}

/// <summary>
/// A seat on a resource network. Whoever sits in it breathes and stays warm from the network before using their suit.
/// The Lua version did this for every vehicle. Here the link tool adds it the first time you link a seat.
/// </summary>
[Title( "Life Support Seat" ), Category( "Spacebuild" ), Icon( "event_seat" )]
public sealed class SbSeat : SbPart
{
	public override string DisplayName => "Seat";

	protected override void Setup()
	{
		Holder.AddResource( SbRes.Energy, 0f );
		Holder.AddResource( SbRes.Oxygen, 0f );
		Holder.AddResource( SbRes.Water, 0f );
		Holder.AddResource( SbRes.Nitrogen, 0f );
	}
}

/// <summary>
/// Every sound Spacebuild uses. The loops, the leak and the pump beeps are the originals, the rest comes with s&box.
/// </summary>
public static class SbSounds
{
	public const string Machine = "spacebuild/sounds/machine.sound";
	public const string Overdrive = "spacebuild/sounds/machine_overdrive.sound";
	public const string Reactor = "spacebuild/sounds/reactor.sound";
	public const string Regulator = "spacebuild/sounds/regulator.sound";
	public const string Leak = "spacebuild/sounds/leak.sound";
	public const string Connect = "spacebuild/sounds/pump_connect.sound";
	public const string Disconnect = "spacebuild/sounds/pump_disconnect.sound";
	public const string Refuse = "spacebuild/sounds/pump_refuse.sound";
	public const string Warning = "spacebuild/sounds/warning.sound";
	public const string Click = "spacebuild/sounds/click.sound";
	/// <summary>
	/// Play a sound once. Sparks are a short burst of a buzz that would go on forever.
	/// </summary>
	public static void Play( string sound, Vector3 position )
	{
		var handle = Sound.Play( sound, position );
		if ( handle != null && sound == Spark ) handle.Stop( 0.4f );
	}

	public const string Snap = "spacebuild/sounds/snap.sound";
	public const string Spark = "spacebuild/sounds/spark.sound";
	public const string Fire = "spacebuild/sounds/fire.sound";
	public const string DoorMove = "spacebuild/sounds/door_move.sound";
	public const string DoorKnock = "spacebuild/sounds/door_knock.sound";
	public const string DoorEnd = "spacebuild/sounds/door_end.sound";
	public const string DoorField = "spacebuild/sounds/door_field.sound";
	public const string RiftCharge = "spacebuild/sounds/rift_charge.sound";
	public const string RiftOpen = "spacebuild/sounds/rift_open.sound";
	public const string RiftClose = "spacebuild/sounds/rift_close.sound";
	public const string RiftTravel = "spacebuild/sounds/rift_travel.sound";
	public const string Fold = "spacebuild/sounds/fold.sound";
	public const string ShieldUp = "spacebuild/sounds/shield_up.sound";
	public const string ShieldDown = "spacebuild/sounds/shield_down.sound";
	public const string ShieldHit = "spacebuild/sounds/shield_hit.sound";
}
