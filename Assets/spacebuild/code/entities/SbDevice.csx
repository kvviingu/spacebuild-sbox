/// <summary>
/// A physical Spacebuild device: it can be used, damaged, repaired and blown up.
/// Ported from base_rd3_entity and LS.DamageLS.
/// </summary>
[Hide]
public class SbDevice : SbPart, Component.IPressable
{
	/// <summary>
	/// Name in the spawn menu and when looking at it.
	/// </summary>
	[Property] public string Title { get; set; } = "Device";

	/// <summary>
	/// Collision volume of the original model in cubic inches. Bigger models store and produce more.
	/// </summary>
	[Property] public float Volume { get; set; } = 4084f;

	[Property, Sync( SyncFlags.FromHost )] public float Health { get; set; } = -1f;
	[Property, Sync( SyncFlags.FromHost )] public float MaxHealth { get; set; }

	/// <summary>
	/// Below half health devices leak, stall or shut down until they're repaired.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost )] public bool Damaged { get; set; }

	/// <summary>
	/// Whether it's running.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost )] public bool Active { get; set; }

	/// <summary>
	/// The mass including what's stored, for whoever simulates the body.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public float CurrentMass { get; set; }

	/// <summary>
	/// The volume that counts as one unit of this device, with its mass and health at that size.
	/// </summary>
	protected virtual float BaseVolume => 4084f;
	protected virtual float BaseMass => 10f;
	protected virtual float BaseHealth => 100f;

	/// <summary>
	/// How much bigger than the base size this is.
	/// </summary>
	public float Multiplier => BaseVolume > 0f ? MathF.Round( Volume ) / BaseVolume : 1f;

	public float EmptyMass => MathF.Max( 1f, MathF.Round( BaseMass * Multiplier ) );

	public override string DisplayName => Title;

	SoundHandle _loop;
	string _loopName;
	float _appliedMass;
	bool _exploded;

	/// <summary>
	/// The looping sound to play right now, or null. Evaluated by every player.
	/// </summary>
	protected virtual string LoopSound => null;

	protected override void Setup()
	{
		MaxHealth = MathF.Max( 1f, MathF.Round( BaseHealth * Multiplier ) );
		if ( Health < 0f ) Health = MaxHealth;
		CurrentMass = EmptyMass;
	}

	protected override void OnStart()
	{
		base.OnStart();
		if ( Networking.IsHost ) AddDamageRelay();
	}

	// ------------------------------------------------------------------ helpers

	protected float Amount( string resource ) => Holder.Amount( resource );
	protected float Consume( string resource, float amount ) => Holder.Consume( resource, amount );
	protected float Supply( string resource, float amount ) => Holder.Supply( resource, amount );

	/// <summary>
	/// Store what fits and let the rest out into the air.
	/// </summary>
	protected void SupplyOrVent( string resource, float amount )
	{
		var left = Supply( resource, amount );
		if ( left > 0f && Environment != null ) Environment.Vent( resource, left );
	}

	protected static int Roll( int from, int to ) => Game.Random.Int( from, to );

	protected int WaterLevel
	{
		get
		{
			var body = GetComponent<Rigidbody>();
			if ( !body.IsValid() ) return World.WaterLevel( WorldPosition, 32f );
			var bounds = body.GetWorldBounds();
			return World.WaterLevel( bounds.Center.WithZ( bounds.Mins.z ), bounds.Size.z );
		}
	}

	/// <summary>
	/// Weigh as much as what's stored inside.
	/// </summary>
	protected void WeighContents( string resource, float perUnit )
	{
		CurrentMass = EmptyMass + Holder.ShareOf( resource ) * perUnit;
	}

	// ------------------------------------------------------------------ use

	/// <summary>
	/// A player pressed use on this. Host only.
	/// </summary>
	protected virtual void OnUsed( Player player ) => SetActive( !Active );

	/// <summary>
	/// Whether pressing use does anything.
	/// </summary>
	protected virtual bool IsUsable => true;

	protected virtual string UseIcon => Active ? "power_settings_new" : "power";

	/// <summary>
	/// Switch on or off. Host only.
	/// </summary>
	public virtual void SetActive( bool active )
	{
		if ( active == Active ) return;
		if ( active ) TurnOn();
		else TurnOff();
	}

	public virtual void TurnOn() => Active = true;
	public virtual void TurnOff() => Active = false;

	bool Component.IPressable.CanPress( Component.IPressable.Event e ) => IsUsable;

	bool Component.IPressable.Press( Component.IPressable.Event e )
	{
		if ( !IsUsable || !e.Source.IsValid() ) return false;
		RequestUse( e.Source.GameObject );
		return true;
	}

	Component.IPressable.Tooltip? Component.IPressable.GetTooltip( Component.IPressable.Event e )
	{
		if ( !IsUsable ) return null;
		return new Component.IPressable.Tooltip( Title, UseIcon, null );
	}

	// Public because scripts can't call a private RPC from an interface method when the object is a subclass
	[Rpc.Host]
	public void RequestUse( GameObject source )
	{
		var player = Player.FindForConnection( Rpc.Caller );
		if ( !player.IsValid() || player.Health < 1f ) return;
		if ( (player.WorldPosition - WorldPosition).Length > 1024f ) return;
		OnUsed( player );
	}

	// ------------------------------------------------------------------ damage

	// Scripts can't implement Component.IDamageable, because OnDamage takes an `in` parameter. A Prop on the
	// same object takes the hits instead and passes them on. It only calls back while its health is above 0.
	const float RelayHealth = 1000000f;

	void AddDamageRelay()
	{
		var prop = GetComponent<Prop>( true );
		if ( !prop.IsValid() )
		{
			prop = AddComponent<Prop>();
			prop.Flags |= ComponentFlags.NotSaved | ComponentFlags.NotNetworked | ComponentFlags.NotCloned;
		}
		prop.Health = RelayHealth;
		prop.OnPropTakeDamage = OnRelayDamage;
	}

	void OnRelayDamage( DamageInfo damage )
	{
		if ( !Networking.IsHost ) return;

		// The relay must never break by itself
		var prop = GetComponent<Prop>( true );
		if ( prop.IsValid() ) prop.Health = RelayHealth;
		TakeDamage( damage.Damage );
	}

	/// <summary>
	/// Lose health. Devices take half of what's dealt. Host only.
	/// </summary>
	public void TakeDamage( float amount )
	{
		if ( _exploded || MaxHealth <= 0f || Health <= 0f ) return;

		amount = MathF.Floor( amount / 2f );
		if ( amount <= 0f ) return;

		Health = MathF.Max( 0f, Health - amount );
		if ( Health <= MaxHealth / 2f ) OnDamaged();
		if ( Health > 0f ) return;

		_exploded = true;
		OnDestroyedByDamage();
	}

	/// <summary>
	/// Below half health. Called for every hit.
	/// </summary>
	protected virtual void OnDamaged() => Damaged = true;

	/// <summary>
	/// Back to full health. Host only.
	/// </summary>
	public virtual void Repair()
	{
		Health = MaxHealth;
		Damaged = false;
	}

	/// <summary>
	/// Out of health.
	/// </summary>
	protected virtual void OnDestroyedByDamage() => Explode( 100f, 256f );

	protected void Explode( float damage, float radius )
	{
		_exploded = true;
		Explosion.Spawn( new ExplosionEvent
		{
			Source = GameObject,
			Position = WorldPosition,
			Rotation = Rotation.Identity,
			Radius = radius,
			Damage = damage,
			ForceScale = 1f
		} );
		GameObject.Destroy();
	}

	// ------------------------------------------------------------------ readout

	/// <summary>
	/// Resources to list when looking at it. By default whatever it stores.
	/// </summary>
	protected virtual List<string> ShownResources => Holder.Stores.Keys.ToList();

	protected virtual string StateText => IsUsable ? (Active ? "On" : "Off") : "";

	public override void UpdateReadout()
	{
		var text = StateText;
		if ( Damaged ) text += (text.Length > 0 ? ", " : "") + "Damaged";
		var resources = DescribeResources( ShownResources );
		if ( text.Length > 0 && resources.Length > 0 ) text += "\n";
		text += resources;
		if ( Readout != text ) Readout = text;
	}

	// ------------------------------------------------------------------ every player

	protected override void OnUpdate()
	{
		UpdateLoop();
		UpdateTint();

		var body = GetComponent<Rigidbody>();
		if ( !body.IsValid() || body.IsProxy || CurrentMass <= 0f ) return;
		if ( MathF.Abs( CurrentMass - _appliedMass ) < 0.5f ) return;
		_appliedMass = CurrentMass;
		body.MassOverride = CurrentMass;
	}

	void UpdateLoop()
	{
		var wanted = LoopSound;
		if ( _loop != null && (_loopName != wanted || !_loop.IsPlaying) )
		{
			_loop.Stop( 0.2f );
			_loop = null;
		}

		if ( wanted == null ) return;
		if ( _loop == null )
		{
			_loop = Sound.Play( wanted, WorldPosition );
			_loopName = wanted;
		}
		if ( _loop != null ) _loop.Position = WorldPosition;
	}

	void UpdateTint()
	{
		var renderer = GetComponent<ModelRenderer>();
		if ( !renderer.IsValid() || MaxHealth <= 0f || Health < 0f ) return;

		// Same steps as the Lua version: darker at a half, a third, a quarter and so on
		var shade = 255f;
		if ( Health <= MaxHealth / 2f ) shade = 200f;
		if ( Health <= MaxHealth / 3f ) shade = 175f;
		if ( Health <= MaxHealth / 4f ) shade = 150f;
		if ( Health <= MaxHealth / 5f ) shade = 125f;
		if ( Health <= MaxHealth / 6f ) shade = 100f;
		if ( Health <= MaxHealth / 7f ) shade = 75f;
		var tint = AliveTint * (shade / 255f);
		tint.a = 1f;

		// Leave a healthy device alone so the colour tool still works
		if ( shade >= 255f && !_tinted ) return;
		_tinted = shade < 255f || AliveTint != Color.White;
		if ( renderer.Tint != tint ) renderer.Tint = tint;
	}

	bool _tinted;

	/// <summary>
	/// The colour at full health.
	/// </summary>
	protected virtual Color AliveTint => Color.White;

	protected override void OnDisabled()
	{
		if ( _loop != null ) _loop.Stop( 0.2f );
		_loop = null;
	}
}

/// <summary>
/// Spins part of a model while its device runs, like windmill blades and pump impellers.
/// </summary>
[Hide]
public sealed class SbRotor : Component
{
	[Property] public Vector3 Axis { get; set; } = Vector3.Up;

	/// <summary>
	/// Degrees per second, from the original animation.
	/// </summary>
	[Property] public float Speed { get; set; } = 360f;

	float _speed;
	float _angle;

	protected override void OnUpdate()
	{
		var device = GetComponentInParent<SbDevice>();
		var target = device.IsValid() && device.Active ? Speed : 0f;
		_speed = MathX.Lerp( _speed, target, Time.Delta * 2f );
		if ( MathF.Abs( _speed ) < 0.5f ) return;
		_angle = (_angle + _speed * Time.Delta) % 360f;
		LocalRotation = Rotation.FromAxis( Axis, _angle );
	}
}
