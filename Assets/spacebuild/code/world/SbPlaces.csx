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

	/// <summary>
	/// Draw the air: haze in the colour of its gases, and clouds.
	/// </summary>
	[Property, Group( "Look" )] public bool ShowAir { get; set; }

	/// <summary>
	/// How much the sky hides other planets and the stars while you're on this one.
	/// </summary>
	[Property, Group( "Look" ), Range( 0, 1 )] public float SkyCover { get; set; } = 0.93f;

	/// <summary>
	/// How cloudy it is.
	/// </summary>
	[Property, Group( "Look" ), Range( 0, 1 )] public float Clouds { get; set; } = 0.5f;

	/// <summary>
	/// How high the ground is above the middle of the planet.
	/// </summary>
	[Property, Group( "Look" )] public float GroundHeight { get; set; }

	/// <summary>
	/// If it's a ball, how big. The air goes around it then, instead of lying on the ground. 0 if it isn't one.
	/// </summary>
	[Property, Group( "Look" )] public float GlobeRadius { get; set; }

	/// <summary>
	/// The ball is made of water.
	/// </summary>
	[Property, Group( "Look" )] public bool IsWaterGlobe { get; set; }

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

	/// <summary>
	/// Blue for nitrogen and oxygen, orange for carbon dioxide, violet for hydrogen.
	/// </summary>
	public Color AirColor
	{
		get
		{
			var total = MathF.Max( 1f, Oxygen + Nitrogen + CarbonDioxide + Hydrogen );
			var blue = (Oxygen + Nitrogen) / total;
			var orange = CarbonDioxide / total;
			var violet = Hydrogen / total;
			return new Color(
				0.17f * blue + 1f * orange + 0.6f * violet,
				0.42f * blue + 0.5f * orange + 0.4f * violet,
				1f * blue + 0.22f * orange + 1f * violet );
		}
	}

	/// <summary>
	/// White, or dusty where there's a lot of carbon dioxide.
	/// </summary>
	public Color CloudColor
	{
		get
		{
			var total = MathF.Max( 1f, Oxygen + Nitrogen + CarbonDioxide + Hydrogen );
			return Color.Lerp( Color.White, new Color( 1f, 0.72f, 0.45f ), CarbonDioxide / total );
		}
	}

	ModelRenderer _air;
	DirectionalLight _sun;

	protected override void OnStart() => SbWorld.For( Scene );

	protected override void OnUpdate()
	{
		var visible = ShowAir && Atmosphere > 0f && !IsCube;
		if ( !_air.IsValid() )
		{
			if ( !visible ) return;
			var go = new GameObject( GameObject, true, "air" );
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			_air = go.AddComponent<ModelRenderer>();
			_air.Model = Model.Load( "models/dev/sphere.vmdl" );
			_air.MaterialOverride = Material.Load( "spacebuild/materials/atmosphere.vmat" );
			_air.RenderType = ModelRenderer.ShadowRenderType.Off;
		}

		_air.Enabled = visible;
		if ( !visible ) return;

		// Around a ball that fills the planet, the air reaches past the planet's radius
		var radius = MathF.Max( Radius, GlobeRadius * 1.25f );

		// A bit bigger than the air, because the sphere isn't perfectly round
		_air.WorldPosition = WorldPosition;
		_air.WorldScale = new Vector3( 1f, 1f, 1f ) * (radius * 2.1f / _air.Model.Bounds.Size.x);
		_air.Attributes.Set( "PlanetCenter", WorldPosition );
		_air.Attributes.Set( "PlanetRadius", radius );
		_air.Attributes.Set( "GlobeSurface", GlobeRadius / radius );
		_air.Attributes.Set( "GlobeWater", IsWaterGlobe ? 1f : 0f );
		_air.Attributes.Set( "CloudColor", new Vector3( CloudColor.r, CloudColor.g, CloudColor.b ) );
		_air.Attributes.Set( "GroundHeight", GroundHeight );
		_air.Attributes.Set( "HazeColor", new Vector3( AirColor.r, AirColor.g, AirColor.b ) );
		_air.Attributes.Set( "HazeDensity", Atmosphere );
		_air.Attributes.Set( "CloudAmount", Clouds );
		_air.Attributes.Set( "SkyCover", SkyCover );

		if ( !_sun.IsValid() ) _sun = Scene.GetAllComponents<DirectionalLight>().FirstOrDefault();
		if ( !_sun.IsValid() ) return;
		var light = _sun.LightColor;
		_air.Attributes.Set( "ToSun", -_sun.WorldRotation.Forward );
		_air.Attributes.Set( "SunColor", new Vector3( light.r, light.g, light.b ) );
	}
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
