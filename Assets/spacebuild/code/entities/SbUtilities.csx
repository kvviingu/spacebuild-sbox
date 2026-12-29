//
// Everything else with a plug. Ported from lua/entities/other_* and nature_*.
//

/// <summary>
/// Fills up your suit from the network. Each unit fills one and a half in the suit.
/// </summary>
[Title( "Suit Dispenser" ), Category( "Spacebuild" ), Icon( "checkroom" ), Pip( PipCategory.Device )]
public sealed class SbSuitDispenser : SbDevice
{
	const float Yield = 1.5f;

	protected override string UseIcon => "checkroom";
	protected override string StateText => "Use to refill your suit";

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Oxygen, 0f );
		Holder.AddResource( SbRes.Energy, 0f );
		Holder.AddResource( SbRes.Water, 0f );
		Holder.AddResource( SbRes.Nitrogen, 0f );
	}

	float Fill( float current, string resource, float yield )
	{
		var needed = MathF.Ceiling( MathF.Max( 0f, SbSuit.MaxSupply - current ) / yield );
		var used = Consume( resource, needed );
		return MathF.Min( SbSuit.MaxSupply, current + MathF.Floor( used * yield ) );
	}

	protected override void OnUsed( Player player )
	{
		var suit = Scene.GetAllComponents<SbSuit>().FirstOrDefault( x => x.Wearer == player );
		if ( !suit.IsValid() ) return;

		suit.Air = Fill( suit.Air, SbRes.Oxygen, Yield );
		suit.Energy = Fill( suit.Energy, SbRes.Energy, Yield );
		suit.Coolant = Fill( suit.Coolant, SbRes.Nitrogen, Yield * 2f );
		suit.Coolant = Fill( suit.Coolant, SbRes.Water, Yield );
		PlaySound( SbSounds.Leak );
	}
}

/// <summary>
/// A lamp or a spotlight that runs on network energy.
/// </summary>
[Title( "Life Support Lamp" ), Category( "Spacebuild" ), Icon( "lightbulb" ), Pip( PipCategory.Device )]
public sealed class SbLamp : SbDevice
{
	/// <summary>
	/// Width of the beam in degrees: 50 for lamps, 100 for spotlights.
	/// </summary>
	[Property, Range( 5, 160 )] public float Beam { get; set; } = 50f;

	/// <summary>
	/// Which way it shines, relative to the model.
	/// </summary>
	[Property] public Angles BeamAngles { get; set; }

	[Property, Sync, ClientEditable, Group( "Lamp" )] public Color LightColor { get; set; } = Color.White;

	SpotLight _light;

	protected override float BaseVolume => 11829f;
	protected override float BaseMass => 5f;
	protected override float BaseHealth => 10f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy };

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	public override void TurnOn()
	{
		base.TurnOn();
		PlaySound( SbSounds.Click );
	}

	public override void TurnOff()
	{
		base.TurnOff();
		PlaySound( SbSounds.Click );
	}

	public override void Think()
	{
		if ( !Active ) return;
		if ( Consume( SbRes.Energy, 4f ) >= 4f ) return;
		Active = false;
		PlaySound( SbSounds.Warning );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( !_light.IsValid() )
		{
			if ( !Active ) return;
			var go = new GameObject( GameObject, true, "lamp light" );
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			go.LocalRotation = BeamAngles.ToRotation();
			_light = go.AddComponent<SpotLight>();
			_light.Radius = 2048f;
			_light.ConeOuter = Beam * 0.5f;
			_light.ConeInner = Beam * 0.3f;
		}

		_light.Enabled = Active;
		_light.LightColor = LightColor;
	}
}

/// <summary>
/// Measures the environment it's in.
/// </summary>
[Title( "Atmospheric Probe" ), Category( "Spacebuild" ), Icon( "sensors" ), Pip( PipCategory.Device )]
public sealed class SbProbe : SbDevice
{
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Oxygen" )]
	public SignalOutput OxygenOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Carbon Dioxide" )]
	public SignalOutput CarbonDioxideOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Nitrogen" )]
	public SignalOutput NitrogenOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Hydrogen" )]
	public SignalOutput HydrogenOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Vacuum" )]
	public SignalOutput EmptyOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Pressure" )]
	public SignalOutput PressureOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Temperature" )]
	public SignalOutput TemperatureOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Gravity" )]
	public SignalOutput GravityOutput { get; set; } = new SignalOutput();

	string _reading = "";

	protected override float BaseMass => 20f;
	protected override float BaseHealth => 1000f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy };

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	public override void Think()
	{
		if ( Active && Consume( SbRes.Energy, 4f ) <= 0f )
		{
			Active = false;
			PlaySound( SbSounds.Warning );
		}

		var field = Active ? Environment : null;
		var temperature = field != null ? World.TemperatureAt( GameObject, field ) : 0f;
		OxygenOutput.Emit( this, field != null ? field.Percent( SbGas.Oxygen ) : 0f );
		CarbonDioxideOutput.Emit( this, field != null ? field.Percent( SbGas.CarbonDioxide ) : 0f );
		NitrogenOutput.Emit( this, field != null ? field.Percent( SbGas.Nitrogen ) : 0f );
		HydrogenOutput.Emit( this, field != null ? field.Percent( SbGas.Hydrogen ) : 0f );
		EmptyOutput.Emit( this, field != null ? field.Percent( SbGas.Empty ) : 0f );
		PressureOutput.Emit( this, field != null ? field.Pressure : 0f );
		TemperatureOutput.Emit( this, temperature );
		GravityOutput.Emit( this, field != null ? field.Gravity : 0f );

		_reading = "";
		if ( field == null ) return;
		_reading = field.Name
			+ "\nOxygen " + field.Percent( SbGas.Oxygen ).ToString( "0.#" ) + "%   CO2 " + field.Percent( SbGas.CarbonDioxide ).ToString( "0.#" ) + "%"
			+ "\nNitrogen " + field.Percent( SbGas.Nitrogen ).ToString( "0.#" ) + "%   Hydrogen " + field.Percent( SbGas.Hydrogen ).ToString( "0.#" ) + "%"
			+ "\nPressure " + field.Pressure.ToString( "0.##" ) + " atm   Gravity " + field.Gravity.ToString( "0.##" ) + " g"
			+ "\nTemperature " + MathF.Round( temperature ).ToString() + " K";
	}

	public override void UpdateReadout()
	{
		if ( _reading.Length == 0 )
		{
			base.UpdateReadout();
			return;
		}
		if ( Readout != _reading ) Readout = _reading;
	}
}

/// <summary>
/// Shows what's on its network. Pick what to show in the inspector, or leave that empty to show everything.
/// </summary>
[Title( "Life Support Screen" ), Category( "Spacebuild" ), Icon( "monitor" ), Pip( PipCategory.Device )]
public sealed class SbScreen : SbDevice
{
	/// <summary>
	/// Resources to show, separated by commas. For example: energy, oxygen, water
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Screen" )] public string Resources { get; set; } = "";

	/// <summary>
	/// The middle of the model's screen, which way it faces, and how big it is.
	/// </summary>
	[Property] public Vector3 ScreenCenter { get; set; }
	[Property] public Vector2 ScreenSize { get; set; } = new Vector2( 48f, 24f );

	TextRenderer _text;

	protected override float BaseVolume => 11829f;
	protected override float BaseMass => 20f;
	protected override float BaseHealth => 60f;

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	protected override List<string> ShownResources
	{
		get
		{
			var wanted = new List<string>();
			foreach ( var name in (Resources ?? "").Split( ',' ) )
			{
				var trimmed = name.Trim().ToLowerInvariant();
				if ( trimmed.Length > 0 ) wanted.Add( trimmed );
			}

			if ( wanted.Count == 0 && Holder.Net != null )
			{
				foreach ( var net in Holder.Net.Reachable() )
				{
					foreach ( var resource in net.Stores.Keys )
						if ( !wanted.Contains( resource ) && Amount( resource ) + Holder.Capacity( resource ) > 0f ) wanted.Add( resource );
				}
			}
			return wanted;
		}
	}

	public override void TurnOn()
	{
		if ( Amount( SbRes.Energy ) <= MathF.Round( 4f * Multiplier ) )
		{
			PlaySound( SbSounds.Warning );
			return;
		}
		base.TurnOn();
		PlaySound( SbSounds.Click );
	}

	public override void Think()
	{
		if ( !Active ) return;
		var energy = MathF.Max( 1f, MathF.Round( 4f * Multiplier ) );
		if ( Consume( SbRes.Energy, energy ) >= energy ) return;
		Active = false;
		PlaySound( SbSounds.Warning );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( !_text.IsValid() )
		{
			if ( !Active ) return;
			var go = new GameObject( GameObject, true, "screen text" );
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			go.LocalPosition = ScreenCenter + Vector3.Up * 0.3f;
			go.LocalRotation = Rotation.LookAt( Vector3.Up, Vector3.Forward );
			_text = go.AddComponent<TextRenderer>();
			_text.Color = new Color( 0.55f, 0.9f, 1f );
			_text.FontSize = 64f;
		}

		_text.Enabled = Active;
		if ( !Active ) return;

		var lines = Math.Max( 4, Readout.Split( '\n' ).Length + 1 );
		_text.Scale = ScreenSize.y / (lines * 80f);
		if ( _text.Text != Readout ) _text.Text = Readout;
	}
}

/// <summary>
/// A plant that turns carbon dioxide into oxygen while it has water and the temperature suits it. Use it to water it.
/// </summary>
[Title( "Air Hydroponics" ), Category( "Spacebuild" ), Icon( "potted_plant" ), Pip( PipCategory.Device )]
public sealed class SbPlant : SbDevice
{
	[Property, Sync( SyncFlags.FromHost )] public float Moisture { get; set; } = 100f;

	protected override float BaseMass => 10f;
	protected override float BaseHealth => 50f;
	protected override string UseIcon => "water_drop";
	protected override string StateText => (Active ? "Growing" : "Withered") + ", " + MathF.Round( Moisture ).ToString() + "% watered";
	protected override Color AliveTint => Active ? Color.White : new Color( 0.3f, 0.3f, 0.3f );
	protected override List<string> ShownResources => new List<string> { SbRes.CarbonDioxide, SbRes.Oxygen, SbRes.Water };

	protected override void Setup()
	{
		base.Setup();
		Active = true;
	}

	protected override void OnUsed( Player player ) => Repair();

	public override void Repair()
	{
		base.Repair();
		Moisture = 100f;
		Active = true;
	}

	/// <summary>
	/// Plants stop growing below 5 degrees and above 45.
	/// </summary>
	static float Growth( float temperature )
	{
		if ( temperature < 278f || temperature > 318f ) return 0f;
		if ( temperature < 283f || temperature > 308f ) return 0.25f;
		if ( temperature < 288f || temperature > 303f ) return 0.5f;
		return 1f;
	}

	public override void Think()
	{
		if ( WaterLevel > 0 || Consume( SbRes.Water, 1f ) > 0f )
		{
			Moisture = MathF.Min( 100f, Moisture + 1f );
			Active = true;
		}
		else if ( Moisture > 0f )
		{
			Moisture -= 1f;
		}
		else
		{
			Active = false;
		}

		if ( !Active ) return;

		var growth = Environment != null ? Growth( World.TemperatureAt( GameObject, Environment ) ) : 1f;
		var wanted = MathF.Round( 3f * growth );
		if ( wanted <= 0f ) return;

		// Clean the air first, then the tanks
		var cleaned = Environment != null ? Environment.Convert( SbGas.CarbonDioxide, SbGas.Oxygen, wanted ) : 0f;
		var stored = Consume( SbRes.CarbonDioxide, wanted - cleaned );
		if ( stored > 0f ) SupplyOrVent( SbRes.Oxygen, stored );
	}
}

/// <summary>
/// A tree for map makers that keeps a planet's air fresh.
/// </summary>
[Title( "Dev Tree" ), Category( "Spacebuild" ), Icon( "park" )]
public sealed class SbDevTree : SbDevice
{
	/// <summary>
	/// Oxygen made every second.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Tree" ), Range( 0, 10000 )] public float RefreshRate { get; set; }

	protected override bool IsUsable => false;
	protected override float BaseMass => 200f;
	protected override float BaseHealth => 600f;

	public override void Think()
	{
		if ( RefreshRate <= 0f || Environment == null ) return;
		var left = RefreshRate - Environment.Convert( SbGas.CarbonDioxide, SbGas.Oxygen, RefreshRate );
		if ( left > 0f ) left -= Environment.Convert( SbGas.Empty, SbGas.Oxygen, left );
		if ( left > 0f && Environment.Percent( SbGas.Oxygen ) < 10f ) left -= Environment.Convert( SbGas.Nitrogen, SbGas.Oxygen, left );
		if ( left > 0f && Environment.Percent( SbGas.Oxygen ) < 10f ) Environment.Convert( SbGas.Hydrogen, SbGas.Oxygen, left );
	}
}
