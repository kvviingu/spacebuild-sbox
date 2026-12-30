/// <summary>
/// One player's spacesuit: air, energy to stay warm and coolant to stay cool. The host makes one for every living player.
/// Ported from Ply:LsCheck in lua/caf/addons/server/lifesupport.lua.
/// </summary>
[Hide]
public sealed class SbSuit : Component
{
	public const float MaxSupply = 4000f;
	const float StartingSupply = 200f;
	const float ComfortableMin = 283f;
	const float ComfortableMax = 308f;

	[Sync( SyncFlags.FromHost )] public Player Wearer { get; set; }
	[Sync( SyncFlags.FromHost )] public float Air { get; set; } = StartingSupply;
	[Sync( SyncFlags.FromHost )] public float Energy { get; set; } = StartingSupply;
	[Sync( SyncFlags.FromHost )] public float Coolant { get; set; } = StartingSupply;

	/// <summary>
	/// What the suit's sensors show, for the HUD.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public string Place { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public float Temperature { get; set; } = 288f;
	[Sync( SyncFlags.FromHost )] public float Oxygen { get; set; }
	[Sync( SyncFlags.FromHost )] public float Pressure { get; set; }
	[Sync( SyncFlags.FromHost )] public float Gravity { get; set; } = 1f;
	[Sync( SyncFlags.FromHost )] public bool HasSpace { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Underwater { get; set; }

	/// <summary>
	/// Health lost to the environment, which comes back once it's safe.
	/// </summary>
	float _recover;

	void Hurt( float amount, bool recoverable )
	{
		if ( amount <= 0f || !Wearer.IsValid() ) return;
		if ( recoverable ) _recover += amount;
		Wearer.OnDamage( new DamageInfo( amount, GameObject, null ) );
	}

	/// <summary>
	/// The network the wearer's seat is on, if they're in one.
	/// </summary>
	SbHolder FindSeat()
	{
		var chair = Wearer.GetComponentInParent<BaseChair>( true );
		if ( !chair.IsValid() ) return null;
		var seat = SbShip.PartOf( chair.GameObject ).GetComponentsInChildren<SbPart>( true ).FirstOrDefault( x => x is SbSeat || x is SbPilotSeat );
		return seat != null && seat.IsValid() ? seat.Holder : null;
	}

	/// <summary>
	/// One second of life support. Host only.
	/// </summary>
	public void HostThink( SbWorld world )
	{
		HasSpace = world.HasSpace;
		var position = Wearer.WorldPosition;
		var submerged = world.WaterLevel( position, 72f ) > 2;
		Underwater = submerged;

		var seat = FindSeat();
		var canBreathe = !submerged;
		var comfortable = true;
		SbField field = null;

		if ( world.HasSpace )
		{
			field = world.FindField( position );
			Place = field.Name;
			Oxygen = field.Percent( SbGas.Oxygen );
			Pressure = field.Pressure;
			Gravity = field.Gravity;

			ResistPressure( world, field, seat );
			if ( !Wearer.IsValid() || Wearer.Health < 1f ) return;

			comfortable = ResistTemperature( world, field, seat );
			if ( !Wearer.IsValid() || Wearer.Health < 1f ) return;

			if ( field.Percent( SbGas.Oxygen ) * field.Atmosphere < 5f ) canBreathe = false;
		}

		if ( canBreathe )
		{
			// Fresh air tops the suit up, a little at a time
			if ( Air < 100f ) Air = field != null ? Air + field.Convert( SbGas.Oxygen, SbGas.CarbonDioxide, 100f - Air ) : 100f;
			if ( field != null ) field.Convert( SbGas.Oxygen, SbGas.CarbonDioxide, 5f );
		}
		else if ( !BreatheFrom( world, seat ) )
		{
			if ( Air <= 0f ) Hurt( 10f, true );
			else Air = MathF.Max( 0f, Air - 5f );
			if ( !Wearer.IsValid() || Wearer.Health < 1f ) return;
			if ( Air <= 0f ) return;
		}

		if ( !comfortable || !canBreathe || _recover <= 0f ) return;
		var healed = MathF.Min( 5f, _recover );
		_recover -= healed;
		Wearer.Health = MathF.Min( Wearer.MaxHealth, Wearer.Health + healed );
	}

	/// <summary>
	/// Breathe from the seat's network or a nearby air exchanger instead of the suit.
	/// </summary>
	bool BreatheFrom( SbWorld world, SbHolder seat )
	{
		if ( seat != null && seat.Amount( SbRes.Oxygen ) >= 5f )
		{
			seat.Consume( SbRes.Oxygen, 5f );
			return true;
		}

		foreach ( var part in world.Parts )
		{
			var exchanger = part as SbAirExchanger;
			if ( !exchanger.IsValid() || !exchanger.Reaches( Wearer.WorldPosition ) ) continue;
			exchanger.Breathe();
			return true;
		}
		return false;
	}

	void ResistPressure( SbWorld world, SbField field, SbHolder seat )
	{
		var pressure = field.Pressure - 1.5f;
		if ( pressure <= 0f || Wearer.GetComponentInParent<BaseChair>( true ).IsValid() ) return;

		foreach ( var part in world.Parts )
		{
			var exchanger = part as SbAirExchanger;
			if ( pressure > 0f && exchanger.IsValid() && exchanger.Reaches( Wearer.WorldPosition ) ) pressure = exchanger.ReducePressure( pressure );
		}
		if ( pressure <= 0f ) return;

		// The suit pushes back with air
		var needed = pressure / 5f;
		if ( Air >= needed )
		{
			Air = MathF.Max( 0f, MathF.Round( Air - needed ) );
			return;
		}

		var missing = 1f - Air / needed;
		Air = 0f;
		Hurt( pressure * 50f * missing, false );
	}

	/// <summary>
	/// Returns whether the temperature is fine without the suit's help.
	/// </summary>
	bool ResistTemperature( SbWorld world, SbField field, SbHolder seat )
	{
		var temperature = world.TemperatureAt( Wearer.GameObject, field );
		Temperature = temperature;

		var planet = field.Source as SbPlanet;
		if ( planet.IsValid() && planet.Sunburn && world.VisibleSuns( Wearer.WorldPosition + Vector3.Up * 64f, Wearer.GameObject ).Count > 0 )
		{
			Hurt( 5f, false );
			if ( !Wearer.IsValid() || Wearer.Health < 1f ) return false;
		}

		if ( seat != null )
		{
			if ( temperature < ComfortableMin )
				temperature += seat.Consume( SbRes.Energy, MathF.Ceiling( (ComfortableMin - temperature) / 8f ) ) * 8f;
			if ( temperature > ComfortableMax )
				temperature -= seat.Consume( SbRes.Nitrogen, MathF.Ceiling( (temperature - ComfortableMax) / 16f ) ) * 16f;
			if ( temperature > ComfortableMax )
				temperature -= seat.Consume( SbRes.Water, MathF.Ceiling( (temperature - ComfortableMax) / 8f ) ) * 8f;
		}

		foreach ( var part in world.Parts )
		{
			var exchanger = part as SbTemperatureExchanger;
			if ( exchanger.IsValid() && exchanger.Reaches( Wearer.WorldPosition ) ) temperature += exchanger.Adjust( temperature );
		}

		// Cooling can overshoot by a few degrees, never enough to matter
		if ( temperature >= ComfortableMin - 0.5f && temperature <= ComfortableMax + 0.5f ) return true;

		if ( temperature < ComfortableMin )
		{
			// Losing heat is slower in a vacuum
			var vacuum = field.Pressure <= 0f;
			var cost = vacuum ? 5f : MathF.Ceiling( 5f * (4f - temperature / 72f) );
			if ( Energy > cost )
			{
				Energy -= cost;
				return true;
			}
			Energy = 0f;
			Hurt( vacuum ? 7f : (ComfortableMin - temperature) / 5f, true );
			return false;
		}

		var coolant = MathF.Ceiling( 5f * ((temperature - ComfortableMax) / 72f) );
		if ( Coolant > coolant )
		{
			Coolant -= coolant;
			return true;
		}
		Coolant = 0f;
		Hurt( (temperature - ComfortableMax) / 5f, true );
		return false;
	}
}
