/// <summary>
/// A machine with an overdrive: use it twice within two seconds to push it. Overdrive doubles
/// what it does and slowly breaks it. Every converter in Spacebuild works like this.
/// </summary>
[Hide]
public class SbMachine : SbDevice
{
	[Property, Sync( SyncFlags.FromHost )] public bool Overdriven { get; set; }

	/// <summary>
	/// Run silently.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Machine" )] public bool Mute { get; set; }

	/// <summary>
	/// Scales what goes in and what comes out.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Machine" ), Range( 0.1f, 10f ), Step( 0.1f )] public float Throughput { get; set; } = 1f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnOutput { get; set; } = new SignalOutput();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Overdrive" )]
	public SignalOutput OverdriveOutput { get; set; } = new SignalOutput();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Energy Usage" )]
	public SignalOutput EnergyUsage { get; set; } = new SignalOutput();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Production" )]
	public SignalOutput Production { get; set; } = new SignalOutput();

	float _lastUsed = -10f;

	/// <summary>
	/// 1 in overdrive, otherwise 0. The formulas read better with this.
	/// </summary>
	protected float Extra => Overdriven ? 1f : 0f;

	/// <summary>
	/// Throughput, kept sane.
	/// </summary>
	protected float Rate => Throughput > 0f ? Throughput : 1f;

	protected override string LoopSound => Active && !Mute ? (Overdriven ? SbSounds.Overdrive : SbSounds.Machine) : null;

	protected override string StateText => Active ? (Overdriven ? "Overdrive" : "On") : "Off";

	[SignalInput.Bool( Default = true, Id = "On" ), Title( "On" )]
	public void OnSignal( bool value ) => SetActive( value );

	[SignalInput.Bool( Id = "Overdrive" ), Title( "Overdrive" )]
	public void OverdriveSignal( bool value ) => SetOverdrive( value );

	[SignalInput.Bool( Id = "Mute" ), Title( "Mute" )]
	public void MuteSignal( bool value ) => Mute = value;

	[SignalInput.Analog( Id = "Multiplier" ), Title( "Multiplier" )]
	public void MultiplierSignal( float value ) => Throughput = value > 0f ? value : 1f;

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "On": OnSignal( value > 0f ); return true;
			case "Overdrive": OverdriveSignal( value > 0f ); return true;
			case "Mute": MuteSignal( value > 0f ); return true;
			case "Multiplier": MultiplierSignal( value ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	protected override void OnUsed( Player player )
	{
		if ( !Active )
		{
			_lastUsed = Time.Now;
			TurnOn();
		}
		else if ( Time.Now - _lastUsed < 2f && !Overdriven )
		{
			SetOverdrive( true );
		}
		else
		{
			TurnOff();
		}
	}

	public override void TurnOff()
	{
		Active = false;
		Overdriven = false;
		Send( nameof( EnergyUsage ), EnergyUsage, 0f );
		Send( nameof( Production ), Production, 0f );
	}

	public void SetOverdrive( bool value )
	{
		if ( Active ) Overdriven = value;
	}

	protected override void OnDamaged()
	{
		base.OnDamaged();
		if ( Active && Roll( 1, 10 ) <= 4 ) TurnOff();
	}

	/// <summary>
	/// Overdrive wears it out.
	/// </summary>
	protected void Wear()
	{
		if ( Overdriven ) TakeDamage( Roll( 2, 3 ) );
	}

	/// <summary>
	/// The energy it wants. A worn machine wastes some.
	/// </summary>
	protected float Need( float energy )
	{
		var loss = Loss( 0.15f, 0.15f, 0.15f );
		return loss > 0f ? MathF.Ceiling( energy * (1f + loss) ) : energy;
	}

	/// <summary>
	/// What it actually makes. A damaged machine makes less.
	/// </summary>
	protected float Yield( float amount )
	{
		var loss = Loss( 0f, 0.4f, 0.7f );
		return loss > 0f ? RoundLoss( amount * (1f - loss) ) : amount;
	}

	public override void Think()
	{
		// Critical machines cut out now and then
		if ( Active && Stage >= 3 && Fails( 0.07f ) ) TurnOff();
		if ( Active ) Run();
		if ( !IsValid ) return;
		Send( nameof( OnOutput ), OnOutput, Active );
		Send( nameof( OverdriveOutput ), OverdriveOutput, Overdriven );
	}

	/// <summary>
	/// One second of work.
	/// </summary>
	protected virtual void Run() { }
}
