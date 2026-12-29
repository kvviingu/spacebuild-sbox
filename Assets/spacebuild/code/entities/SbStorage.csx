//
// Tanks and batteries. Numbers are from lua/entities/storage_* and lua/caf/stools/ls3_receptacles.lua.
//

/// <summary>
/// Anything that mostly just holds something.
/// </summary>
[Hide]
public class SbTank : SbDevice
{
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Stored" )]
	public SignalOutput StoredOutput { get; set; } = new SignalOutput();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Capacity" )]
	public SignalOutput CapacityOutput { get; set; } = new SignalOutput();

	/// <summary>
	/// Open the valve and let it all out.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Tank" )] public bool Vent { get; set; }

	protected override bool IsUsable => false;

	/// <summary>
	/// What it holds.
	/// </summary>
	protected virtual string Stores => "";

	protected bool IsLeaking => (Damaged || Vent) && Holder.Amount( Stores ) > 0f;

	protected override string LoopSound => (Damaged || Vent) && Readout.Length > 0 && !Readout.Contains( ": 0 /" ) ? SbSounds.Leak : null;

	[SignalInput.Bool( Default = true, Id = "Vent" ), Title( "Vent" )]
	public void VentSignal( bool value ) => Vent = value;

	/// <summary>
	/// Lose a second's worth through the hole.
	/// </summary>
	protected virtual void Leak() { }

	public override void Think()
	{
		if ( IsLeaking ) Leak();
		StoredOutput.Emit( this, Holder.Amount( Stores ) );
		CapacityOutput.Emit( this, Holder.Capacity( Stores ) );
	}
}

/// <summary>
/// A battery. When damaged it discharges in sparks, and in water it electrocutes everyone swimming nearby.
/// </summary>
[Title( "Energy Cell" ), Category( "Spacebuild" ), Icon( "battery_full" ), Pip( PipCategory.Device )]
public sealed class SbEnergyCell : SbTank
{
	protected override string Stores => SbRes.Energy;
	protected override float BaseVolume => 6021f;
	protected override float BaseMass => 5f;
	protected override float BaseHealth => 200f;
	protected override string LoopSound => null;

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, MathF.Round( 3600f * Multiplier ) );
	}

	protected override void Leak()
	{
		var energy = Amount( SbRes.Energy );
		if ( WaterLevel > 0 )
		{
			foreach ( var player in Scene.GetAllComponents<Player>().ToList() )
			{
				if ( (player.WorldPosition - WorldPosition).Length > 600f ) continue;
				if ( World.WaterLevel( player.WorldPosition, 72f ) <= 0 ) continue;
				var shock = new DamageInfo( energy / 100f, GameObject, null );
				shock.Tags.Add( DamageTags.Shock );
				player.OnDamage( shock );
			}
			Consume( SbRes.Energy, energy );
			PlaySound( SbSounds.Snap );
		}
		else if ( Roll( 1, 10 ) < 2 )
		{
			Consume( SbRes.Energy, Roll( 200, 2000 ) );
			PlaySound( SbSounds.Snap );
		}
	}
}

/// <summary>
/// A tank for one gas. Leaks go back into the air around it.
/// </summary>
[Title( "Gas Tank" ), Category( "Spacebuild" ), Icon( "propane_tank" ), Pip( PipCategory.Device )]
public sealed class SbGasTank : SbTank
{
	[Property] public string Resource { get; set; } = SbRes.Oxygen;

	protected override string Stores => Resource;
	protected override float BaseMass => 10f;
	protected override float BaseHealth => 100f;

	float OwnCapacity => MathF.Round( 4600f * Multiplier );

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( Resource, OwnCapacity );
	}

	protected override void Leak()
	{
		var stored = Amount( Resource );
		var leaked = MathF.Max( 1f, MathF.Round( stored / MathF.Max( 1f, OwnCapacity ) * 1000f ) );
		leaked = Consume( Resource, leaked );
		if ( Environment != null ) Environment.Vent( Resource, leaked );
	}

	public override void Think()
	{
		base.Think();
		WeighContents( Resource, 0.02f );
	}

	protected override void OnDestroy()
	{
		// Whatever was left inside escapes
		if ( Networking.IsHost && Environment != null ) Environment.Vent( Resource, Holder.ShareOf( Resource ) );
		base.OnDestroy();
	}
}

/// <summary>
/// Holds steam, which condenses back into water when it's cold outside.
/// </summary>
[Title( "Steam Tank" ), Category( "Spacebuild" ), Icon( "propane_tank" ), Pip( PipCategory.Device )]
public sealed class SbSteamTank : SbTank
{
	protected override string Stores => SbRes.Steam;
	protected override float BaseMass => 10f;
	protected override float BaseHealth => 100f;

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Steam, MathF.Round( 4600f * Multiplier ) );
	}

	protected override void Leak()
	{
		var leaked = Consume( SbRes.Steam, 100f );
		if ( Environment != null ) Environment.Vent( SbRes.Steam, leaked );
	}

	public override void Think()
	{
		base.Think();

		var cold = 0.5f;
		if ( Environment != null )
		{
			cold = 0f;
			var planet = Environment.Planet;
			if ( planet != null )
			{
				var temperature = World.TemperatureAt( GameObject, planet );
				if ( temperature < 350f ) cold = MathF.Floor( (350f - temperature) / 30f );
			}
		}

		if ( cold > 0f )
		{
			var condensed = MathF.Ceiling( MathF.Ceiling( 0.1f * MathF.Ceiling( Holder.ShareOf( SbRes.Steam ) ) ) * cold );
			Supply( SbRes.Water, Consume( SbRes.Steam, condensed ) );
		}

		WeighContents( SbRes.Steam, 0.02f );
	}
}

/// <summary>
/// A tank for water, heavy water or liquid nitrogen. Full ones are heavy.
/// </summary>
[Title( "Liquid Tank" ), Category( "Spacebuild" ), Icon( "water" ), Pip( PipCategory.Device )]
public sealed class SbLiquidTank : SbTank
{
	[Property] public string Resource { get; set; } = SbRes.Water;

	protected override string Stores => Resource;
	protected override float BaseMass => Resource == SbRes.HeavyWater ? 25f : 20f;
	protected override float BaseHealth => Resource == SbRes.Water ? 150f : Resource == SbRes.HeavyWater ? 180f : 200f;

	float CapacityPerUnit => Resource == SbRes.LiquidNitrogen ? 3000f : Resource == SbRes.HotLiquidNitrogen ? 2500f : 3600f;

	float MassPerUnit
	{
		get
		{
			if ( Resource == SbRes.HeavyWater ) return 0.15f;
			if ( Resource == SbRes.LiquidNitrogen ) return 0.03f;
			if ( Resource == SbRes.HotLiquidNitrogen ) return 0.12f;
			return 0.3f;
		}
	}

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( Resource, MathF.Round( CapacityPerUnit * Multiplier ) );
	}

	protected override void Leak() => Consume( Resource, 100f );

	public override void Think()
	{
		base.Think();
		WeighContents( Resource, MassPerUnit );
	}
}

/// <summary>
/// Holds a bit of everything.
/// </summary>
[Title( "Resource Cache" ), Category( "Spacebuild" ), Icon( "inventory_2" ), Pip( PipCategory.Device )]
public sealed class SbResourceCache : SbDevice
{
	/// <summary>
	/// How much of each resource to let out every second.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Venting" ), Range( 1, 10000 )] public float VentAmount { get; set; } = 1000f;
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentEnergy { get; set; }
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentOxygen { get; set; }
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentCarbonDioxide { get; set; }
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentHydrogen { get; set; }
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentNitrogen { get; set; }
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentWater { get; set; }
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentHeavyWater { get; set; }
	[Property, Sync, ClientEditable, Group( "Venting" )] public bool VentLiquidNitrogen { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Energy" )]
	public SignalOutput EnergyOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Oxygen" )]
	public SignalOutput OxygenOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Water" )]
	public SignalOutput WaterOutput { get; set; } = new SignalOutput();

	protected override bool IsUsable => false;
	protected override float BaseMass => 50f;
	protected override float BaseHealth => 250f;

	[SignalInput.Bool( Id = "VentAll" ), Title( "Vent Everything" )]
	public void VentAllSignal( bool value )
	{
		VentEnergy = value;
		VentOxygen = value;
		VentCarbonDioxide = value;
		VentHydrogen = value;
		VentNitrogen = value;
		VentWater = value;
		VentHeavyWater = value;
		VentLiquidNitrogen = value;
	}

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, MathF.Round( 5500f * Multiplier ) );
		Holder.AddResource( SbRes.Oxygen, MathF.Round( 6000f * Multiplier ) );
		Holder.AddResource( SbRes.Hydrogen, MathF.Round( 3000f * Multiplier ) );
		Holder.AddResource( SbRes.CarbonDioxide, MathF.Round( 5000f * Multiplier ) );
		Holder.AddResource( SbRes.Nitrogen, MathF.Round( 7000f * Multiplier ) );
		Holder.AddResource( SbRes.LiquidNitrogen, MathF.Round( 7000f * Multiplier ) );
		Holder.AddResource( SbRes.Water, MathF.Round( 4000f * Multiplier ) );
		Holder.AddResource( SbRes.HeavyWater, MathF.Round( 360f * Multiplier ) );
	}

	void Release( string resource, bool open )
	{
		if ( !open && !Damaged ) return;
		var released = Consume( resource, MathF.Max( 1f, VentAmount ) );
		if ( Environment != null ) Environment.Vent( resource, released );
	}

	public override void Think()
	{
		Release( SbRes.Energy, VentEnergy );
		Release( SbRes.Oxygen, VentOxygen );
		Release( SbRes.CarbonDioxide, VentCarbonDioxide );
		Release( SbRes.Hydrogen, VentHydrogen );
		Release( SbRes.Nitrogen, VentNitrogen );
		Release( SbRes.Water, VentWater );
		Release( SbRes.HeavyWater, VentHeavyWater );
		Release( SbRes.LiquidNitrogen, VentLiquidNitrogen );

		var mass = EmptyMass;
		mass += (Holder.ShareOf( SbRes.Oxygen ) + Holder.ShareOf( SbRes.CarbonDioxide ) + Holder.ShareOf( SbRes.Nitrogen ) + Holder.ShareOf( SbRes.Hydrogen )) * 0.02f;
		mass += Holder.ShareOf( SbRes.Water ) * 0.3f + Holder.ShareOf( SbRes.HeavyWater ) * 0.15f + Holder.ShareOf( SbRes.LiquidNitrogen ) * 0.03f;
		CurrentMass = mass;

		EnergyOutput.Emit( this, Amount( SbRes.Energy ) );
		OxygenOutput.Emit( this, Amount( SbRes.Oxygen ) );
		WaterOutput.Emit( this, Amount( SbRes.Water ) );
	}
}
