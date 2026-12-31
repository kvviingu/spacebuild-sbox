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
	/// How bad it is: 0 is fine, 1 worn (75% health), 2 damaged (50%) and 3 critical (25%).
	/// Always 0 when <see cref="SbRules.DamageStages"/> is off.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int Stage { get; set; }

	/// <summary>
	/// On fire. It keeps losing health until it's repaired.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool Burning { get; set; }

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

	/// <summary>
	/// How high the looping sound plays. Evaluated by every player.
	/// </summary>
	protected virtual float LoopPitch => 1f;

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
			if ( !body.IsValid() && !SbShip.Of( GameObject ).IsValid() ) return World.WaterLevel( WorldPosition, 32f );
			var bounds = body.IsValid() ? body.GetWorldBounds() : GameObject.GetBounds();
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

	/// <summary>
	/// Something else on this object that use is for, like a chair. A player's use key only presses the first component that
	/// can be, which is this one.
	/// </summary>
	protected virtual Component.IPressable PressInstead => null;

	bool Component.IPressable.CanPress( Component.IPressable.Event e )
	{
		var other = PressInstead;
		return other != null ? other.CanPress( e ) : IsUsable;
	}

	bool Component.IPressable.Press( Component.IPressable.Event e )
	{
		var other = PressInstead;
		if ( other != null ) return other.Press( e );
		if ( !IsUsable || !e.Source.IsValid() ) return false;
		RequestUse( e.Source.GameObject );
		return true;
	}

	Component.IPressable.Tooltip? Component.IPressable.GetTooltip( Component.IPressable.Event e )
	{
		var other = PressInstead;
		if ( other != null ) return other.GetTooltip( e );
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
		TakeDamage( SbShipShield.Guard( GameObject, damage, damage.Damage ) );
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
		UpdateStage();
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
		Burning = false;
		_repairing = false;
		UpdateStage();
	}

	const float RepairSeconds = 5f;

	bool _repairing;
	int _alarm;

	/// <summary>
	/// Whether damage comes in stages. Host only.
	/// </summary>
	protected bool Staged { get; private set; }

	/// <summary>
	/// The server's damage severity.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public float Severity { get; set; } = 1f;

	/// <summary>
	/// Repair it over a few seconds, or at once when damage has no stages. Host only.
	/// </summary>
	public void StartRepair()
	{
		if ( _exploded || Health <= 0f || Health >= MaxHealth ) return;
		UpdateStage();
		if ( Staged ) _repairing = true;
		else Repair();
	}

	/// <summary>
	/// Give back some health. Host only.
	/// </summary>
	public void RepairBy( float amount )
	{
		if ( _exploded || Health <= 0f || Health >= MaxHealth ) return;
		var health = Health + amount;
		if ( health >= MaxHealth )
		{
			Repair();
			return;
		}
		Health = health;
		UpdateStage();
	}

	void UpdateRepair()
	{
		if ( _repairing && Networking.IsHost ) RepairBy( MaxHealth / RepairSeconds * Time.Delta );
	}

	void UpdateStage()
	{
		var rules = Scene.GetAllComponents<SbRules>().FirstOrDefault();
		Staged = !rules.IsValid() || rules.DamageStages;
		Severity = rules.IsValid() ? Math.Clamp( rules.DamageSeverity, 0f, 2f ) : 1f;

		var stage = 0;
		if ( Staged && Severity > 0f && MaxHealth > 0f && Health >= 0f )
		{
			if ( Health <= MaxHealth * 0.25f ) stage = 3;
			else if ( Health <= MaxHealth * 0.5f ) stage = 2;
			else if ( Health <= MaxHealth * 0.75f ) stage = 1;
		}
		if ( Staged ) Damaged = stage >= 2;
		if ( Stage == stage ) return;
		Stage = stage;
		OnStageChanged();
	}

	/// <summary>
	/// The stage went up or down. Host only.
	/// </summary>
	protected virtual void OnStageChanged() { }

	/// <summary>
	/// How much is lost at this stage, from 0 to 1, with the server's severity applied. Give the loss at each stage.
	/// </summary>
	protected float Loss( float worn, float damaged, float critical )
	{
		var loss = Stage == 1 ? worn : Stage == 2 ? damaged : Stage >= 3 ? critical : 0f;
		return Math.Clamp( loss * Severity, 0f, 1f );
	}

	/// <summary>
	/// Round down, but keep the fraction of small amounts, or a small device would make nothing at all.
	/// </summary>
	protected static float RoundLoss( float amount ) => amount < 10f ? amount : MathF.Floor( amount );

	/// <summary>
	/// True this often each second, from 0 to 1, with the server's severity applied.
	/// </summary>
	protected bool Fails( float chance ) => Game.Random.Float( 0f, 1f ) < chance * Severity;

	/// <summary>
	/// Lose a part of its full health, from 0 to 1. Always at least one point. Host only.
	/// </summary>
	protected void Degrade( float share )
	{
		if ( Severity > 0f ) TakeDamage( MathF.Max( 2f, MaxHealth * share * Severity * 2f ) );
	}

	public override void BeforeThink()
	{
		UpdateStage();
		if ( Burning )
		{
			if ( Stage == 0 ) Burning = false;
			else Degrade( 0.02f );
			if ( !IsValid || _exploded ) return;
		}

		// Things you switch on warn you before they go
		_alarm = Stage >= 3 && Active && IsUsable ? _alarm + 1 : 0;
		if ( _alarm % 4 == 1 ) PlaySound( SbSounds.Warning );
	}

	/// <summary>
	/// The stage in words, for the readout.
	/// </summary>
	protected string ConditionText
	{
		get
		{
			if ( Burning ) return "On fire";
			if ( Stage >= 3 ) return "Critical";
			if ( Stage == 2 || Damaged ) return "Damaged";
			return Stage == 1 ? "Worn" : "";
		}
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
		var condition = ConditionText;
		if ( condition.Length > 0 ) text += (text.Length > 0 ? ", " : "") + condition;
		var resources = DescribeResources( ShownResources );
		if ( text.Length > 0 && resources.Length > 0 ) text += "\n";
		text += resources;
		if ( Readout != text ) Readout = text;
	}

	// ------------------------------------------------------------------ every player

	protected override void OnUpdate()
	{
		UpdateRepair();
		UpdateLoop();
		UpdateTint();
		if ( _effects == null ) _effects = new SbDamageEffects();
		_effects.Update( this );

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
		if ( _loop == null ) return;
		_loop.Position = WorldPosition;
		_loop.Pitch = LoopPitch;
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
	SbDamageEffects _effects;

	/// <summary>
	/// The colour at full health.
	/// </summary>
	protected virtual Color AliveTint => Color.White;

	protected override void OnDisabled()
	{
		if ( _loop != null ) _loop.Stop( 0.2f );
		_loop = null;
		if ( _effects != null ) _effects.Clear();
	}
}

/// <summary>
/// Smoke, sparks and fire on a broken device. Every player makes their own.
/// </summary>
public sealed class SbDamageEffects
{
	const float Distance = 4000f;

	GameObject _smoke;
	GameObject _fire;
	int _smokeStage;
	float _nextSpark;
	GameObject _spark;
	SoundHandle _burning;
	float _sparkEnd;

	public void Update( SbDevice device )
	{
		if ( _spark != null && Time.Now > _sparkEnd )
		{
			Remove( _spark );
			_spark = null;
		}

		if ( device.Stage < 2 && !device.Burning )
		{
			Clear();
			return;
		}

		var camera = device.Scene.Camera;
		if ( !camera.IsValid() || (camera.WorldPosition - device.WorldPosition).Length > Distance )
		{
			Clear();
			return;
		}

		var renderer = device.GetComponent<ModelRenderer>();
		if ( !renderer.IsValid() ) return;
		var bounds = renderer.Bounds;
		var top = bounds.Center.WithZ( bounds.Maxs.z );
		var size = Math.Clamp( bounds.Size.Length * 0.35f, 10f, 90f );

		if ( _smokeStage != device.Stage )
		{
			Remove( _smoke );
			_smoke = null;
			_smokeStage = device.Stage;
			if ( _smokeStage >= 2 ) _smoke = Smoke( device, top, size, _smokeStage >= 3 );
		}
		if ( _smoke.IsValid() ) _smoke.WorldPosition = top;

		if ( device.Burning && !_fire.IsValid() ) _fire = Spawn( device, "particles/fire.prefab", top );
		if ( !device.Burning && _fire.IsValid() )
		{
			Remove( _fire );
			_fire = null;
		}
		if ( _fire.IsValid() ) _fire.WorldPosition = top;
		if ( device.Burning )
		{
			if ( _burning == null || !_burning.IsPlaying ) _burning = Sound.Play( SbSounds.Fire, top );
			if ( _burning != null ) _burning.Position = top;
		}
		else StopBurning();

		if ( device.Stage < 3 || Time.Now < _nextSpark ) return;
		var first = _nextSpark <= 0f;
		_nextSpark = Time.Now + Game.Random.Float( 1f, 4f );
		if ( first ) return;
		var spot = bounds.Center + new Vector3( Game.Random.Float( -0.4f, 0.4f ) * bounds.Size.x, Game.Random.Float( -0.4f, 0.4f ) * bounds.Size.y, bounds.Size.z * 0.5f );
		Remove( _spark );
		_spark = Spawn( device, "particles/sparks_light.prefab", spot );
		_sparkEnd = Time.Now + 0.8f;
		SbSounds.Play( SbSounds.Spark, spot );
	}

	public static GameObject Spawn( SbDevice device, string prefab, Vector3 position )
	{
		var source = GameObject.GetPrefab( prefab );
		if ( !source.IsValid() ) return null;
		var go = source.Clone( position );
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		foreach ( var emitter in go.GetComponentsInChildren<ParticleEmitter>( true ) ) emitter.Loop = true;
		return go;
	}

	static GameObject Smoke( SbDevice device, Vector3 position, float size, bool heavy )
	{
		var go = Spawn( device, "particles/smoke.prefab", position );
		if ( !go.IsValid() ) return null;
		var effect = go.GetComponent<ParticleEffect>();
		if ( effect.IsValid() )
		{
			effect.MaxParticles = 60;
			effect.Lifetime = heavy ? 3.5f : 2.5f;
			effect.Scale = size * (heavy ? 1.6f : 0.9f);
			effect.Tint = heavy ? new Color( 0.12f, 0.12f, 0.12f, 0.7f ) : new Color( 0.55f, 0.55f, 0.55f, 0.55f );
		}
		var emitter = go.GetComponent<ParticleSphereEmitter>();
		if ( emitter.IsValid() )
		{
			emitter.Radius = size * 0.3f;
			emitter.Rate = heavy ? 9f : 4f;
		}
		return go;
	}

	static void Remove( GameObject go )
	{
		if ( go.IsValid() ) go.Destroy();
	}

	void StopBurning()
	{
		if ( _burning != null ) _burning.Stop( 0.3f );
		_burning = null;
	}

	public void Clear()
	{
		StopBurning();
		if ( _smoke == null && _fire == null && _spark == null && _smokeStage == 0 ) return;
		Remove( _spark );
		_spark = null;
		Remove( _smoke );
		Remove( _fire );
		_smoke = null;
		_fire = null;
		_smokeStage = 0;
		_nextSpark = 0f;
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
