//
// The air inside an environment. Ported from lua/entities/base_sb_environment/init.lua.
// No engine types in here, so it can be tested on its own.
//

/// <summary>
/// What a bit of air is made of. The numbers match the Lua version.
/// </summary>
public enum SbGas
{
	Empty = -1,
	Oxygen = 0,
	CarbonDioxide = 1,
	Nitrogen = 2,
	Hydrogen = 3
}

/// <summary>
/// Rules that apply to all air. Scripts can't have static fields that change, so they live in an object.
/// </summary>
public sealed class SbAirSettings
{
	public bool Infinite;
}

/// <summary>
/// A volume of mixed gases with a pressure.
/// </summary>
public sealed class SbAir
{
	/// <summary>
	/// Planets hold 500 units per volume, climate regulators only 25.
	/// </summary>
	public const double PlanetDensity = 500.0;
	public const double RegulatorDensity = 25.0;

	/// <summary>
	/// <see cref="SbAirSettings.Infinite"/> is true when breathing and compressors never use up a planet's air.
	/// </summary>
	public static readonly SbAirSettings Settings = new SbAirSettings();

	public double Density = PlanetDensity;
	public double Radius;
	public double Atmosphere;
	public double Pressure;
	public double Max;
	public double Empty;
	public double Oxygen;
	public double CarbonDioxide;
	public double Nitrogen;
	public double Hydrogen;

	/// <summary>
	/// Carbon dioxide the planet started with, in percent. More than this warms the planet up.
	/// </summary>
	public double StartingCarbonDioxide;

	/// <summary>
	/// The Lua version squares the radius rather than cubing it. Every balance number relies on that.
	/// </summary>
	double Volume => 4.0 / 3.0 * Math.PI * Radius * Radius;

	double Capacity => Math.Round( Density * (Volume / 1000.0) * Atmosphere );

	/// <summary>
	/// Fill it from percentages. A negative pressure works it out from atmosphere and gravity.
	/// </summary>
	public void Create( double radius, double gravity, double atmosphere, double pressure, double oxygen, double carbonDioxide, double nitrogen, double hydrogen )
	{
		Radius = Math.Max( 0.0, radius );
		Atmosphere = Math.Clamp( atmosphere, 0.0, 1.0 );
		Pressure = pressure >= 0.0 ? pressure : Math.Round( Atmosphere * Math.Max( 0.0, gravity ) );

		oxygen = Math.Clamp( oxygen, 0.0, 100.0 );
		carbonDioxide = Math.Clamp( carbonDioxide, 0.0, 100.0 - oxygen );
		nitrogen = Math.Clamp( nitrogen, 0.0, 100.0 - oxygen - carbonDioxide );
		hydrogen = Math.Clamp( hydrogen, 0.0, 100.0 - oxygen - carbonDioxide - nitrogen );

		Max = Capacity;
		Oxygen = Math.Round( Max * oxygen / 100.0 );
		CarbonDioxide = Math.Round( Max * carbonDioxide / 100.0 );
		Nitrogen = Math.Round( Max * nitrogen / 100.0 );
		Hydrogen = Math.Round( Max * hydrogen / 100.0 );
		Empty = Math.Max( 0.0, Max - Oxygen - CarbonDioxide - Nitrogen - Hydrogen );
		StartingCarbonDioxide = carbonDioxide;
	}

	public double Get( SbGas gas )
	{
		if ( gas == SbGas.Oxygen ) return Oxygen;
		if ( gas == SbGas.CarbonDioxide ) return CarbonDioxide;
		if ( gas == SbGas.Nitrogen ) return Nitrogen;
		if ( gas == SbGas.Hydrogen ) return Hydrogen;
		return Empty;
	}

	public void Set( SbGas gas, double value )
	{
		if ( gas == SbGas.Oxygen ) Oxygen = value;
		else if ( gas == SbGas.CarbonDioxide ) CarbonDioxide = value;
		else if ( gas == SbGas.Nitrogen ) Nitrogen = value;
		else if ( gas == SbGas.Hydrogen ) Hydrogen = value;
		else Empty = value;
	}

	/// <summary>
	/// How much of the air is this gas, 0 to 100. A bubble that shrank can hold more than fits.
	/// </summary>
	public double Percent( SbGas gas ) => Max <= 0.0 ? 0.0 : Math.Min( 100.0, Get( gas ) / Max * 100.0 );

	/// <summary>
	/// Pressure drops as the air empties.
	/// </summary>
	public double CurrentPressure => Pressure - Percent( SbGas.Empty ) / 100.0 * Pressure * 0.75;

	/// <summary>
	/// Turn one gas into another, or into nothing. Returns how much was turned.
	/// </summary>
	public float Convert( SbGas from, SbGas to, float amount )
	{
		var value = Math.Round( (double)amount );
		if ( from == to || value < 1.0 ) return 0f;
		if ( Settings.Infinite ) return (float)value;

		value = Math.Min( value, Get( from ) );
		if ( value <= 0.0 ) return 0f;

		Set( from, Get( from ) - value );
		Set( to, Get( to ) + value );
		return (float)value;
	}

	/// <summary>
	/// Grow or shrink the bubble. Gas that no longer fits is left in the excess values by the caller.
	/// </summary>
	public void Resize( double radius )
	{
		if ( radius < 0.0 ) radius = 0.0;
		if ( radius == Radius ) return;

		var scale = Radius > 0.0 ? radius / Radius : 0.0;
		Radius = radius;
		Oxygen *= scale;
		CarbonDioxide *= scale;
		Nitrogen *= scale;
		Hydrogen *= scale;
		Max = Capacity;
		Empty = Math.Max( 0.0, Max - Oxygen - CarbonDioxide - Nitrogen - Hydrogen );
	}

	/// <summary>
	/// The gas a resource becomes when it's let out, or Empty when it isn't an air gas.
	/// </summary>
	public static SbGas FromResource( string resource )
	{
		if ( resource == SbRes.Oxygen ) return SbGas.Oxygen;
		if ( resource == SbRes.CarbonDioxide ) return SbGas.CarbonDioxide;
		if ( resource == SbRes.Nitrogen ) return SbGas.Nitrogen;
		if ( resource == SbRes.Hydrogen ) return SbGas.Hydrogen;
		return SbGas.Empty;
	}
}
