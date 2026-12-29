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
		EnergyUsage.Emit( this, 0f );
		Production.Emit( this, 0f );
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

	public override void Think()
	{
		if ( Active ) Run();
		if ( !IsValid ) return;
		OnOutput.Emit( this, Active );
		OverdriveOutput.Emit( this, Overdriven );
	}

	/// <summary>
	/// One second of work.
	/// </summary>
	protected virtual void Run() { }
}
