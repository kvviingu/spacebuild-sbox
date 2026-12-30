//
// Machines that turn one resource into another. Numbers are from lua/entities/generator_*.
//

/// <summary>
/// Pulls one gas out of the air. Needs an atmosphere, and works at half speed inside a climate bubble.
/// </summary>
[Title( "Gas Compressor" ), Category( "Spacebuild" ), Icon( "air" ), Pip( PipCategory.Device )]
public sealed class SbGasCompressor : SbMachine
{
	[Property] public string Resource { get; set; } = SbRes.Oxygen;

	protected override float BaseVolume => 284267f;
	protected override float BaseMass => 200f;
	protected override float BaseHealth => 600f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, Resource };

	protected override void Run()
	{
		if ( WaterLevel > 1 )
		{
			// Compressors and lakes don't mix
			TurnOff();
			OnDestroyedByDamage();
			return;
		}

		var place = 1f;
		if ( Environment != null )
		{
			if ( Environment.IsSpace || Environment.IsStar ) place = 0f;
			else if ( !Environment.IsPlanet ) place = 0.5f;
		}

		var energy = Need( MathF.Ceiling( (10f + Extra * 10f) * Rate * Multiplier ) );
		if ( Amount( SbRes.Energy ) < energy )
		{
			TurnOff();
			return;
		}

		var gas = MathF.Ceiling( (80f + Extra * 80f) * place * Multiplier );
		if ( Overdriven ) gas *= 2f;
		Consume( SbRes.Energy, energy );
		Send( nameof( EnergyUsage ), EnergyUsage, energy );
		Wear();
		if ( !IsValid ) return;

		// The Lua version applies the size twice, so big compressors are much better than small ones
		gas = Yield( gas * Multiplier * Rate );
		if ( gas <= 0f )
		{
			Send( nameof( Production ), Production, 0f );
			return;
		}

		if ( Environment != null ) gas = Environment.Convert( SbAir.FromResource( Resource ), SbGas.Empty, gas );
		Send( nameof( Production ), Production, gas );
		SupplyOrVent( Resource, gas );
	}
}

/// <summary>
/// Splits water into oxygen and hydrogen.
/// </summary>
[Title( "Water Splitter" ), Category( "Spacebuild" ), Icon( "bubble_chart" ), Pip( PipCategory.Device )]
public sealed class SbWaterSplitter : SbMachine
{
	protected override float BaseVolume => 49738f;
	protected override float BaseMass => 120f;
	protected override float BaseHealth => 350f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Water, SbRes.Oxygen, SbRes.Hydrogen };

	protected override void Run()
	{
		var energy = Need( MathF.Round( (150f + Extra * 150f) * Multiplier ) * Rate );
		var water = MathF.Round( (500f + Extra * 500f) * Multiplier ) * Rate;
		if ( Amount( SbRes.Energy ) < energy || Amount( SbRes.Water ) < water )
		{
			TurnOff();
			return;
		}

		Wear();
		if ( !IsValid ) return;
		Consume( SbRes.Energy, energy );
		Consume( SbRes.Water, water );
		var oxygen = Yield( MathF.Round( water / 2f ) );
		SupplyOrVent( SbRes.Oxygen, oxygen );
		SupplyOrVent( SbRes.Hydrogen, Yield( water * 2f ) );
		Send( nameof( EnergyUsage ), EnergyUsage, energy );
		Send( nameof( Production ), Production, oxygen );
	}
}

/// <summary>
/// Burns hydrogen and oxygen into energy and water.
/// </summary>
[Title( "Hydrogen Fuel Cell" ), Category( "Spacebuild" ), Icon( "battery_charging_full" ), Pip( PipCategory.Device )]
public sealed class SbFuelCell : SbMachine
{
	protected override float BaseVolume => 4084f;
	protected override float BaseMass => 60f;
	protected override float BaseHealth => 200f;
	protected override List<string> ShownResources => new List<string> { SbRes.Hydrogen, SbRes.Oxygen, SbRes.Energy, SbRes.Water };

	protected override void Run()
	{
		var energy = Yield( MathF.Round( (125f + Extra * 125f) * Multiplier * Rate ) );
		var water = MathF.Round( (200f + Extra * 200f) * Multiplier ) * Rate;
		var hydrogen = water * 2f;
		var oxygen = MathF.Round( water / 2f );
		if ( Amount( SbRes.Hydrogen ) < hydrogen || Amount( SbRes.Oxygen ) < oxygen )
		{
			TurnOff();
			return;
		}

		Wear();
		if ( !IsValid ) return;
		Consume( SbRes.Hydrogen, hydrogen );
		Consume( SbRes.Oxygen, oxygen );
		Supply( SbRes.Energy, energy );
		Supply( SbRes.Water, Yield( water ) );
		Send( nameof( Production ), Production, energy );
	}
}

/// <summary>
/// Boils water into steam after warming up for a few seconds.
/// </summary>
[Title( "Water Heater" ), Category( "Spacebuild" ), Icon( "hot_tub" ), Pip( PipCategory.Device )]
public sealed class SbWaterHeater : SbMachine
{
	const float HeatUpTime = 5f;

	float _heat;

	protected override float BaseVolume => 57804f;
	protected override float BaseMass => 150f;
	protected override float BaseHealth => 300f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Water, SbRes.Steam };

	protected override void Run()
	{
		var energy = Need( MathF.Ceiling( (100f + Extra * 100f) * Multiplier ) * Rate );
		var water = MathF.Ceiling( (10f + Extra * 10f) * Multiplier ) * Rate;
		Wear();
		if ( !IsValid ) return;
		Send( nameof( EnergyUsage ), EnergyUsage, energy );

		if ( _heat <= HeatUpTime - Extra * 2f )
		{
			_heat += 1f;
			Consume( SbRes.Energy, energy );
			Consume( SbRes.Water, water );
			return;
		}

		if ( Amount( SbRes.Energy ) < energy || Amount( SbRes.Water ) < water )
		{
			TurnOff();
			return;
		}

		Consume( SbRes.Energy, energy );
		Consume( SbRes.Water, water );
		var steam = Yield( MathF.Ceiling( (10f + Extra * 10f) * Multiplier * Rate ) );
		SupplyOrVent( SbRes.Steam, steam );
		Send( nameof( Production ), Production, steam );
	}

	public override void TurnOff()
	{
		base.TurnOff();
		_heat = 0f;
	}
}

/// <summary>
/// Turns steam into energy and gets the water back.
/// </summary>
[Title( "Steam Turbine" ), Category( "Spacebuild" ), Icon( "mode_fan" ), Pip( PipCategory.Device )]
public sealed class SbSteamTurbine : SbMachine
{
	protected override float BaseVolume => 18619f;
	protected override float BaseMass => 150f;
	protected override float BaseHealth => 300f;
	protected override List<string> ShownResources => new List<string> { SbRes.Steam, SbRes.Energy, SbRes.Water };

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, MathF.Ceiling( Multiplier * 90f ) );
		Holder.AddResource( SbRes.Water, MathF.Ceiling( Multiplier * 10f ) );
	}

	protected override void Run()
	{
		var steam = MathF.Ceiling( (10f + Extra * 10f) * Rate * Multiplier );
		if ( Amount( SbRes.Steam ) < steam )
		{
			TurnOff();
			return;
		}

		var energy = Yield( MathF.Ceiling( (90f + Extra * 90f) * Rate * Multiplier ) );
		Consume( SbRes.Steam, steam );
		Supply( SbRes.Energy, energy );
		Supply( SbRes.Water, MathF.Ceiling( (10f + Extra * 10f) * Rate * Multiplier ) );
		Send( nameof( Production ), Production, energy );
	}
}

/// <summary>
/// Pumps water out of a lake. The deeper it sits the more it gets, and it can't pump lava.
/// </summary>
[Title( "Water Pump" ), Category( "Spacebuild" ), Icon( "water_drop" ), Pip( PipCategory.Device )]
public sealed class SbWaterPump : SbMachine
{
	protected override float BaseVolume => 18619f;
	protected override float BaseMass => 60f;
	protected override float BaseHealth => 200f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Water };

	protected override void Run()
	{
		var energy = Need( MathF.Ceiling( (10f + Extra * 30f) * Multiplier ) * Rate );
		var depth = WaterLevel;
		var temperature = Environment != null ? World.TemperatureAt( GameObject, Environment ) : 66f;
		if ( depth <= 0 || temperature >= 308f || Amount( SbRes.Energy ) < energy )
		{
			TurnOff();
			return;
		}

		var water = MathF.Ceiling( 80f * (depth / 3f) ) * Rate;
		if ( Overdriven ) water *= 3f;
		Wear();
		if ( !IsValid ) return;
		water = Yield( MathF.Ceiling( water * Multiplier ) );
		Consume( SbRes.Energy, energy );
		Supply( SbRes.Water, water );
		Send( nameof( EnergyUsage ), EnergyUsage, energy );
		Send( nameof( Production ), Production, water );
	}
}

/// <summary>
/// Makes heavy water, which keeps fusion reactors stable.
/// </summary>
[Title( "Heavy Water Electrolyzer" ), Category( "Spacebuild" ), Icon( "science" ), Pip( PipCategory.Device )]
public sealed class SbHeavyWaterElectrolyzer : SbMachine
{
	protected override float BaseVolume => 284267f;
	protected override float BaseMass => 500f;
	protected override float BaseHealth => 800f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Water, SbRes.HeavyWater };

	protected override void Run()
	{
		var energy = Need( MathF.Ceiling( (200f + Extra * 600f) * Multiplier ) * Rate );
		var water = MathF.Ceiling( (400f + Extra * 1200f) * Multiplier ) * Rate;
		if ( Amount( SbRes.Energy ) < energy || Amount( SbRes.Water ) < water )
		{
			TurnOff();
			return;
		}

		Wear();
		if ( !IsValid ) return;
		var heavy = Yield( MathF.Ceiling( 4f * Multiplier ) * Rate * (1f + Extra * 2f) );
		Consume( SbRes.Energy, energy );
		Consume( SbRes.Water, water );
		Supply( SbRes.HeavyWater, heavy );
		Send( nameof( EnergyUsage ), EnergyUsage, energy );
		Send( nameof( Production ), Production, heavy );
	}
}

/// <summary>
/// Cools nitrogen until it's liquid.
/// </summary>
[Title( "Nitrogen Liquifier" ), Category( "Spacebuild" ), Icon( "ac_unit" ), Pip( PipCategory.Device )]
public sealed class SbNitrogenLiquifier : SbMachine
{
	protected override float BaseVolume => 284267f;
	protected override float BaseMass => 300f;
	protected override float BaseHealth => 500f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Nitrogen, SbRes.LiquidNitrogen };

	protected override void Run()
	{
		var energy = Need( MathF.Ceiling( (450f + Extra * 450f) * Multiplier ) * Rate );
		var nitrogen = MathF.Ceiling( (60f + Extra * 60f) * Multiplier ) * Rate;
		if ( Amount( SbRes.Energy ) < energy || Amount( SbRes.Nitrogen ) < nitrogen )
		{
			TurnOff();
			return;
		}

		Wear();
		if ( !IsValid ) return;
		var liquid = Yield( MathF.Ceiling( (45f + Extra * 45f) * Multiplier ) * Rate );
		Consume( SbRes.Energy, energy );
		Consume( SbRes.Nitrogen, nitrogen );
		Supply( SbRes.LiquidNitrogen, liquid );
		Send( nameof( EnergyUsage ), EnergyUsage, energy );
		Send( nameof( Production ), Production, liquid );
	}
}

/// <summary>
/// Turns liquid nitrogen back into gas and a little water.
/// The Lua addon had the code for this but never put it in the tool menu.
/// </summary>
[Title( "Nitrogen Recycler" ), Category( "Spacebuild" ), Icon( "recycling" ), Pip( PipCategory.Device )]
public sealed class SbNitrogenRecycler : SbMachine
{
	protected override float BaseVolume => 284267f;
	protected override float BaseMass => 160f;
	protected override float BaseHealth => 400f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.LiquidNitrogen, SbRes.Nitrogen, SbRes.Water };

	protected override void Run()
	{
		var energy = Need( MathF.Ceiling( (100f + Extra * 100f) * Multiplier ) * Rate );
		var liquid = MathF.Ceiling( (80f + Extra * 80f) * Multiplier ) * Rate;
		if ( Amount( SbRes.Energy ) < energy || Amount( SbRes.LiquidNitrogen ) < liquid )
		{
			TurnOff();
			return;
		}

		Wear();
		if ( !IsValid ) return;
		var output = Yield( MathF.Ceiling( (35f + Extra * 35f) * Multiplier ) * Rate );
		Consume( SbRes.Energy, energy );
		Consume( SbRes.LiquidNitrogen, liquid );
		Supply( SbRes.Nitrogen, output );
		Supply( SbRes.Water, output );
		Send( nameof( EnergyUsage ), EnergyUsage, energy );
		Send( nameof( Production ), Production, output );
	}
}

/// <summary>
/// Cools hot liquid nitrogen for reuse. Nothing in Spacebuild 3 makes hot liquid nitrogen, so this is here for addons.
/// The Lua version checked water and nitrogen by mistake, which gave liquid nitrogen for free.
/// </summary>
[Title( "Liquid Nitrogen Recycler" ), Category( "Spacebuild" ), Icon( "recycling" ), Pip( PipCategory.Device )]
public sealed class SbLiquidNitrogenRecycler : SbMachine
{
	protected override float BaseVolume => 284267f;
	protected override float BaseMass => 300f;
	protected override float BaseHealth => 500f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.HotLiquidNitrogen, SbRes.LiquidNitrogen };

	protected override void Run()
	{
		var energy = Need( MathF.Ceiling( (100f + Extra * 100f) * Multiplier ) * Rate );
		var hot = MathF.Ceiling( (80f + Extra * 80f) * Multiplier ) * Rate;
		if ( Amount( SbRes.Energy ) < energy || Amount( SbRes.HotLiquidNitrogen ) < hot )
		{
			TurnOff();
			return;
		}

		Wear();
		if ( !IsValid ) return;
		Consume( SbRes.Energy, energy );
		Consume( SbRes.HotLiquidNitrogen, hot );
		Consume( SbRes.LiquidNitrogen, MathF.Ceiling( (10f + Extra * 10f) * Multiplier ) );
		var cooled = Yield( hot );
		Supply( SbRes.LiquidNitrogen, cooled );
		Send( nameof( EnergyUsage ), EnergyUsage, energy );
		Send( nameof( Production ), Production, cooled );
	}
}

/// <summary>
/// The planet terraformer. In Spacebuild 3 it could be switched on but never did anything, and that hasn't changed.
/// </summary>
[Title( "Terraformer" ), Category( "Spacebuild" ), Icon( "landscape" ), Pip( PipCategory.Device )]
public sealed class SbTerraformer : SbMachine
{
	protected override float BaseVolume => 284267f;
	protected override float BaseMass => 200f;
	protected override float BaseHealth => 600f;

	protected override void Run() { }
}
