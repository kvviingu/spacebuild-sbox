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
		if ( Stage >= 3 )
		{
			PlaySound( SbSounds.Refuse );
			return;
		}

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
	float _nextFlicker;
	bool _dark;

	protected override float BaseVolume => 11829f;
	protected override float BaseMass => 5f;
	protected override float BaseHealth => 10f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy };

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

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

		// A damaged lamp is dimmer and a critical one flickers. Every player does their own.
		var color = LightColor;
		if ( Stage >= 2 )
		{
			color *= 0.6f;
			color.a = LightColor.a;
		}

		if ( Stage < 3 ) _dark = false;
		else if ( Time.Now >= _nextFlicker )
		{
			_dark = !_dark;
			_nextFlicker = Time.Now + (_dark ? Game.Random.Float( 0.05f, 0.25f ) : Game.Random.Float( 0.05f, 1.2f ));
		}

		_light.Enabled = Active && !_dark;
		_light.LightColor = color;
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

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	public override void Think()
	{
		if ( Active && Consume( SbRes.Energy, 4f ) <= 0f )
		{
			Active = false;
			PlaySound( SbSounds.Warning );
		}

		var field = Active ? Environment : null;
		var temperature = field != null ? World.TemperatureAt( GameObject, field ) : 0f;
		Send( nameof( OxygenOutput ), OxygenOutput, field != null ? field.Percent( SbGas.Oxygen ) : 0f );
		Send( nameof( CarbonDioxideOutput ), CarbonDioxideOutput, field != null ? field.Percent( SbGas.CarbonDioxide ) : 0f );
		Send( nameof( NitrogenOutput ), NitrogenOutput, field != null ? field.Percent( SbGas.Nitrogen ) : 0f );
		Send( nameof( HydrogenOutput ), HydrogenOutput, field != null ? field.Percent( SbGas.Hydrogen ) : 0f );
		Send( nameof( EmptyOutput ), EmptyOutput, field != null ? field.Percent( SbGas.Empty ) : 0f );
		Send( nameof( PressureOutput ), PressureOutput, field != null ? field.Pressure : 0f );
		Send( nameof( TemperatureOutput ), TemperatureOutput, temperature );
		Send( nameof( GravityOutput ), GravityOutput, field != null ? field.Gravity : 0f );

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
/// The panel drawn on nodes and screens. Same size, colours and spacing as the original: 1250 by 675 pixels,
/// with a 60 pixel title and 40 pixel lines.
/// </summary>
public sealed class SbPanel
{
	const float PixelsWide = 1250f;
	const float PixelsHigh = 675f;
	const float Border = 5f;
	const float Distance = 512f;
	public const int LineLength = 47;

	GameObject _root;
	readonly List<TextRenderer> _rows = new List<TextRenderer>();
	string _shown;

	/// <summary>
	/// Call this every frame. Nothing shows when the text is empty or the camera is far away.
	/// </summary>
	public void Draw( GameObject owner, Vector3 center, float width, Color border, bool title, string text )
	{
		var camera = owner.Scene.Camera;
		var visible = !string.IsNullOrEmpty( text ) && camera.IsValid() && (camera.WorldPosition - owner.WorldPosition).Length < Distance;
		if ( !_root.IsValid() )
		{
			if ( !visible ) return;
			Build( owner, center, width / PixelsWide, border );
		}
		if ( _root.Enabled != visible ) _root.Enabled = visible;
		if ( !visible || _shown == text ) return;
		_shown = text;

		var lines = text.Split( '\n' );
		var top = 10f;
		var spacing = 70f;
		if ( lines.Length > 1 ) spacing = MathF.Min( 70f, (PixelsHigh - 20f - (title ? 70f : 0f)) / (lines.Length - (title ? 1 : 0)) );
		for ( int i = 0; i < Math.Max( lines.Length, _rows.Count ); i++ )
		{
			if ( i == _rows.Count ) _rows.Add( AddRow() );
			var row = _rows[i];
			// A row that was never given any text shows the engine's own
			var blank = i >= lines.Length || lines[i].Trim().Length == 0;
			row.GameObject.Enabled = !blank;
			if ( blank )
			{
				top += title && i == 0 ? 70f : spacing;
				continue;
			}

			var isTitle = title && i == 0;
			row.FontSize = isTitle ? 60f : MathF.Min( MathF.Min( 40f, spacing ), 1900f / Math.Max( 1, lines[i].Length ) );
			row.Color = isTitle ? Color.White : new Color( 0.784f, 0.784f, 1f );
			row.Text = lines[i];
			row.GameObject.LocalPosition = At( 15f, top, 0.004f * PixelsWide );
			top += isTitle ? 70f : spacing;
		}
	}

	/// <summary>
	/// The line of an eight line panel with a title that someone looks at, from 0, or -1.
	/// </summary>
	public static int LineAt( GameObject screen, float width, Vector3 eye, Vector3 look )
	{
		if ( !screen.IsValid() ) return -1;
		var from = screen.WorldRotation.Inverse * (eye - screen.WorldPosition);
		var along = screen.WorldRotation.Inverse * look;
		if ( from.z <= 0f || along.z >= -0.01f ) return -1;
		var hit = (from + along * (from.z / -along.z)) * (PixelsWide / width);
		if ( MathF.Abs( hit.y ) > PixelsWide * 0.5f || MathF.Abs( hit.x ) > PixelsHigh * 0.5f ) return -1;
		var top = PixelsHigh * 0.5f - hit.x - 10f;
		return top < 70f ? 0 : Math.Min( 7, 1 + (int)((top - 70f) / 70f) );
	}

	/// <summary>
	/// The text with an arrow in front of the line the player looks at.
	/// </summary>
	public static string Mark( GameObject screen, float width, string text )
	{
		var camera = screen.Scene.Camera;
		if ( !camera.IsValid() || (camera.WorldPosition - screen.WorldPosition).Length > 120f ) return text;
		var line = LineAt( screen, width, camera.WorldPosition, camera.WorldRotation.Forward );
		var lines = text.Split( '\n' );
		if ( line < 1 || line >= lines.Length || lines[line].Trim().Length == 0 ) return text;
		lines[line] = "> " + lines[line];
		return string.Join( "\n", lines );
	}

	// Pixels from the top left corner. The panel lies flat and its top points forward.
	static Vector3 At( float x, float y, float up ) => new Vector3( PixelsHigh * 0.5f - y, PixelsWide * 0.5f - x, up );

	void Build( GameObject owner, Vector3 center, float scale, Color border )
	{
		_rows.Clear();
		_shown = null;
		_root = new GameObject( owner, true, "panel" );
		_root.NetworkMode = NetworkMode.Never;
		_root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		_root.LocalPosition = center;
		_root.LocalScale = new Vector3( scale, scale, scale );

		AddBox( 0f, 0f, PixelsWide, PixelsHigh, 4f, Color.Black );
		AddBox( -Border, -Border, PixelsWide + Border * 2f, Border, 6f, border );
		AddBox( -Border, PixelsHigh, PixelsWide + Border * 2f, Border, 6f, border );
		AddBox( -Border, 0f, Border, PixelsHigh, 6f, border );
		AddBox( PixelsWide, 0f, Border, PixelsHigh, 6f, border );
	}

	void AddBox( float left, float top, float width, float height, float thick, Color color )
	{
		var go = new GameObject( _root, true, "box" );
		var box = go.AddComponent<ModelRenderer>();
		box.Model = Model.Load( "models/dev/box.vmdl" );
		box.MaterialOverride = Material.Load( "spacebuild/materials/screens/panel.vmat" );
		box.Tint = color;
		var size = box.Model.Bounds.Size;
		go.LocalPosition = At( left + width * 0.5f, top + height * 0.5f, 0f );
		go.LocalScale = new Vector3( height / size.x, width / size.y, thick / size.z );
	}

	TextRenderer AddRow()
	{
		var go = new GameObject( _root, true, "row" );
		go.LocalRotation = Rotation.LookAt( Vector3.Down, Vector3.Forward );
		var row = go.AddComponent<TextRenderer>();
		row.FontFamily = "Verdana";
		row.FontWeight = 600;
		row.Scale = 1f;
		row.HorizontalAlignment = TextRenderer.HAlignment.Left;
		row.VerticalAlignment = TextRenderer.VAlignment.Top;
		return row;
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

	/// <summary>
	/// What the screen says.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public string ScreenText { get; set; } = "";

	SbPanel _panel;

	protected override float BaseVolume => 11829f;
	protected override float BaseMass => 20f;
	protected override float BaseHealth => 60f;

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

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

	public override void UpdateReadout()
	{
		base.UpdateReadout();

		var text = "Resource: amount/maxamount   [amount/maxamount in other nodes]";
		var shown = ShownResources;
		foreach ( var resource in shown )
		{
			var here = 0f;
			var hereMax = 0f;
			SbStore store;
			if ( Holder.Net != null && Holder.Net.Stores.TryGetValue( resource, out store ) )
			{
				here = store.Value;
				hereMax = store.Max;
			}
			var other = Holder.Net != null ? Holder.Net.Amount( resource ) - here : 0f;
			var otherMax = Holder.Net != null ? Holder.Net.Capacity( resource ) - hereMax : 0f;
			text += "\n" + SbRes.Title( resource ) + ": " + MathF.Round( here ).ToString( "0" ) + "/" + MathF.Round( hereMax ).ToString( "0" )
				+ "   [" + MathF.Round( other ).ToString( "0" ) + "/" + MathF.Round( otherMax ).ToString( "0" ) + "]";
		}
		if ( shown.Count == 0 ) text += "\nNo resources Selected";
		if ( ScreenText != text ) ScreenText = text;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( _panel == null ) _panel = new SbPanel();
		_panel.Draw( GameObject, ScreenCenter + Vector3.Up * 0.3f, ScreenSize.x, new Color( 0.608f, 0.608f, 1f ), false, Active ? ScreenText : "" );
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
