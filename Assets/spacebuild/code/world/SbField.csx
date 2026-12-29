/// <summary>
/// The kinds of place that change what it's like to be there.
/// </summary>
public enum SbFieldKind
{
	Space,
	Planet,
	Star,
	Climate,
	Gravity
}

/// <summary>
/// One environment: open space, a planet, a star, or the bubble around a regulator.
/// Ported from the environment entities in lua/entities/base_sb_*.
/// </summary>
public sealed class SbField
{
	/// <summary>
	/// Open space is 14 kelvin, with no air and no gravity.
	/// </summary>
	public const float SpaceTemperature = 14f;

	public SbFieldKind Kind;
	public Component Source;
	public string Name = "Space";
	public float Radius;
	public bool IsCube;
	public float Gravity;
	public SbAir Air;

	/// <summary>
	/// The field this one sits inside. Regulators fall back on it.
	/// </summary>
	public SbField Parent;

	/// <summary>
	/// Shade temperature of a planet, core temperature of a star, or what a climate regulator keeps.
	/// </summary>
	public float Temperature = SpaceTemperature;

	/// <summary>
	/// Sunlit temperature of a planet, or the middle layer of a star.
	/// </summary>
	public float Temperature2;

	/// <summary>
	/// The outer layer of a star.
	/// </summary>
	public float Temperature3;

	public bool IsSpace => Kind == SbFieldKind.Space;
	public bool IsPlanet => Kind == SbFieldKind.Planet;
	public bool IsStar => Kind == SbFieldKind.Star;

	/// <summary>
	/// Regulators win over stars, which win over planets.
	/// </summary>
	public int Priority => Kind == SbFieldKind.Space ? 0 : Kind == SbFieldKind.Planet ? 1 : Kind == SbFieldKind.Star ? 2 : 3;

	Vector3 Position => Source.IsValid() ? Source.WorldPosition : Vector3.Zero;

	public bool Contains( Vector3 position )
	{
		if ( Kind == SbFieldKind.Space || Radius <= 0f || !Source.IsValid() ) return false;
		var offset = position - Position;
		if ( IsCube ) return MathF.Abs( offset.x ) < Radius && MathF.Abs( offset.y ) < Radius && MathF.Abs( offset.z ) < Radius;
		return offset.Length < Radius;
	}

	/// <summary>
	/// Whether this field takes over from another one that also contains the position.
	/// </summary>
	public bool Beats( SbField other, Vector3 position )
	{
		if ( other == null || other.IsSpace ) return true;
		if ( Priority != other.Priority ) return Priority > other.Priority;
		if ( Radius <= other.Radius ) return true;
		return (position - Position).Length < (position - other.Position).Length;
	}

	// A gravity regulator only changes gravity. Everything else is whatever it's sitting in.
	SbField AirField => Kind == SbFieldKind.Gravity && Parent != null ? Parent : this;

	public float Percent( SbGas gas )
	{
		var field = AirField;
		return field.Air != null ? (float)field.Air.Percent( gas ) : 0f;
	}

	public float Atmosphere
	{
		get
		{
			var source = AirField;
			return source.Air != null ? (float)source.Air.Atmosphere : 0f;
		}
	}

	public float Pressure
	{
		get
		{
			var source = AirField;
			return source.Air != null ? (float)source.Air.CurrentPressure : 0f;
		}
	}

	public float Convert( SbGas from, SbGas to, float amount )
	{
		var field = AirField;
		return field.Air != null ? field.Air.Convert( from, to, amount ) : 0f;
	}

	/// <summary>
	/// Let a resource out into the air. Nothing happens in space.
	/// </summary>
	public void Vent( string resource, float amount )
	{
		if ( resource == SbRes.Steam )
		{
			Convert( SbGas.Empty, SbGas.Hydrogen, amount * 2f );
			Convert( SbGas.Empty, SbGas.Oxygen, MathF.Round( amount / 2f ) );
			return;
		}

		var gas = SbAir.FromResource( resource );
		if ( gas != SbGas.Empty ) Convert( SbGas.Empty, gas, amount );
	}

	/// <summary>
	/// The planet this is on or inside of, or null in space.
	/// </summary>
	public SbField Planet
	{
		get
		{
			var current = this;
			for ( int i = 0; i < 16 && current != null; i++ )
			{
				if ( current.IsPlanet ) return current;
				current = current.Parent;
			}
			return null;
		}
	}

	/// <summary>
	/// Temperature at a spot, in kelvin.
	/// </summary>
	public float TemperatureAt( Vector3 position, bool sunlit )
	{
		if ( Kind == SbFieldKind.Planet )
		{
			// Extra carbon dioxide traps heat
			var temperature = sunlit ? Temperature2 : Temperature;
			var greenhouse = Air != null ? (float)(Air.Percent( SbGas.CarbonDioxide ) - Air.StartingCarbonDioxide) / 100f : 0f;
			return temperature + temperature * greenhouse / 2f;
		}

		if ( Kind == SbFieldKind.Star )
		{
			var distance = (position - Position).Length;
			if ( distance < Radius / 6f ) return Temperature;
			if ( distance < Radius / 3f ) return Temperature2;
			if ( distance < Radius / 2f ) return Temperature3;
			if ( distance < Radius * 2f / 3f ) return Temperature3 / 2f;
			return MathF.Max( Temperature3 / 4f, SpaceTemperature );
		}

		if ( Kind == SbFieldKind.Gravity && Parent != null ) return Parent.TemperatureAt( position, sunlit );
		return Temperature;
	}
}
