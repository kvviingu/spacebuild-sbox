//
// The Fold Pad, for short trips. New in this port.
//

/// <summary>
/// A pad that swaps what stands on it with what stands on another pad nearby.
/// </summary>
[Title( "Fold Pad" ), Category( "Spacebuild" ), Icon( "swap_calls" )]
public sealed class SbFoldPad : SbTransporter
{
	/// <summary>
	/// What other pads call this one.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Pad" )] public string PadName { get; set; } = "";

	/// <summary>
	/// Other pads don't see this one.
	/// </summary>
	[Property, Sync, ClientEditable, Group( "Pad" )] public bool Locked { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Folding" )]
	public SignalOutput FoldingOutput { get; set; } = new SignalOutput();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Occupied" )]
	public SignalOutput OccupiedOutput { get; set; } = new SignalOutput();

	/// <summary>
	/// The text on the screen: a name, the energy, five pads, and a line to turn the page.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public string ScreenText { get; set; } = "";

	/// <summary>
	/// The pad it swaps with right now.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public SbFoldPad Target { get; set; }

	/// <summary>
	/// How far a pad reaches.
	/// </summary>
	public const float Reach = 10000f;

	// The leaves stand up, everything swaps, and they lie down again
	const float RaiseTime = 1.2f;
	const float LowerTime = 0.9f;

	// What the leaves close in: half its width, its floor and its height
	const float HalfWidth = 42f;
	const float Floor = 5f;
	const float High = 110f;

	const int Rows = 5;
	const float ScreenWidth = 32f;

	SbPanel _panel;
	SbFoldPad _last;
	bool _pays;
	bool _swapped;
	float _started;
	int _page;
	int _wanted;

	protected override float BaseMass => 150f;
	protected override float BaseHealth => 250f;
	protected override string UseIcon => "swap_calls";
	protected override string StateText => Active ? "Folding" : "Ready";
	protected override List<string> ShownResources => new List<string> { SbRes.Energy };

	public override string DisplayName => string.IsNullOrEmpty( PadName ) ? Title : PadName;

	GameObject Screen => GameObject.Children.FirstOrDefault( x => x.IsValid() && x.Name == "screen" );

	[SignalInput.Bool( Default = true, Id = "Fold" ), Title( "Fold" )]
	public void FoldSignal( bool value )
	{
		if ( value ) TryFold( Wanted() );
	}

	/// <summary>
	/// Which pad Fold goes to: its number on the screen's list, from 1. 0 is the last one used.
	/// </summary>
	[SignalInput.Analog( Id = "Destination" ), Title( "Destination" )]
	public void DestinationSignal( float value ) => _wanted = (int)value;

	public override bool ReceiveSignal( string id, float value )
	{
		switch ( id )
		{
			case "Fold": FoldSignal( value > 0f ); return true;
			case "Destination": DestinationSignal( value ); return true;
		}
		return base.ReceiveSignal( id, value );
	}

	protected override void Setup()
	{
		base.Setup();
		Holder.AddResource( SbRes.Energy, 0f );
		Active = false;
	}

	protected override void OnStart()
	{
		base.OnStart();
		if ( Networking.IsHost ) PadName = FreeName( PadName, Scene.GetAllComponents<SbFoldPad>().Where( x => x != this ).Select( x => x.PadName ).ToList(), "Pad" );
	}

	/// <summary>
	/// Every pad in reach, by name.
	/// </summary>
	public List<SbFoldPad> Destinations() => Scene.GetAllComponents<SbFoldPad>()
		.Where( x => x != this && !x.Locked && (x.WorldPosition - WorldPosition).Length <= Reach ).OrderBy( x => x.DisplayName ).ToList();

	SbFoldPad Wanted()
	{
		var pads = Destinations();
		if ( _wanted >= 1 ) return _wanted <= pads.Count ? pads[_wanted - 1] : null;
		return _last.IsValid() && pads.Contains( _last ) ? _last : pads.FirstOrDefault();
	}

	public float CostTo( SbFoldPad other ) => MathF.Round( (40f + (other.WorldPosition - WorldPosition).Length * 0.02f) * (1f + Loss( 0.15f, 0.4f, 0.8f )) );

	/// <summary>
	/// Start a swap with another pad. Host only.
	/// </summary>
	public bool TryFold( SbFoldPad other )
	{
		if ( Active ) return false;
		if ( !other.IsValid() || other == this || other.Active || other.Locked || (other.WorldPosition - WorldPosition).Length > Reach || Amount( SbRes.Energy ) < CostTo( other ) )
		{
			PlaySound( SbSounds.Refuse );
			return false;
		}
		Consume( SbRes.Energy, CostTo( other ) );
		_last = other;
		Begin( other, true );
		other.Begin( this, false );
		return true;
	}

	void Begin( SbFoldPad other, bool pays )
	{
		Target = other;
		Active = true;
		_pays = pays;
		_swapped = false;
		_started = Time.Now;
		PlaySound( SbSounds.Fold );
	}

	/// <summary>
	/// Use folds to the line of the screen you look at, or to the last pad when you look at the pad itself.
	/// </summary>
	protected override void OnUsed( Player player )
	{
		var eye = player.EyeTransform;
		var line = SbPanel.LineAt( Screen, ScreenWidth, eye.Position, eye.Rotation.Forward );
		if ( line < 0 ) TryFold( Wanted() );
		else Pick( line );
	}

	/// <summary>
	/// Use a line of the screen. Host only.
	/// </summary>
	public void Pick( int line )
	{
		if ( line == 7 )
		{
			_page++;
			PlaySound( SbSounds.Click );
			UpdateReadout();
			return;
		}
		var pads = Destinations();
		var index = _page * Rows + line - 2;
		if ( line < 2 || index >= pads.Count ) return;
		PlaySound( SbSounds.Click );
		TryFold( pads[index] );
	}

	public override void SetActive( bool active ) => FoldSignal( active );

	public override void Think()
	{
		Send( nameof( FoldingOutput ), FoldingOutput, Active );
		Send( nameof( OccupiedOutput ), OccupiedOutput, Loads( this ).Count > 0 );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Active ) return;
		var since = Time.Now - _started;
		if ( since >= RaiseTime && !_swapped )
		{
			_swapped = true;
			if ( _pays && Target.IsValid() && Target.Target == this ) Swap( Target );
		}
		if ( since < RaiseTime + LowerTime ) return;
		Active = false;
		Target = null;
	}

	// ------------------------------------------------------------------ swapping

	Vector3 PadVelocity
	{
		get
		{
			var body = SbShip.BodyOf( GameObject );
			return body.IsValid() && body.MotionEnabled ? body.GetVelocityAtPoint( WorldPosition ) : Vector3.Zero;
		}
	}

	/// <summary>
	/// Whether all of something is between the leaves.
	/// </summary>
	bool Holds( List<Rigidbody> bodies )
	{
		foreach ( var body in bodies )
		{
			var player = SbShip.IsPlayers( body );
			// A player's arms and weapon may stick out
			var corners = player ? new[] { body.WorldPosition, body.WorldPosition + Vector3.Up * 60f } : body.GameObject.GetBounds().Corners.ToArray();
			var slack = player ? 0f : 6f;
			foreach ( var corner in corners )
			{
				var place = WorldRotation.Inverse * (corner - WorldPosition);
				if ( MathF.Abs( place.x ) > HalfWidth + slack || MathF.Abs( place.y ) > HalfWidth + slack || place.z < Floor - 8f || place.z > High + slack ) return false;
			}
		}
		return true;
	}

	/// <summary>
	/// Everything on this pad that can go, in groups that move together. Host only.
	/// </summary>
	List<List<Rigidbody>> Loads( SbFoldPad other )
	{
		var loads = new List<List<Rigidbody>>();
		foreach ( var body in Scene.GetAllComponents<Rigidbody>().ToList() )
		{
			if ( (body.WorldPosition - WorldPosition).Length > 200f || loads.Any( x => x.Contains( body ) ) ) continue;
			// Someone in a seat goes with the seat
			if ( body.GameObject.Parent.IsValid() && !(body.GameObject.Parent is Scene) ) continue;
			var bodies = Group( body );
			if ( bodies == null || bodies.Any( x => x.GetComponentsInChildren<SbFoldPad>( true ).Any( y => y == this || y == other ) ) ) continue;
			if ( Holds( bodies ) ) loads.Add( bodies );
		}
		return loads;
	}

	void Swap( SbFoldPad other )
	{
		if ( Stage >= 3 && Fails( 0.25f ) )
		{
			PlaySound( SbSounds.Spark );
			return;
		}
		var going = Loads( other );
		var coming = other.Loads( this );
		foreach ( var load in going ) Send( load, this, other );
		foreach ( var load in coming ) Send( load, other, this );
	}

	void Send( List<Rigidbody> load, SbFoldPad from, SbFoldPad to )
	{
		var turn = to.WorldRotation * from.WorldRotation.Inverse;
		var leave = from.PadVelocity;
		var arrive = to.PadVelocity;
		foreach ( var body in load )
		{
			var position = to.WorldPosition + turn * (body.WorldPosition - from.WorldPosition);
			var upright = body.GetComponent<Player>( true ).IsValid();
			Move( body.GameObject, position, upright ? body.WorldRotation : turn * body.WorldRotation, turn * (body.Velocity - leave) + arrive, turn * body.AngularVelocity, turn );
		}
	}

	// ------------------------------------------------------------------ every player

	public override void UpdateReadout()
	{
		base.UpdateReadout();
		var pads = Destinations();
		var pages = Math.Max( 1, (pads.Count + Rows - 1) / Rows );
		_page = _page % pages;
		var cell = Amount( SbRes.Energy );
		var lines = new List<string> { DisplayName, "Energy: " + MathF.Round( cell ).ToString( "N0" ) + (pads.Count == 0 ? "   No pads in reach" : "") };
		for ( int i = 0; i < Rows; i++ )
		{
			var index = _page * Rows + i;
			if ( index >= pads.Count )
			{
				lines.Add( " " );
				continue;
			}
			var cost = CostTo( pads[index] );
			var note = pads[index].Active ? "busy" : cost.ToString( "N0" ) + " energy" + (cell < cost ? " (too much)" : "");
			lines.Add( pads[index].DisplayName + "   " + ((pads[index].WorldPosition - WorldPosition).Length * 0.0254f).ToString( "N0" ) + " m   " + note );
		}
		lines.Add( pages > 1 ? "Next page (" + (_page + 1).ToString() + "/" + pages.ToString() + ")" : " " );
		var text = string.Join( "\n", lines );
		if ( ScreenText != text ) ScreenText = text;
	}

	static readonly Color Glow = new Color( 0.15f, 1f, 0.75f );

	readonly List<GameObject> _hinges = new List<GameObject>();
	ModelRenderer _veil;
	PointLight _light;
	bool _shownActive;
	TimeSince _shownSince = 100f;

	GameObject AddPart( string model )
	{
		var go = new GameObject( GameObject, true, "fold" );
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.AddComponent<ModelRenderer>().Model = Model.Load( "spacebuild/models/fold/" + model + ".vmdl" );
		return go;
	}

	static float Ease( float x )
	{
		x = Math.Clamp( x, 0f, 1f );
		return x * x * (3f - 2f * x);
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( _shownActive != Active )
		{
			_shownActive = Active;
			if ( Active ) _shownSince = 0f;
		}
		float since = _shownSince;
		var up = since < RaiseTime ? Ease( since / (RaiseTime * 0.6f) ) : 1f - Ease( (since - RaiseTime) / LowerTime );
		var rise = since < RaiseTime ? Ease( (since - RaiseTime * 0.3f) / (RaiseTime * 0.6f) ) : 1f - Ease( (since - RaiseTime) / (LowerTime * 0.7f) );
		var flash = MathF.Max( 0f, 1f - MathF.Abs( since - RaiseTime ) / 0.2f );

		if ( _hinges.Count == 0 || !_hinges[0].IsValid() )
		{
			_hinges.Clear();
			for ( int i = 0; i < 4; i++ ) _hinges.Add( AddPart( "fold_leaf" ) );
		}
		for ( int i = 0; i < 4; i++ )
		{
			// Each leaf turns on its long side at the pad's edge
			var turn = Rotation.FromYaw( i * 90f );
			_hinges[i].LocalPosition = turn * new Vector3( 43f, 0f, 5.5f );
			_hinges[i].LocalRotation = turn * Rotation.FromAxis( Vector3.Right, -up * 98f );
		}

		if ( rise > 0f && !_veil.IsValid() )
		{
			var go = AddPart( "fold_veil" );
			_veil = go.GetComponent<ModelRenderer>();
			_veil.RenderType = ModelRenderer.ShadowRenderType.Off;
			_light = go.AddComponent<PointLight>();
			_light.Shadows = false;
			_light.Radius = 260f;
		}
		if ( _veil.IsValid() )
		{
			_veil.GameObject.Enabled = rise > 0f;
			_veil.Attributes.Set( "Rise", rise );
			_veil.Attributes.Set( "Flash", flash );
			_light.LightColor = Glow * (rise * 1.5f + flash * 6f);
		}

		var screen = Screen;
		if ( !screen.IsValid() ) return;
		if ( _panel == null ) _panel = new SbPanel();
		_panel.Draw( screen, Vector3.Zero, ScreenWidth, Glow, true, SbPanel.Mark( screen, ScreenWidth, ScreenText ) );
	}
}
