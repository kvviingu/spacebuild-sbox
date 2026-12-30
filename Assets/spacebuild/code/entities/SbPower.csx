//
// Things that make energy, plus the ram scoop. Numbers are from lua/entities/generator_energy_* and generator_ramscoop.
//

/// <summary>
/// Shared by generators that run by themselves.
/// </summary>
[Hide]
public class SbPassiveGenerator : SbDevice
{
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Output" )]
	public SignalOutput Output { get; set; } = new SignalOutput();

	protected override bool IsUsable => false;
	protected override string StateText => Active ? "Running" : "Idle";

	/// <summary>
	/// The share of its output that damage takes away. Always 0 without damage stages.
	/// </summary>
	protected float WearLoss => Loss( 0.15f, 0.5f, 0.8f );

	/// <summary>
	/// A wreck now and then makes nothing for a second.
	/// </summary>
	protected bool Stalls() => Stage >= 3 && Fails( 0.2f );
}

/// <summary>
/// Makes energy from sunlight. Best in space, where there's no air in the way.
/// </summary>
[Title( "Solar Panel" ), Category( "Spacebuild" ), Icon( "solar_power" ), Pip( PipCategory.Device )]
public sealed class SbSolarPanel : SbPassiveGenerator
{
	protected override float BaseVolume => 1982f;
	protected override float BaseMass => 10f;
	protected override float BaseHealth => 50f;

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, MathF.Ceiling( Multiplier * 8f ) );
	}

	/// <summary>
	/// How much light lands on the panel, from 0 to 1. The Lua version multiplied the vector's parts together,
	/// so a panel lying flat under the sun made nothing. This uses the angle to the sun.
	/// </summary>
	float Light()
	{
		if ( WaterLevel > 1 ) return 0f;
		var light = 0f;
		foreach ( var sun in World.VisibleSuns( WorldPosition + WorldRotation.Up * 4f, GameObject ) )
			light += MathF.Max( 0f, WorldRotation.Up.Dot( sun ) );
		return MathF.Min( light, 1f );
	}

	public override void Think()
	{
		var light = Light();
		Active = light > 0.01f;
		if ( !Active )
		{
			Send( nameof( Output ), Output, 0f );
			return;
		}

		var atmosphere = Environment != null ? Environment.Atmosphere : 1f;
		var energy = MathF.Ceiling( 8f / (atmosphere + 1f) );
		if ( !Staged && Damaged ) energy = MathF.Ceiling( energy / 2f );
		var loss = WearLoss;
		energy = loss > 0f ? RoundLoss( energy * Multiplier * light * (1f - loss) ) : MathF.Ceiling( energy * Multiplier * light );
		if ( Stalls() ) energy = 0f;
		Supply( SbRes.Energy, energy );
		Send( nameof( Output ), Output, energy );
	}
}

/// <summary>
/// Makes energy from wind, so it needs an atmosphere. Don't put it under water.
/// </summary>
[Title( "Wind Generator" ), Category( "Spacebuild" ), Icon( "wind_power" ), Pip( PipCategory.Device )]
public sealed class SbWindGenerator : SbPassiveGenerator
{
	protected override float BaseVolume => 34586f;
	protected override float BaseMass => 200f;
	protected override float BaseHealth => 200f;

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, MathF.Ceiling( Multiplier * 100f ) );
	}

	public override void Think()
	{
		var planet = Environment != null ? Environment.Planet : null;
		Active = Environment == null || (planet != null && planet.Atmosphere > 0f);
		if ( !Active )
		{
			Send( nameof( Output ), Output, 0f );
			return;
		}

		if ( WaterLevel > 1 )
		{
			OnDestroyedByDamage();
			return;
		}

		var wind = 0f;
		if ( Environment == null ) wind = 1f;
		else if ( planet.Atmosphere > 0.2f ) wind = Roll( 1, Math.Max( 1, (int)(100f * planet.Atmosphere) ) ) / 100f;
		if ( !Staged && Damaged ) wind = 0f;

		var loss = WearLoss;
		var energy = MathF.Floor( wind * 100f ) * Multiplier;
		energy = loss > 0f ? RoundLoss( energy * (1f - loss) ) : MathF.Ceiling( energy );
		if ( Stalls() ) energy = 0f;
		Supply( SbRes.Energy, energy );
		Send( nameof( Output ), Output, energy );
	}
}

/// <summary>
/// Makes energy while it's in water.
/// </summary>
[Title( "Hydro Generator" ), Category( "Spacebuild" ), Icon( "waves" ), Pip( PipCategory.Device )]
public sealed class SbHydroGenerator : SbPassiveGenerator
{
	protected override float BaseVolume => 69897f;
	protected override float BaseMass => 10f;
	protected override float BaseHealth => 50f;

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, MathF.Ceiling( Multiplier * 100f ) );
	}

	public override void Think()
	{
		var depth = WaterLevel;
		Active = depth > 0;
		if ( !Active || (!Staged && Damaged && Roll( 1, 10 ) >= 6) )
		{
			Send( nameof( Output ), Output, 0f );
			return;
		}

		var loss = WearLoss;
		var energy = 100f * Multiplier * (depth / 3f);
		energy = loss > 0f ? RoundLoss( energy * (1f - loss) ) : MathF.Round( energy );
		if ( Stalls() ) energy = 0f;
		Supply( SbRes.Energy, energy );
		Send( nameof( Output ), Output, energy );
	}
}

/// <summary>
/// Collects gas from open space. Faster ships collect more.
/// </summary>
[Title( "Ram Scoop" ), Category( "Spacebuild" ), Icon( "cyclone" ), Pip( PipCategory.Device )]
public sealed class SbRamScoop : SbPassiveGenerator
{
	[Property] public string Resource { get; set; } = SbRes.Hydrogen;

	protected override float BaseMass => 200f;
	protected override float BaseHealth => 600f;
	protected override List<string> ShownResources => new List<string> { Resource };

	public override void Think()
	{
		Active = Environment != null && Environment.Planet == null;
		if ( !Active )
		{
			Send( nameof( Output ), Output, 0f );
			return;
		}

		if ( WaterLevel > 1 )
		{
			OnDestroyedByDamage();
			return;
		}

		var speed = 0f;
		var body = GetComponentInParent<Rigidbody>();
		if ( body.IsValid() ) speed = MathF.Max( body.Velocity.Length, body.AngularVelocity.Length );

		var gas = 0f;
		if ( Staged || !Damaged )
		{
			var loss = WearLoss;
			gas = speed > 1f ? Math.Clamp( speed * 0.1f, 1f, 200f ) : 1f;
			gas = loss > 0f ? RoundLoss( gas * (1f - loss) ) : MathF.Round( gas );
			if ( Stalls() ) gas = 0f;
		}
		Supply( Resource, gas );
		Send( nameof( Output ), Output, gas );
	}
}

/// <summary>
/// A lot of energy, as long as it's fed water for cooling and heavy water for stability.
/// Without coolant it damages itself. If it dies with 100,000 energy on the network, it takes everything with it.
/// </summary>
[Title( "Fusion Reactor" ), Category( "Spacebuild" ), Icon( "flare" ), Pip( PipCategory.Device )]
public sealed class SbFusionReactor : SbDevice
{
	const float MeltdownEnergy = 100000f;
	const float MeltdownRadius = 3000f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnOutput { get; set; } = new SignalOutput();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Output" )]
	public SignalOutput Output { get; set; } = new SignalOutput();

	/// <summary>
	/// Damaged with a dangerous amount of energy stored. With damage stages, in critical condition.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool Critical { get; set; }

	int _heavyWaterCount;
	int _alarmCount;

	protected override float BaseVolume => 339933f * 3f;
	protected override float BaseMass => 1000f;
	protected override float BaseHealth => 1000f;
	protected override string LoopSound => Active ? SbSounds.Reactor : null;
	protected override string StateText => Critical && !Staged ? "CRITICAL" : base.StateText;
	protected override List<string> ShownResources => new List<string> { SbRes.Energy, SbRes.Water, SbRes.HeavyWater, SbRes.Steam };

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, MathF.Ceiling( Multiplier * 5000f ) );
		Holder.AddResource( SbRes.Steam, MathF.Ceiling( Multiplier * 0.92f * 45f ) );
		Holder.AddResource( SbRes.Water, MathF.Ceiling( Multiplier * 0.08f * 45f ) );
	}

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

	public override void Repair()
	{
		base.Repair();
		Critical = false;
		_heavyWaterCount = 0;
	}

	public override void Think()
	{
		if ( Active ) Run();
		else Send( nameof( Output ), Output, 0f );
		if ( !IsValid ) return;

		if ( Staged )
		{
			Critical = Stage >= 3;
			if ( (Stage == 2 && Roll( 1, 10 ) <= 2) || (Stage >= 3 && Fails( 0.5f )) ) Consume( SbRes.HeavyWater, 1f );

			// It overheats until it's repaired or switched off
			if ( Stage >= 3 && Active )
			{
				Degrade( 0.01f );
				if ( !IsValid ) return;
			}
		}
		else if ( Damaged )
		{
			Critical = Amount( SbRes.Energy ) >= MeltdownEnergy;
			if ( Roll( 1, 10 ) <= 2 ) Consume( SbRes.HeavyWater, 1f );
		}

		Send( nameof( OnOutput ), OnOutput, Active );
	}

	void Run()
	{
		var energy = 5000f;

		if ( Critical && !Staged )
		{
			var roll = Roll( 1, 10 );
			if ( roll <= 2 ) energy = 0f;
			else if ( roll <= 4 ) energy = MathF.Ceiling( energy / 4f );
			else if ( roll <= 6 ) energy = MathF.Ceiling( energy / 2f );
		}

		// Damaged pipes need more coolant
		var coolant = MathF.Ceiling( 45f * Multiplier * (1f + Loss( 0.25f, 0.25f, 0.25f )) );
		var water = Amount( SbRes.Water );
		if ( water < coolant )
		{
			// Running dry: it cooks itself and barely makes anything
			var cooled = coolant > 0f ? water / coolant : 1f;
			TakeDamage( MathF.Round( 15f - 15f * cooled ) );
			if ( !IsValid ) return;

			// In critical condition the alarm is already going
			if ( !Staged || Stage < 3 )
			{
				_alarmCount++;
				if ( _alarmCount > (Critical ? 1 : 3) )
				{
					_alarmCount = 0;
					PlaySound( SbSounds.Warning );
				}
			}

			if ( energy > 0f ) energy = MathF.Ceiling( energy / Roll( 12 - (int)MathF.Ceiling( 8f * cooled ), 20 ) );
		}
		else
		{
			var used = Consume( SbRes.Water, coolant );
			Supply( SbRes.Steam, MathF.Ceiling( used * 0.92f ) );
			Supply( SbRes.Water, MathF.Ceiling( used * 0.08f ) );
		}

		if ( Amount( SbRes.HeavyWater ) <= 0f )
		{
			// Unstable without heavy water
			energy = MathF.Ceiling( energy * Roll( 20, 80 ) / 100f );
		}
		else
		{
			_heavyWaterCount++;
			if ( _heavyWaterCount >= 5 )
			{
				_heavyWaterCount = 0;
				Consume( SbRes.HeavyWater, MathF.Ceiling( Multiplier ) );
			}
		}

		energy = MathF.Ceiling( energy * Multiplier * (1f - Loss( 0f, 0.3f, 0.5f )) );
		Supply( SbRes.Energy, energy );
		Send( nameof( Output ), Output, energy );
	}

	protected override void OnDestroyedByDamage()
	{
		var rules = Scene.GetAllComponents<SbRules>().FirstOrDefault();
		var allowed = !rules.IsValid() || rules.AllowReactorMeltdown;
		if ( !allowed || Amount( SbRes.Energy ) < MeltdownEnergy )
		{
			Explode( 100f, 256f );
			return;
		}

		Consume( SbRes.Energy, Amount( SbRes.Energy ) );
		Explode( 1000f, MeltdownRadius );
	}
}
