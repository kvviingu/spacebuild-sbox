/// <summary>
/// The atmosphere of a planet. Everything inside the radius gets its gravity, air and temperature.
/// Ported from base_sb_planet1, base_sb_planet2 and base_cube_environment.
/// </summary>
[Title( "Planet" ), Category( "Spacebuild" ), Icon( "public" )]
public sealed class SbPlanet : Component
{
	[Property] public string EnvironmentName { get; set; } = "Planet";
	[Property, Range( 0, 16384 )] public float Radius { get; set; } = 4096f;

	/// <summary>
	/// Multiplies normal gravity. 1 is like Earth.
	/// </summary>
	[Property, Range( 0, 5 )] public float Gravity { get; set; } = 1f;

	/// <summary>
	/// How thick the atmosphere is.
	/// </summary>
	[Property, Range( 0, 1 )] public float Atmosphere { get; set; } = 1f;

	/// <summary>
	/// Above 1.5 it crushes you. -1 works it out from gravity and atmosphere.
	/// </summary>
	[Property] public float Pressure { get; set; } = -1f;

	/// <summary>
	/// Kelvin. 283 to 308 is comfortable.
	/// </summary>
	[Property] public float ShadeTemperature { get; set; } = 288f;
	[Property] public float SunTemperature { get; set; } = 298f;

	[Property, Range( 0, 100 )] public float Oxygen { get; set; } = 21f;
	[Property, Range( 0, 100 )] public float CarbonDioxide { get; set; } = 0.45f;
	[Property, Range( 0, 100 )] public float Nitrogen { get; set; } = 78f;
	[Property, Range( 0, 100 )] public float Hydrogen { get; set; } = 0.55f;

	/// <summary>
	/// The flags value from the original map. Adding 2 makes direct sunlight burn.
	/// </summary>
	[Property] public int PlanetFlags { get; set; }

	/// <summary>
	/// A box instead of a sphere. The radius is half its width.
	/// </summary>
	[Property] public bool IsCube { get; set; }

	public bool Sunburn => (PlanetFlags & 2) != 0;

	SbField _field;

	public SbField Field
	{
		get
		{
			if ( _field == null )
			{
				_field = new SbField();
				_field.Kind = SbFieldKind.Planet;
				_field.Source = this;
				_field.Air = new SbAir();
				_field.Air.Create( Radius, Gravity, Atmosphere, Pressure, Oxygen, CarbonDioxide, Nitrogen, Hydrogen );
			}

			_field.Name = EnvironmentName;
			_field.Radius = Radius;
			_field.IsCube = IsCube;
			_field.Gravity = Gravity;
			_field.Temperature = ShadeTemperature;
			_field.Temperature2 = SunTemperature;
			return _field;
		}
	}

	protected override void OnStart() => SbWorld.For( Scene );
}

/// <summary>
/// A star. Hot enough inside to burn up anything that isn't a player.
/// Ported from base_sb_star1 and base_sb_star2.
/// </summary>
[Title( "Star" ), Category( "Spacebuild" ), Icon( "light_mode" )]
public sealed class SbStar : Component
{
	[Property] public string EnvironmentName { get; set; } = "Star";
	[Property, Range( 0, 16384 )] public float Radius { get; set; } = 4096f;
	[Property] public float CoreTemperature { get; set; } = 100000f;
	[Property] public float MidTemperature { get; set; } = 66000f;
	[Property] public float OuterTemperature { get; set; } = 33000f;

	SbField _field;

	public SbField Field
	{
		get
		{
			if ( _field == null )
			{
				_field = new SbField();
				_field.Kind = SbFieldKind.Star;
				_field.Source = this;
				_field.Air = new SbAir();
				_field.Air.Create( Radius, 0, 0, 0, 0, 0, 0, 0 );
			}

			_field.Name = EnvironmentName;
			_field.Radius = Radius;
			_field.Temperature = CoreTemperature;
			_field.Temperature2 = MidTemperature;
			_field.Temperature3 = OuterTemperature;
			return _field;
		}
	}

	protected override void OnStart() => SbWorld.For( Scene );
}

/// <summary>
/// Marks a prop as gravity plating: things above it fall towards it even in space.
/// </summary>
[Title( "Gravity Plating" ), Category( "Spacebuild" ), Icon( "download" )]
public sealed class SbGravPlate : Component
{
}
