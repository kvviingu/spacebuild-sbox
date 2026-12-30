//
// Resource Distribution. Ported from lua/caf/addons/server/resourcedistribution.lua.
// No engine types in here, so it can be tested on its own.
//

/// <summary>
/// Names of every resource Spacebuild moves around.
/// </summary>
public static class SbRes
{
	public const string Energy = "energy";
	public const string Oxygen = "oxygen";
	public const string CarbonDioxide = "carbon dioxide";
	public const string Nitrogen = "nitrogen";
	public const string Hydrogen = "hydrogen";
	public const string Water = "water";
	public const string HeavyWater = "heavy water";
	public const string Steam = "steam";
	public const string LiquidNitrogen = "liquid nitrogen";
	public const string HotLiquidNitrogen = "hot liquid nitrogen";
	public const string RepairParts = "repair parts";

	/// <summary>
	/// The name to show players.
	/// </summary>
	public static string Title( string resource )
	{
		if ( string.IsNullOrEmpty( resource ) ) return "";
		var words = resource.Split( ' ' );
		var title = "";
		foreach ( var word in words )
		{
			if ( word.Length == 0 ) continue;
			if ( title.Length > 0 ) title += " ";
			title += word.Substring( 0, 1 ).ToUpperInvariant() + word.Substring( 1 );
		}
		return title;
	}
}

/// <summary>
/// How much of one resource something holds, and how much it can hold.
/// </summary>
public sealed class SbStore
{
	public float Max;
	public float Value;
}

/// <summary>
/// The resources of one device. While it's linked to a node they're pooled in the node's network.
/// </summary>
public sealed class SbHolder
{
	public Dictionary<string, SbStore> Stores = new Dictionary<string, SbStore>();
	public SbNet Net;

	/// <summary>
	/// Declare a resource this device can store. A capacity of zero just makes it known.
	/// </summary>
	public void AddResource( string resource, float max, float value = 0f )
	{
		if ( value > max ) value = max;

		SbStore store;
		if ( !Stores.TryGetValue( resource, out store ) )
		{
			store = new SbStore();
			Stores[resource] = store;
		}

		if ( Net != null )
		{
			var pooled = Net.GetOrAdd( resource );
			pooled.Max += max - store.Max;
			pooled.Value = Math.Min( pooled.Value + value, pooled.Max );
		}

		store.Max = max;
		store.Value = value;
	}

	/// <summary>
	/// Change how much of a resource this device can store. What no longer fits is lost.
	/// </summary>
	public void SetCapacity( string resource, float max )
	{
		SbStore store;
		if ( !Stores.TryGetValue( resource, out store ) || store.Max == max ) return;
		if ( Net != null )
		{
			var pooled = Net.GetOrAdd( resource );
			pooled.Max = Math.Max( 0f, pooled.Max + max - store.Max );
			pooled.Value = Math.Min( pooled.Value, pooled.Max );
		}
		store.Max = max;
		store.Value = Math.Min( store.Value, max );
	}

	/// <summary>
	/// How much this device can reach, in its own store or in the network it's linked to.
	/// </summary>
	public float Amount( string resource )
	{
		if ( Net != null ) return Net.Amount( resource );
		SbStore store;
		return Stores.TryGetValue( resource, out store ) ? store.Value : 0f;
	}

	/// <summary>
	/// The capacity this device can reach.
	/// </summary>
	public float Capacity( string resource )
	{
		if ( Net != null ) return Net.Capacity( resource );
		SbStore store;
		return Stores.TryGetValue( resource, out store ) ? store.Max : 0f;
	}

	/// <summary>
	/// Take a resource. Returns how much was actually taken.
	/// </summary>
	public float Consume( string resource, float amount )
	{
		if ( amount <= 0f ) return 0f;
		if ( Net != null ) return Net.Consume( resource, amount );

		SbStore store;
		if ( !Stores.TryGetValue( resource, out store ) ) return 0f;
		var taken = Math.Min( store.Value, amount );
		store.Value -= taken;
		return taken;
	}

	/// <summary>
	/// Store a resource. Returns how much did not fit.
	/// </summary>
	public float Supply( string resource, float amount )
	{
		if ( amount <= 0f ) return 0f;
		if ( Net != null ) return Net.Supply( resource, amount );

		SbStore store;
		if ( !Stores.TryGetValue( resource, out store ) ) return amount;
		var stored = Math.Min( store.Max - store.Value, amount );
		store.Value += stored;
		return amount - stored;
	}

	/// <summary>
	/// Pool this device's resources with a network.
	/// </summary>
	public void Link( SbNet net )
	{
		Unlink();
		if ( net == null ) return;

		foreach ( var pair in Stores )
		{
			var pooled = net.GetOrAdd( pair.Key );
			pooled.Max += pair.Value.Max;
			pooled.Value += pair.Value.Value;
		}

		net.Holders.Add( this );
		Net = net;
	}

	/// <summary>
	/// Leave the network, taking a fair share of what it holds.
	/// </summary>
	public void Unlink()
	{
		if ( Net == null ) return;

		foreach ( var pair in Stores )
		{
			if ( pair.Value.Max <= 0f ) continue;
			var pooled = Net.GetOrAdd( pair.Key );
			var share = pooled.Max > 0f ? pooled.Value / pooled.Max : 0f;
			pair.Value.Value = pair.Value.Max * share;
			pooled.Max = Math.Max( 0f, pooled.Max - pair.Value.Max );
			pooled.Value = Math.Max( 0f, pooled.Value - pair.Value.Value );
		}

		Net.Holders.Remove( this );
		Net = null;
	}

	/// <summary>
	/// This device's part of what's stored, for saving.
	/// </summary>
	public float ShareOf( string resource )
	{
		SbStore store;
		if ( !Stores.TryGetValue( resource, out store ) || store.Max <= 0f ) return 0f;
		if ( Net == null ) return store.Value;
		var pooled = Net.GetOrAdd( resource );
		return pooled.Max > 0f ? store.Max * (pooled.Value / pooled.Max) : 0f;
	}
}

/// <summary>
/// The network of one resource node. Networks can be joined to each other.
/// </summary>
public sealed class SbNet
{
	public Dictionary<string, SbStore> Stores = new Dictionary<string, SbStore>();
	public List<SbHolder> Holders = new List<SbHolder>();

	/// <summary>
	/// Networks this one can use. A one-way valve only adds one direction.
	/// </summary>
	public List<SbNet> Links = new List<SbNet>();

	public SbStore GetOrAdd( string resource )
	{
		SbStore store;
		if ( !Stores.TryGetValue( resource, out store ) )
		{
			store = new SbStore();
			Stores[resource] = store;
		}
		return store;
	}

	/// <summary>
	/// This network first, then everything reachable from it, nearest first.
	/// </summary>
	public List<SbNet> Reachable()
	{
		var found = new List<SbNet>();
		found.Add( this );
		for ( int i = 0; i < found.Count; i++ )
		{
			foreach ( var other in found[i].Links )
			{
				if ( !found.Contains( other ) ) found.Add( other );
			}
		}
		return found;
	}

	public float Amount( string resource )
	{
		var total = 0f;
		foreach ( var net in Reachable() )
		{
			SbStore store;
			if ( net.Stores.TryGetValue( resource, out store ) ) total += store.Value;
		}
		return total;
	}

	public float Capacity( string resource )
	{
		var total = 0f;
		foreach ( var net in Reachable() )
		{
			SbStore store;
			if ( net.Stores.TryGetValue( resource, out store ) ) total += store.Max;
		}
		return total;
	}

	public float Consume( string resource, float amount )
	{
		var left = amount;
		foreach ( var net in Reachable() )
		{
			if ( left <= 0f ) break;
			SbStore store;
			if ( !net.Stores.TryGetValue( resource, out store ) ) continue;
			var taken = Math.Min( store.Value, left );
			store.Value -= taken;
			left -= taken;
		}
		return amount - left;
	}

	public float Supply( string resource, float amount )
	{
		var left = amount;
		foreach ( var net in Reachable() )
		{
			if ( left <= 0f ) break;
			SbStore store;
			if ( !net.Stores.TryGetValue( resource, out store ) ) continue;
			var stored = Math.Min( store.Max - store.Value, left );
			if ( stored <= 0f ) continue;
			store.Value += stored;
			left -= stored;
		}
		return left;
	}

	/// <summary>
	/// Let this network use another. Both ways unless it's one-way.
	/// </summary>
	public void Join( SbNet other, bool oneWay = false )
	{
		if ( other == null || other == this ) return;
		Links.Add( other );
		if ( !oneWay ) other.Links.Add( this );
	}

	/// <summary>
	/// Undo one <see cref="Join"/>. Two nodes can be joined twice, once by a cable and once by a valve.
	/// </summary>
	public void Part( SbNet other, bool oneWay = false )
	{
		if ( other == null ) return;
		Links.Remove( other );
		if ( !oneWay ) other.Links.Remove( this );
	}

	/// <summary>
	/// Drop everything, when the node is removed.
	/// </summary>
	public void Clear()
	{
		foreach ( var holder in Holders.ToList() ) holder.Unlink();
		Links.Clear();
	}
}
