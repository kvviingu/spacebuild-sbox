//
// The tools for building ships from SBEP's parts: the Part Assembler and the door tool.
//

/// <summary>
/// Snaps ship parts together at their openings, and welds them. Ported from sbep_part_assembler by Tingle1337.
/// </summary>
[Title( "Part Assembler" ), Icon( "🧩" ), ClassName( "sb_assembler" ), Group( "Spacebuild" )]
public sealed class SbAssemblerTool : ToolMode
{
	const float Reach = 4000f;

	[Property, Title( "Weld" )] public bool Weld { get; set; } = true;
	[Property, Title( "No Collide" )] public bool NoCollide { get; set; } = true;

	/// <summary>
	/// Hold both parts still, so the ship stays put while you build it.
	/// </summary>
	[Property, Title( "Freeze" )] public bool Freeze { get; set; } = true;

	/// <summary>
	/// Turn a lift shaft around its axis, in quarter turns.
	/// </summary>
	[Property, Title( "Turn Lift Shafts" ), Range( 0f, 270f ), Step( 90f )] public float Turn { get; set; } = 0f;

	readonly List<GameObject> _shown = new List<GameObject>();
	readonly List<GameObject> _near = new List<GameObject>();
	GameObject _aimed;
	GameObject _first;
	int _firstPoint;
	GameObject _over;
	int _overPoint;
	float _nextSearch;

	public override string Description => "Snap ship parts together at their openings";

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => _first.IsValid() ? "Attach it here" : "Pick the opening of the part to move", OnPick );
		RegisterAction( ToolInput.Secondary, () => _aimed.IsValid() && _shown.Contains( _aimed ) ? "Hide this part's openings" : "Keep showing this part's openings", OnShow );
		RegisterAction( ToolInput.Reload, () => _first.IsValid() ? "Cancel" : "Hide all openings", OnReload );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		_first = null;
		_over = null;
		_shown.Clear();
		_near.Clear();
	}

	public override void OnControl()
	{
		_shown.RemoveAll( x => !x.IsValid() );
		if ( !_first.IsValid() ) _first = null;

		var hit = TraceSelect();
		_aimed = hit.IsValid() && SbPartPoints.For( hit.GameObject ) != null ? hit.GameObject.Root : null;
		if ( Time.Now >= _nextSearch || Time.Now < _nextSearch - 1f ) FindNear();
		FindPoint();
		IsValidState = _over.IsValid();

		base.OnControl();
		if ( _first.IsValid() && _over.IsValid() ) DrawPreview();
		DrawPoints();
	}

	/// <summary>
	/// While attaching, every part around shows the openings that fit.
	/// </summary>
	void FindNear()
	{
		_nextSearch = Time.Now + 0.25f;
		_near.Clear();
		if ( !_first.IsValid() ) return;
		foreach ( var renderer in Scene.GetAllComponents<ModelRenderer>() )
		{
			if ( renderer.GameObject.Parent != Scene || SbPartPoints.For( renderer.Model ) == null ) continue;
			if ( (renderer.WorldPosition - Player.EyeTransform.Position).Length < Reach ) _near.Add( renderer.GameObject );
		}
	}

	/// <summary>
	/// The openings to draw and pick from.
	/// </summary>
	List<GameObject> Visible()
	{
		var parts = new List<GameObject>( _shown );
		if ( _aimed.IsValid() && !parts.Contains( _aimed ) ) parts.Add( _aimed );
		if ( _first.IsValid() && !parts.Contains( _first ) ) parts.Add( _first );
		foreach ( var part in _near ) if ( part.IsValid() && !parts.Contains( part ) ) parts.Add( part );
		return parts;
	}

	/// <summary>
	/// Whether you can click this one now.
	/// </summary>
	bool CanPick( GameObject part, SbPartPoint point )
	{
		if ( !_first.IsValid() ) return true;
		return part != _first && point.Shape == SbPartPoints.For( _first )[_firstPoint].Shape;
	}

	void FindPoint()
	{
		_over = null;
		var ray = Player.EyeTransform.ForwardRay;
		var best = Reach;
		foreach ( var part in Visible() )
		{
			var points = SbPartPoints.For( part );
			if ( points == null ) continue;
			for ( var i = 0; i < points.Count; i++ )
			{
				if ( !CanPick( part, points[i] ) ) continue;
				var offset = part.WorldTransform.PointToWorld( points[i].Position ) - ray.Position;
				var along = Vector3.Dot( offset, ray.Forward );
				if ( along <= 0f || along >= best ) continue;
				var size = SizeOf( points[i].Shape );
				if ( (offset - ray.Forward * along).Length > size.Length * 0.5f ) continue;
				best = along;
				_over = part;
				_overPoint = i;
			}
		}
	}

	void OnPick()
	{
		if ( !_over.IsValid() ) return;
		if ( !_first.IsValid() )
		{
			_first = _over;
			_firstPoint = _overPoint;
			_nextSearch = 0f;
			return;
		}

		RequestAttach( _first, _firstPoint, _over, _overPoint, Turn, Weld, NoCollide, Freeze );
		var hit = TraceSelect();
		if ( hit.IsValid() ) ShootEffects( hit );
		_first = null;
		_nextSearch = 0f;
	}

	void OnShow()
	{
		if ( !_aimed.IsValid() ) return;
		if ( !_shown.Remove( _aimed ) ) _shown.Add( _aimed );
	}

	void OnReload()
	{
		if ( !_first.IsValid() ) _shown.Clear();
		_first = null;
		_nextSearch = 0f;
	}

	// ------------------------------------------------------------------ snapping

	/// <summary>
	/// Where a part has to be for its opening to face another one. The original left the roll of the other opening out,
	/// which put parts with an upside-down one the wrong way up.
	/// </summary>
	public static Transform Snap( SbPartPoint moving, SbPartPoint still, Transform stillPart, float turn )
	{
		var at = still.World( stillPart );
		// Openings in floors and ceilings tip over, so that the parts keep facing the same way
		var tips = still.IsLift || (still.IsVertical && moving.IsVertical);
		var facing = at.Rotation * (tips ? Rotation.FromPitch( 180f ) : Rotation.FromYaw( 180f ));
		if ( still.IsLift ) facing *= Rotation.FromRoll( MathF.Round( turn / 90f ) * 90f );
		var rotation = facing * moving.Rotation.Inverse;
		return new Transform( at.Position - rotation * moving.Position, rotation );
	}

	void DrawPreview()
	{
		var from = SbPartPoints.For( _first );
		var to = SbPartPoints.For( _over );
		if ( from == null || to == null ) return;

		var target = Snap( from[_firstPoint], to[_overPoint], _over.WorldTransform, Turn );
		var linked = new LinkedGameObjectBuilder();
		linked.AddConnected( _first );
		if ( linked.Objects.Contains( _over ) ) return;
		foreach ( var part in linked.Objects )
			DebugOverlay.GameObject( part, transform: target.ToWorld( _first.WorldTransform.ToLocal( part.WorldTransform ) ), color: Color.White.WithAlpha( 0.4f ) );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestAttach( GameObject moving, int movingPoint, GameObject still, int stillPoint, float turn, bool weld, bool noCollide, bool freeze )
	{
		if ( !moving.IsValid() || !still.IsValid() ) return;
		moving = moving.Root;
		still = still.Root;
		if ( moving == still || !CanTarget( moving ) || !CanTarget( still ) ) return;

		var from = SbPartPoints.For( moving );
		var to = SbPartPoints.For( still );
		if ( from == null || to == null || movingPoint < 0 || stillPoint < 0 || movingPoint >= from.Count || stillPoint >= to.Count ) return;
		if ( from[movingPoint].Shape != to[stillPoint].Shape ) return;
		if ( (still.WorldPosition - Player.WorldPosition).Length > Reach * 2f ) return;

		var linked = new LinkedGameObjectBuilder();
		linked.AddConnected( moving );
		var target = Snap( from[movingPoint], to[stillPoint], still.WorldTransform, turn );
		var joined = linked.Objects.Contains( still );
		if ( joined )
		{
			// Closing a loop: both are in the same ship already, so they can only be welded where they are
			var opening = moving.WorldTransform.PointToWorld( from[movingPoint].Position );
			if ( (opening - to[stillPoint].World( still.WorldTransform ).Position).Length > 4f )
			{
				SbToolHelpers.Tell( Player, "These parts are in the same ship already, and those openings don't meet.", true );
				return;
			}
		}
		foreach ( var part in linked.Objects )
		{
			if ( CanTarget( part ) ) continue;
			SbToolHelpers.Tell( Player, "Someone else's part is attached to that one.", true );
			return;
		}
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		// This also remembers where everything was, for undo
		var marker = new GameObject( moving, false, weld ? "weld" : "assembly" );
		marker.Tags.Add( "constraint" );
		marker.WorldPosition = to[stillPoint].World( still.WorldTransform ).Position;
		var assembly = marker.AddComponent<SbAssembly>();
		if ( !joined )
		{
			var before = moving.WorldTransform;
			foreach ( var part in linked.Objects )
			{
				assembly.Remember( part );
				Place( part, target.ToWorld( before.ToLocal( part.WorldTransform ) ) );
			}
			marker.WorldPosition = to[stillPoint].World( still.WorldTransform ).Position;
		}
		if ( freeze )
		{
			assembly.Hold( moving );
			assembly.Hold( still );
		}

		GameObject other = null;
		if ( weld )
		{
			other = new GameObject( still, false, "weld" );
			other.Tags.Add( "constraint" );
			other.WorldPosition = marker.WorldPosition;
			assembly.Other = other;
			var joint = marker.AddComponent<FixedJoint>();
			joint.Attachment = Joint.AttachmentMode.Auto;
			joint.Body = other;
			joint.EnableCollision = !noCollide;
			joint.LinearFrequency = 0f;
			joint.AngularFrequency = 0f;
		}
		else if ( noCollide )
		{
			marker.AddComponent<PhysicsFilter>().Body = still;
		}

		SetOwner( marker, other );
		if ( other.IsValid() )
		{
			other.NetworkSpawn();
			other.Enabled = true;
		}
		marker.NetworkSpawn();
		marker.Enabled = true;

		AddUndoObject( marker, "Part Assembly" );
		Track( marker, other );
		CheckContraptionStats( moving );
		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>
	/// Put something somewhere at once, without it flying there or keeping its speed. Host only.
	/// </summary>
	public static void Place( GameObject target, Transform transform )
	{
		target.WorldTransform = transform.WithScale( target.WorldScale );
		target.Network.ClearInterpolation();
		var body = target.GetComponent<Rigidbody>( true );
		if ( !body.IsValid() || !body.MotionEnabled ) return;
		body.Velocity = Vector3.Zero;
		body.AngularVelocity = Vector3.Zero;
	}

	// ------------------------------------------------------------------ drawing

	/// <summary>
	/// The size of an opening's marker. Wide and tall ones look it, as in SBEP.
	/// </summary>
	static Vector2 SizeOf( string shape )
	{
		if ( shape == "SWDH" || shape == "LRC5" || shape == "LRC6" ) return new Vector2( 21f, 30f );
		if ( shape == "DWSH" ) return new Vector2( 42f, 15f );
		if ( shape == "SWSH" || shape == "DWDH" || shape == "INSR" || shape.StartsWith( "LRC" ) ) return new Vector2( 42f, 30f );
		return new Vector2( 35f, 35f );
	}

	static Color ColourOf( string shape )
	{
		if ( shape == "SWSH" ) return new Color( 0.2f, 0.5f, 1f );
		if ( shape == "SWDH" ) return new Color( 0.2f, 0.8f, 0.3f );
		if ( shape == "DWSH" ) return new Color( 0.95f, 0.25f, 0.2f );
		if ( shape == "DWDH" ) return new Color( 0.95f, 0.8f, 0.15f );
		if ( shape == "MBSH" ) return new Color( 0.95f, 0.5f, 0.1f );
		if ( shape == "ESML" || shape == "ELRG" ) return new Color( 0.7f, 0.35f, 0.95f );
		if ( shape.StartsWith( "LRC" ) ) return new Color( 0.15f, 0.8f, 0.8f );
		if ( shape.StartsWith( "MOD" ) ) return new Color( 0.75f, 0.75f, 0.75f );
		return new Color( 0.9f, 0.45f, 0.7f );
	}

	static string NameOf( string shape )
	{
		if ( shape == "SWSH" ) return "1x1";
		if ( shape == "SWDH" ) return "1x2";
		if ( shape == "DWSH" ) return "2x1";
		if ( shape == "DWDH" ) return "2x2";
		if ( shape == "MBSH" ) return "MB";
		if ( shape == "INSR" ) return "IN";
		if ( shape == "ESML" ) return "Lift S";
		if ( shape == "ELRG" ) return "Lift L";
		if ( shape.StartsWith( "MOD" ) ) return shape.EndsWith( "e" ) ? "Lift " + shape.Substring( 3, 3 ) : shape.Substring( 3 );
		return shape;
	}

	// Scripts can't name the painter's type, so this can't be done in DrawHud. See SbHud.
	void DrawPoints()
	{
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;
		foreach ( var part in Visible() )
		{
			var points = SbPartPoints.For( part );
			if ( points == null ) continue;
			for ( var i = 0; i < points.Count; i++ )
			{
				var picked = part == _first && i == _firstPoint;
				if ( picked || CanPick( part, points[i] ) ) DrawPoint( camera, part, points[i], picked, part == _over && i == _overPoint );
			}
		}
	}

	static void DrawPoint( CameraComponent camera, GameObject part, SbPartPoint point, bool picked, bool over )
	{
		var world = part.WorldTransform.PointToWorld( point.Position );
		var eye = camera.WorldTransform;
		if ( Vector3.Dot( world - eye.Position, eye.Rotation.Forward ) < 8f ) return;

		var screen = camera.ScreenRect.Size;
		var middle = camera.PointToScreenNormal( world ) * screen;
		var edge = camera.PointToScreenNormal( world + eye.Rotation.Up * 10f ) * screen;
		var size = SizeOf( point.Shape ) * MathF.Max( (edge - middle).Length / 10f, 0.4f );
		var colour = ColourOf( point.Shape );

		var hud = camera.BeginHud();
		hud.Fill = picked ? Color.White.WithAlpha( 0.85f ) : colour.WithAlpha( over ? 0.9f : 0.45f );
		hud.Stroke = Stroke.Solid( over || picked ? Color.White : colour, over || picked ? 3f : 1.5f );
		hud.Rect( new Rect( middle.x - size.x * 0.5f, middle.y - size.y * 0.5f, size.x, size.y ), 3f );
		if ( size.y >= 14f )
		{
			hud.TextStyle = new TextStyle( "Roboto", Math.Clamp( size.y * 0.4f, 9f, 40f ), picked ? Color.Black : Color.White ) { Alignment = TextFlag.Center };
			hud.Text( NameOf( point.Shape ), new Rect( middle.x - 200f, middle.y - size.y * 0.5f, 400f, size.y ) );
		}
		hud.Dispose();
	}
}

/// <summary>
/// Two ship parts put together by the Part Assembler. It holds the weld, and undoing it puts the part back.
/// </summary>
[Hide]
public sealed class SbAssembly : Component, Global.IUndoEvents
{
	/// <summary>
	/// The other end of the weld. Both go together.
	/// </summary>
	[Property] public GameObject Other { get; set; }

	readonly List<GameObject> _moved = new List<GameObject>();
	readonly List<Transform> _places = new List<Transform>();
	readonly List<Rigidbody> _held = new List<Rigidbody>();
	bool _welded;

	/// <summary>
	/// Undo puts this back where it is now. Host only.
	/// </summary>
	public void Remember( GameObject part )
	{
		_moved.Add( part );
		_places.Add( part.WorldTransform );
	}

	/// <summary>
	/// Freeze a part until undone. Host only.
	/// </summary>
	public void Hold( GameObject part )
	{
		var body = part.GetComponent<Rigidbody>( true );
		if ( !body.IsValid() || !body.MotionEnabled ) return;
		body.MotionEnabled = false;
		_held.Add( body );
	}

	void Global.IUndoEvents.OnUndone( UndoEvent e )
	{
		if ( !Networking.IsHost || !e.Objects.Contains( GameObject ) ) return;

		// The weld goes first, or it pulls the other part along
		foreach ( var joint in GetComponents<Joint>( true ).ToList() ) joint.Destroy();
		for ( var i = 0; i < _moved.Count; i++ )
			if ( _moved[i].IsValid() ) SbAssemblerTool.Place( _moved[i], _places[i] );
		foreach ( var body in _held )
			if ( body.IsValid() ) body.MotionEnabled = true;
		_moved.Clear();
		_held.Clear();
	}

	protected override void OnUpdate()
	{
		if ( Other.IsValid() ) _welded = true;
		else if ( _welded && Networking.IsHost ) GameObject.Destroy();
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Other.IsValid() ) Other.Destroy();
	}
}

/// <summary>
/// Puts working doors in SBEP's door frames, ship parts and lift sections. Ported from the sbep_door tool by Hysteria.
/// </summary>
[Title( "Ship Doors" ), Icon( "🚪" ), ClassName( "sb_door" ), Group( "Spacebuild" )]
public sealed class SbDoorTool : ToolMode
{
	SbDoor _door;

	public override string Description => "Put working doors in ship parts";

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => _door.IsValid() ? "Lock or unlock" : "Add doors", OnAdd );
		RegisterAction( ToolInput.Secondary, () => "Change the door's model", OnStyle );
		RegisterAction( ToolInput.Reload, () => "Remove the doors", OnRemove );
	}

	public override void OnControl()
	{
		var hit = TraceSelect();
		_door = hit.IsValid() ? hit.GameObject.Root.GetComponent<SbDoor>( true ) : null;
		IsValidState = _door.IsValid() || (hit.IsValid() && SbDoorFrames.For( hit.GameObject ) != null);
		base.OnControl();
	}

	void OnAdd()
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() || hit.IsWorld || hit.IsPlayer ) return;
		if ( SbDoorFrames.For( hit.GameObject ) == null )
		{
			SbToolHelpers.TellMe( "No doors fit in that. Use it on SBEP door panels, door hulls and lift sections." );
			return;
		}
		RequestAdd( hit.GameObject );
		ShootEffects( hit );
	}

	void OnStyle()
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() || !_door.IsValid() ) return;
		RequestStyle( _door.GameObject, _door.IndexOf( hit.GameObject ) );
		ShootEffects( hit );
	}

	void OnRemove()
	{
		var hit = TraceSelect();
		if ( !hit.IsValid() || !_door.IsValid() ) return;
		RequestRemove( _door.GameObject );
		ShootEffects( hit );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestAdd( GameObject target )
	{
		if ( !target.IsValid() || !CanTarget( target ) || SbDoorFrames.For( target ) == null ) return;
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var root = target.Root;
		var door = root.GetComponent<SbDoor>( true );
		if ( door.IsValid() )
		{
			var locking = door.LockedDoors == 0;
			door.SetLocked( (1 << door.Count) - 1, locking );
			SbToolHelpers.Tell( Player, locking ? "Locked" : "Unlocked", false );
		}
		else
		{
			root.AddComponent<SbDoor>();
			root.Network.Refresh();
		}
		FirePostToolAction( ToolInput.Primary );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestStyle( GameObject target, int index )
	{
		if ( !target.IsValid() || !CanTarget( target ) ) return;
		var door = target.Root.GetComponent<SbDoor>( true );
		if ( !door.IsValid() || !FireToolAction( ToolInput.Secondary ) ) return;
		door.NextStyle( index );
		FirePostToolAction( ToolInput.Secondary );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestRemove( GameObject target )
	{
		if ( !target.IsValid() || !CanTarget( target ) ) return;
		var door = target.Root.GetComponent<SbDoor>( true );
		if ( !door.IsValid() || !FireToolAction( ToolInput.Reload ) ) return;
		door.Destroy();
		target.Root.Network.Refresh();
		FirePostToolAction( ToolInput.Reload );
	}
}
