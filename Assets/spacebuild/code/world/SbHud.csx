/// <summary>
/// The suit display, and the readout for whatever device you're looking at.
/// Drawn straight to the screen, like the original.
/// </summary>
public static class SbHud
{
	static readonly Color Back = new Color( 0.03f, 0.05f, 0.08f, 0.72f );
	static readonly Color Bright = new Color( 0.93f, 0.96f, 1f );
	static readonly Color Dim = new Color( 0.62f, 0.7f, 0.8f );
	static readonly Color Good = new Color( 0.35f, 0.85f, 0.62f );
	static readonly Color Warn = new Color( 0.98f, 0.76f, 0.28f );
	static readonly Color Bad = new Color( 0.96f, 0.36f, 0.3f );
	static readonly Color Cold = new Color( 0.45f, 0.75f, 1f );

	public static void Draw( SbWorld world )
	{
		var camera = world.Scene.Camera;
		var player = Player.FindLocalPlayer();
		if ( !camera.IsValid() || !player.IsValid() || player.Health < 1f || !Hud.IsVisible( HudElement.Vitals ) ) return;

		var scale = Screen.Height / 1080f;
		DrawSuit( camera, world, player, scale );
		DrawReadout( camera, world, player, scale );
	}

	// Scripts can't name the painter's type, so it can't be passed around. Each of these opens its own.
	// What's drawn lands on screen in the order the painters are closed.
	static void DrawRect( CameraComponent camera, Rect rect, Color color, float corner = 0f )
	{
		var hud = camera.BeginHud();
		hud.Fill = color;
		// The painter refuses a rect that was handed in as a parameter, so make it again here
		hud.Rect( new Rect( rect.Left, rect.Top, rect.Width, rect.Height ), corner );
		hud.Dispose();
	}

	/// <summary>
	/// Text with its top left corner at the position, or its top right corner when aligned right.
	/// </summary>
	static void DrawText( CameraComponent camera, string text, float size, Color color, Vector2 position, TextFlag align )
	{
		// Wide enough that nothing wraps
		var width = size * 64f;
		var left = align == TextFlag.RightTop ? position.x - width : position.x;

		var hud = camera.BeginHud();
		hud.TextStyle = new TextStyle( "Roboto", size, color ) { Alignment = align };
		hud.Text( text, new Rect( left, position.y, width, size * 2f ) );
		hud.Dispose();
	}

	static Color Level( float percent )
	{
		if ( percent < 2f ) return Bad;
		return percent < 4f ? Warn : Good;
	}

	static void DrawBar( CameraComponent camera, string name, float value, float left, float top, float scale )
	{
		var percent = value / SbSuit.MaxSupply * 100f;
		var width = 176f * scale;
		DrawText( camera, name, 15f * scale, Dim, new Vector2( left, top ), TextFlag.LeftTop );
		DrawText( camera, MathF.Round( value ).ToString(), 15f * scale, Bright, new Vector2( left + width, top ), TextFlag.RightTop );
		DrawRect( camera, new Rect( left, top + 20f * scale, width, 5f * scale ), Color.White.WithAlpha( 0.12f ) );
		DrawRect( camera, new Rect( left, top + 20f * scale, width * Math.Clamp( percent / 100f, 0.01f, 1f ), 5f * scale ), Level( percent ) );
	}

	static void DrawSuit( CameraComponent camera, SbWorld world, Player player, float scale )
	{
		var suit = world.Scene.GetAllComponents<SbSuit>().FirstOrDefault( x => x.Wearer == player );
		if ( !suit.IsValid() ) return;

		// On a planet you can live on there's nothing to worry about, so stay out of the way
		var hostile = suit.Underwater;
		if ( suit.HasSpace ) hostile = hostile || suit.Oxygen < 5f || suit.Temperature < 283f || suit.Temperature > 308f || suit.Pressure > 1.5f;
		if ( !hostile ) return;

		var width = 200f * scale;
		var height = (suit.HasSpace ? 196f : 48f) * scale;
		var left = Screen.Width - width - 32f * scale;
		var top = Screen.Height * 0.5f - height * 0.5f;
		DrawRect( camera, new Rect( left, top, width, height ), Back, 6f * scale );

		left += 12f * scale;
		top += 10f * scale;
		if ( !suit.HasSpace )
		{
			DrawBar( camera, "Air", suit.Air, left, top, scale );
			return;
		}

		DrawText( camera, suit.Place, 18f * scale, Bright, new Vector2( left, top ), TextFlag.LeftTop );
		top += 26f * scale;

		var temperature = suit.Temperature < 283f ? Cold : suit.Temperature > 308f ? Bad : Good;
		DrawText( camera, MathF.Round( suit.Temperature - 273.15f ).ToString( "N0" ) + " °C", 15f * scale, temperature, new Vector2( left, top ), TextFlag.LeftTop );
		DrawText( camera, "O2 " + suit.Oxygen.ToString( "0" ) + "%", 15f * scale, suit.Oxygen < 5f ? Bad : Good, new Vector2( left + 176f * scale, top ), TextFlag.RightTop );
		top += 20f * scale;
		DrawText( camera, suit.Pressure.ToString( "0.0" ) + " atm", 15f * scale, suit.Pressure > 1.5f ? Bad : Dim, new Vector2( left, top ), TextFlag.LeftTop );
		DrawText( camera, suit.Gravity.ToString( "0.##" ) + " g", 15f * scale, Dim, new Vector2( left + 176f * scale, top ), TextFlag.RightTop );
		top += 28f * scale;

		DrawBar( camera, "Air", suit.Air, left, top, scale );
		DrawBar( camera, "Energy", suit.Energy, left, top + 34f * scale, scale );
		DrawBar( camera, "Coolant", suit.Coolant, left, top + 68f * scale, scale );
	}

	static void DrawReadout( CameraComponent camera, SbWorld world, Player player, float scale )
	{
		var eyes = player.EyeTransform;
		var trace = world.Scene.Trace.Ray( eyes.Position, eyes.Position + eyes.Forward * 384f )
			.IgnoreGameObjectHierarchy( player.GameObject.Root ).WithoutTags( "water", "trigger" ).Run();
		if ( !trace.Hit || !trace.GameObject.IsValid() ) return;

		var part = trace.GameObject.GetComponentInParent<SbPart>();
		if ( !part.IsValid() ) return;

		var text = part.Readout;
		var device = part as SbDevice;
		if ( device != null && device.MaxHealth > 0f && device.Health < device.MaxHealth )
			text = "Health: " + MathF.Ceiling( device.Health / device.MaxHealth * 100f ).ToString( "0" ) + "%" + (text.Length > 0 ? "\n" + text : "");
		var lines = text.Split( '\n' );
		var height = (34f + lines.Length * 20f) * scale;
		var width = 270f * scale;
		var left = Screen.Width * 0.5f + 48f * scale;
		var top = Screen.Height * 0.5f - height * 0.5f;
		DrawRect( camera, new Rect( left, top, width, height ), Back, 6f * scale );
		DrawText( camera, part.DisplayName, 17f * scale, Bright, new Vector2( left + 10f * scale, top + 7f * scale ), TextFlag.LeftTop );
		for ( int i = 0; i < lines.Length; i++ )
			DrawText( camera, lines[i], 14f * scale, Dim, new Vector2( left + 10f * scale, top + (30f + i * 20f) * scale ), TextFlag.LeftTop );
	}
}
