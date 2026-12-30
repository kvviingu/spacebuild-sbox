//
// Devices that make a place livable. Numbers are from lua/entities/base_climate_control, base_gravity_control,
// base_air_exchanger and base_temperature_exchanger.
//

/// <summary>
/// A device with an environment of its own around it.
/// </summary>
[Hide]
public class SbRegulator : SbDevice
{
	/// <summary>
	/// How far the bubble reaches when it's on.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Regulator" ), Range( 0, 4096 ), Step( 16 )] public float BubbleRadius { get; set; } = 1024f;

	/// <summary>
	/// Gravity inside the bubble. 1 is like Earth.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Regulator" ), Range( 0, 4 ), Step( 0.05f )] public float BubbleGravity { get; set; } = 1f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnOutput { get; set; } = new SignalOutput();

	protected SbField MyField;

	protected virtual float MaxRadius => 1024f;

	/// <summary>
	/// The bubble. It has no size while the device is off.
	/// </summary>
	public virtual SbField Field => null;

	/// <summary>
	/// How big the bubble is, smaller when it's damaged. It never shrinks away completely, so the air survives.
	/// </summary>
	protected float CurrentRadius => Active ? Math.Clamp( BubbleRadius, 0f, MaxRadius ) * MathF.Max( 0.1f, 1f - Loss( 0f, 0.3f, 0.5f ) ) : 0f;

	/// <summary>
	/// A critical bubble drops out for a second now and then. Synced because every player applies their own gravity.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool Flickering { get; set; }

	protected void UpdateFlicker() => Flickering = Active && Stage >= 3 && Fails( 0.25f );

	protected override float BaseMass => 1200f;
	protected override float BaseHealth => 1000f;
	protected override string LoopSound => Active ? SbSounds.Regulator : null;

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	[SignalInput.Analog( Id = "Radius" ), Title( "Radius" )]
	public void RadiusSignal( float value ) => BubbleRadius = value >= 0f ? MathF.Min( value, MaxRadius ) : MaxRadius;

	[SignalInput.Analog( Id = "Gravity" ), Title( "Gravity" )]
	public void GravitySignal( float value ) => BubbleGravity = MathF.Max( 0f, value );

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
			case "Radius": RadiusSignal( value ); return true;
			case "Gravity": GravitySignal( value ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	protected override void OnDamaged()
	{
		base.OnDamaged();
		if ( Active && Roll( 1, 10 ) <= 3 ) TurnOff();
	}
}

/// <summary>
/// Fills a bubble with breathable air at a comfortable temperature, as long as it gets oxygen, energy and coolant.
/// </summary>
[Title( "Climate Regulator" ), Category( "Spacebuild" ), Icon( "thermostat" ), Pip( PipCategory.Device )]
public sealed class SbClimateRegulator : SbRegulator
{
	/// <summary>
	/// Stop adding oxygen at this percentage.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Regulator" ), Range( 0, 100 )] public float MaxOxygen { get; set; } = 100f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Oxygen Level" )]
	public SignalOutput OxygenOutput { get; set; } = new SignalOutput();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Temperature" )]
	public SignalOutput TemperatureOutput { get; set; } = new SignalOutput();

	protected override float MaxRadius => 4096f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Oxygen, SbRes.Water, SbRes.Nitrogen };

	public override SbField Field
	{
		get
		{
			if ( MyField == null )
			{
				MyField = new SbField();
				MyField.Kind = SbFieldKind.Climate;
				MyField.Source = this;
				MyField.Air = new SbAir();
				MyField.Air.Density = SbAir.RegulatorDensity;
				MyField.Air.Create( 0, 1, 1, 1, 0, 0, 0, 0 );
				MyField.Temperature = 0f;
			}
			MyField.Name = Title;
			MyField.Radius = Flickering ? 0f : CurrentRadius;
			MyField.Gravity = BubbleGravity;
			return MyField;
		}
	}

	/// <summary>
	/// Every cost scales with this. It works out to 4 while running.
	/// </summary>
	float CostScale => MathF.Ceiling( MathF.Max( CurrentRadius, 1f ) / MaxRadius ) * MathF.Ceiling( MaxRadius / 1024f );

	[SignalInput.Analog( Id = "MaxOxygen" ), Title( "Max Oxygen" )]
	public void MaxOxygenSignal( float value ) => MaxOxygen = Math.Clamp( MathF.Round( value ), 0f, 100f );

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "MaxOxygen": MaxOxygenSignal( value ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	public override void TurnOn()
	{
		if ( Active ) return;
		Active = true;
		Consume( SbRes.Energy, 200f * CostScale );
	}

	public override void TurnOff()
	{
		if ( !Active ) return;

		// Put the air back in the tanks, and let out what doesn't fit
		var air = Field.Air;
		Reclaim( SbRes.Oxygen, air.Oxygen );
		Reclaim( SbRes.CarbonDioxide, air.CarbonDioxide );
		Reclaim( SbRes.Nitrogen, air.Nitrogen );
		Reclaim( SbRes.Hydrogen, air.Hydrogen );
		air.Create( 0, 1, 1, 1, 0, 0, 0, 0 );
		Field.Temperature = 0f;
		Active = false;
	}

	void Reclaim( string resource, double amount )
	{
		if ( amount > 0.0 ) SupplyOrVent( resource, (float)amount );
	}

	public override void Think()
	{
		if ( Active ) Regulate();
		UpdateFlicker();
		Send( nameof( OnOutput ), OnOutput, Active );
		Send( nameof( OxygenOutput ), OxygenOutput, Active ? Field.Percent( SbGas.Oxygen ) : 0f );
		Send( nameof( TemperatureOutput ), TemperatureOutput, Active ? Field.Temperature : 0f );
	}

	void Regulate()
	{
		var scale = CostScale;
		if ( Amount( SbRes.Energy ) < 3f * scale )
		{
			TurnOff();
			return;
		}
		Consume( SbRes.Energy, 3f * scale );

		var field = Field;
		var air = field.Air;
		if ( air.Radius != CurrentRadius ) Resize( air, CurrentRadius );

		// Oxygen
		if ( air.Oxygen < air.Max * (MaxOxygen / 100f) )
		{
			var needed = 5f * scale;
			var power = needed > 0f ? Math.Clamp( Amount( SbRes.Energy ) / needed, 0f, 1f ) : 1f;
			Consume( SbRes.Energy, needed );

			var room = (float)(air.Max * (MaxOxygen / 100f) - air.Oxygen);
			var wanted = MathF.Min( MathF.Min( MathF.Ceiling( 5000f * power ), Amount( SbRes.Oxygen ) ), room );
			if ( air.Empty >= 1.0 ) Consume( SbRes.Oxygen, air.Convert( SbGas.Empty, SbGas.Oxygen, wanted ) );
			else if ( air.CarbonDioxide >= 1.0 ) Swap( air, SbGas.CarbonDioxide, SbRes.CarbonDioxide, wanted );
			else if ( air.Nitrogen >= 1.0 ) Swap( air, SbGas.Nitrogen, SbRes.Nitrogen, wanted );
			else if ( air.Hydrogen >= 1.0 ) Swap( air, SbGas.Hydrogen, SbRes.Hydrogen, wanted );
		}

		// Holding a bubble together against pressure costs more
		var outsidePressure = Environment != null ? Environment.Pressure : 0f;
		if ( outsidePressure > 1f ) Consume( SbRes.Energy, (outsidePressure - 1f) * 2f * scale );

		// Drift towards the temperature outside
		var outside = Environment != null ? World.TemperatureAt( GameObject, Environment ) : 288f;
		var difference = outside - field.Temperature;
		field.Temperature += difference > 0f ? MathF.Ceiling( difference / 100f ) : -MathF.Ceiling( -difference / 100f );

		if ( field.Temperature < 283f ) Heat( field, scale );
		else if ( field.Temperature > 308f ) Cool( field, scale );
	}

	void Resize( SbAir air, float radius )
	{
		if ( air.Radius <= 0.0 )
		{
			air.Create( radius, 1, 1, 1, 0, 0, 0, 0 );
			return;
		}
		air.Resize( radius );
	}

	void Swap( SbAir air, SbGas gas, string resource, float amount )
	{
		var swapped = air.Convert( gas, SbGas.Oxygen, amount );
		Consume( SbRes.Oxygen, swapped );
		SupplyOrVent( resource, swapped );
	}

	void Heat( SbField field, float scale )
	{
		// Bigger steps while it's far off. Each step costs its overhead plus one energy per degree.
		var step = 5f;
		var overhead = 2f;
		if ( field.Temperature + 60f <= 308f ) { step = 60f; overhead = 24f; }
		else if ( field.Temperature + 30f <= 308f ) { step = 30f; overhead = 12f; }
		else if ( field.Temperature + 15f <= 308f ) { step = 15f; overhead = 6f; }

		Consume( SbRes.Energy, overhead * scale );
		var used = Consume( SbRes.Energy, step * scale );
		field.Temperature += step * (used / (step * scale));
	}

	void Cool( SbField field, float scale )
	{
		var step = 5f;
		var overhead = 2f;
		if ( field.Temperature - 60f >= 283f ) { step = 60f; overhead = 24f; }
		else if ( field.Temperature - 30f >= 283f ) { step = 30f; overhead = 12f; }
		else if ( field.Temperature - 15f >= 283f ) { step = 15f; overhead = 6f; }

		Consume( SbRes.Energy, overhead * scale );

		// Nitrogen cools five times better than water
		var nitrogen = step / 5f * scale;
		var water = step * scale;
		if ( Amount( SbRes.Nitrogen ) > nitrogen || Amount( SbRes.Water ) <= 0f )
			field.Temperature -= step * (Consume( SbRes.Nitrogen, nitrogen ) / nitrogen);
		else
			field.Temperature -= step * (Consume( SbRes.Water, water ) / water);
	}
}

/// <summary>
/// Makes gravity, and only gravity, in a bubble. Fighting the gravity that's already there costs more.
/// </summary>
[Title( "Gravity Regulator" ), Category( "Spacebuild" ), Icon( "south" ), Pip( PipCategory.Device )]
public sealed class SbGravityRegulator : SbRegulator
{
	protected override float MaxRadius => 1024f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy };

	public override SbField Field
	{
		get
		{
			if ( MyField == null )
			{
				MyField = new SbField();
				MyField.Kind = SbFieldKind.Gravity;
				MyField.Source = this;
			}
			MyField.Name = MyField.Parent != null ? MyField.Parent.Name : Title;
			MyField.Radius = Flickering ? 0f : CurrentRadius;
			MyField.Gravity = BubbleGravity;
			return MyField;
		}
	}

	public override void Think()
	{
		Send( nameof( OnOutput ), OnOutput, Active );
		UpdateFlicker();
		if ( !Active ) return;

		var outside = Environment != null ? Environment.Gravity : 1f;
		var ratio = BubbleGravity / MathF.Max( outside, 0.1f );
		var energy = MathF.Round( 25f * Multiplier + 25f * ratio * Multiplier );
		if ( Amount( SbRes.Energy ) < energy )
		{
			PlaySound( SbSounds.Warning );
			TurnOff();
			Flickering = false;
			return;
		}
		Consume( SbRes.Energy, energy );
	}
}

/// <summary>
/// A device that looks after players near it instead of making a bubble.
/// </summary>
[Hide]
public class SbExchanger : SbDevice
{
	/// <summary>
	/// How close players have to be.
	/// </summary>
	[Property] public float Range { get; set; } = 256f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnOutput { get; set; } = new SignalOutput();

	protected override float BaseMass => 100f;
	protected override string LoopSound => Active ? SbSounds.Regulator : null;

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

	/// <summary>
	/// Switch off when it's out of what it needs.
	/// </summary>
	protected virtual void CheckResources() { }

	bool _flickering;

	/// <summary>
	/// Whether it looks after someone here. Damage shortens the range and a critical one drops out now and then.
	/// </summary>
	public bool Reaches( Vector3 position ) => Active && !_flickering && (position - WorldPosition).Length < Range * (1f - Loss( 0f, 0.3f, 0.5f ));

	public override void Think()
	{
		if ( Active )
		{
			Consume( SbRes.Energy, 5f );
			CheckResources();
		}
		_flickering = Active && Stage >= 3 && Fails( 0.25f );
		Send( nameof( OnOutput ), OnOutput, Active );
	}

	protected override void OnDamaged()
	{
		base.OnDamaged();
		if ( Active && Roll( 1, 10 ) <= 3 ) TurnOff();
	}
}

/// <summary>
/// Gives everyone nearby air to breathe.
/// </summary>
[Title( "Air Exchanger" ), Category( "Spacebuild" ), Icon( "air" ), Pip( PipCategory.Device )]
public sealed class SbAirExchanger : SbExchanger
{
	protected override float BaseHealth => 600f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Oxygen };

	protected override void CheckResources()
	{
		if ( Amount( SbRes.Energy ) < 5f || Amount( SbRes.Oxygen ) < 5f ) TurnOff();
	}

	/// <summary>
	/// One player breathing for a second.
	/// </summary>
	public void Breathe()
	{
		Consume( SbRes.Energy, 5f );
		Consume( SbRes.Oxygen, 5f );
		SupplyOrVent( SbRes.CarbonDioxide, 5f );
		CheckResources();
	}

	/// <summary>
	/// Shield one player from high pressure. Returns the pressure it couldn't handle.
	/// </summary>
	public float ReducePressure( float pressure )
	{
		var share = pressure >= 25f ? 1f : MathF.Round( pressure / 25f );
		Consume( SbRes.Energy, 5f * share );
		Consume( SbRes.Oxygen, 5f * share );
		return MathF.Max( 0f, pressure - 25f );
	}
}

/// <summary>
/// Keeps everyone nearby at a comfortable temperature.
/// </summary>
[Title( "Temperature Exchanger" ), Category( "Spacebuild" ), Icon( "device_thermostat" ), Pip( PipCategory.Device )]
public sealed class SbTemperatureExchanger : SbExchanger
{
	const float Step = 5f;

	protected override float BaseHealth => 500f;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Water };

	protected override void CheckResources()
	{
		if ( Amount( SbRes.Energy ) < 5f )
		{
			TurnOff();
			return;
		}

		if ( Environment == null ) return;
		if ( World.TemperatureAt( GameObject, Environment ) > 303f && Amount( SbRes.Water ) < 5f ) TurnOff();
	}

	/// <summary>
	/// How many degrees to change for one player, five at a time until it's comfortable or something runs out.
	/// </summary>
	public float Adjust( float temperature )
	{
		var change = 0f;
		for ( int i = 0; i < 4000 && Active; i++ )
		{
			if ( temperature + change < 288f )
			{
				Consume( SbRes.Energy, 5f );
				change += Step;
			}
			else if ( temperature + change > 303f )
			{
				if ( Consume( SbRes.Water, 5f ) < 5f )
				{
					TurnOff();
					break;
				}
				change -= Step;
			}
			else
			{
				break;
			}
			if ( Amount( SbRes.Energy ) < 5f ) TurnOff();
		}
		return change;
	}
}
