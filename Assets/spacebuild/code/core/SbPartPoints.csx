/// <summary>
/// One place where a ship part joins another.
/// </summary>
public sealed class SbPartPoint
{
	/// <summary>
	/// The shape of the opening. Only equal shapes join.
	/// </summary>
	public string Shape;

	/// <summary>
	/// The middle of the opening.
	/// </summary>
	public Vector3 Position;

	/// <summary>
	/// Forward looks out of the part.
	/// </summary>
	public Rotation Rotation;

	/// <summary>
	/// Openings in a floor or ceiling.
	/// </summary>
	public bool IsVertical => MathF.Abs( Rotation.Forward.z ) > 0.9f;

	/// <summary>
	/// Lift shafts, which can be turned.
	/// </summary>
	public bool IsLift => Shape == "ESML" || Shape == "ELRG" || Shape == "MOD1x1e" || Shape == "MOD3x2e";

	public Transform World( Transform part ) => new Transform( part.PointToWorld( Position ), part.Rotation * Rotation );
}

/// <summary>
/// Where SBEP's ship parts join, for the Part Assembler. The table is SBEP's autorun/sbep_part_data.lua by Tingle1337,
/// see licenses/SBEP.md. Some points were moved by up to an inch, onto the face of a model that stops short of its point.
/// </summary>
public static class SbPartPoints
{
	const string Folder = "models/sbep/";

	static readonly Dictionary<string, List<SbPartPoint>> ByModel = new Dictionary<string, List<SbPartPoint>>();

	/// <summary>
	/// The points of a model, or null when it isn't a ship part.
	/// </summary>
	public static List<SbPartPoint> For( Model model )
	{
		if ( model == null ) return null;
		if ( ByModel.Count == 0 ) Read();
		List<SbPartPoint> points;
		return ByModel.TryGetValue( KeyOf( model ), out points ) ? points : null;
	}

	/// <summary>
	/// A model's path inside the SBEP folder, without the extension. Empty when it isn't from SBEP.
	/// </summary>
	public static string KeyOf( Model model )
	{
		var path = model != null ? model.ResourcePath : null;
		if ( string.IsNullOrEmpty( path ) ) return "";
		path = path.ToLowerInvariant();
		var start = path.IndexOf( Folder );
		if ( start < 0 ) return "";
		path = path.Substring( start + Folder.Length );
		var dot = path.LastIndexOf( '.' );
		return dot < 0 ? path : path.Substring( 0, dot );
	}

	/// <summary>
	/// What a ship part or door frame looks like: its own renderer, not one of a door in it.
	/// </summary>
	public static ModelRenderer RendererOf( GameObject target ) => target.IsValid() ? SbShip.PartOf( target ).GetComponent<ModelRenderer>( true ) : null;

	public static List<SbPartPoint> For( GameObject target )
	{
		var renderer = RendererOf( target );
		return renderer.IsValid() ? For( renderer.Model ) : null;
	}

	static void Read()
	{
		foreach ( var line in Table.Split( '\n' ) )
		{
			var fields = line.Trim().Split( '|' );
			if ( fields.Length < 2 ) continue;
			var points = new List<SbPartPoint>();
			for ( var i = 1; i < fields.Length; i++ )
			{
				var pair = fields[i].Split( ' ' );
				var n = Numbers( pair[1], 6 );
				points.Add( new SbPartPoint { Shape = pair[0], Position = new Vector3( n[0], n[1], n[2] ), Rotation = Rotation.From( n[3], n[4], n[5] ) } );
			}
			ByModel[fields[0]] = points;
		}
	}

	/// <summary>
	/// Read comma separated numbers. Missing ones are 0.
	/// </summary>
	public static float[] Numbers( string text, int count )
	{
		var numbers = new float[count];
		var fields = text.Split( ',' );
		for ( var i = 0; i < fields.Length && i < count; i++ )
			float.TryParse( fields[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out numbers[i] );
		return numbers;
	}

	// model|shape x,y,z,pitch,yaw,roll|...
	const string Table = @"
cerus/modbridge/core/bridgeg-211|MOD1x1 -150,0,0,0,180
cerus/modbridge/core/c-111|MOD1x1 0,-75,0,0,-90|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/c-131l|MOD1x1 225,0,0|MOD3x1 0,75,0,0,90
cerus/modbridge/core/c-131r|MOD1x1 -225,0,0,0,180|MOD3x1 0,75,0,0,90
cerus/modbridge/core/c-221|MOD2x1 0,150,0,0,90|MOD2x1 -150,0,0,0,180
cerus/modbridge/core/c-331|MOD3x1 0,-225,0,0,-90|MOD3x1 -225,0,0,0,180
cerus/modbridge/core/c-332|MOD3x2 0,-225,75,0,-90|MOD3x2 -225,0,75,0,180
cerus/modbridge/core/cv-11-21|MOD1x1 -75,0,0,0,180|MOD2x1 75,0,0
cerus/modbridge/core/cv-11-31|MOD3x1 0,-75,0,0,-90|MOD1x1 0,75,0,0,90
cerus/modbridge/core/cv-21-31|MOD2x1 -75,0,0,0,180|MOD3x1 75,0,0
cerus/modbridge/core/cv-mb-smb|SWSH 75,0,-9.9|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/cvw-11-31|MOD3x1 -225,0,0,0,180|MOD1x1 225,0,0
cerus/modbridge/core/g-111wd|MOD1x1 0,0,0,0,90
cerus/modbridge/core/g-211s|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/g-221s|MOD2x1 -75,0,0,0,180
cerus/modbridge/core/g-221|MOD2x1 150,0,0
cerus/modbridge/core/g-231r|MOD3x1 -150,0,0,0,180
cerus/modbridge/core/g-231s|MOD3x1 -75,0,0,0,180
cerus/modbridge/core/g-231w|MOD3x1 150,0,0
cerus/modbridge/core/prefab/crew_331|MOD1x1 225,0,0|MOD1x1 -225,0,0,0,180
cerus/modbridge/core/r-312|MOD1x1 225,0,-75|MOD1x1 -225,0,75,0,180
cerus/modbridge/core/rs-312|MOD1x1 225,0,0|MOD1x1 -225,0,150,0,180
cerus/modbridge/core/rs-322|MOD2x1 225,0,0|MOD2x1 -225,0,150,0,180
cerus/modbridge/core/rs-332|MOD3x1 225,0,0|MOD3x1 -225,0,150,0,180
cerus/modbridge/core/rso-312|MOD1x1 225,0,0|MOD1x1 -225,0,0,0,180|MOD1x1 -225,0,150,0,180
cerus/modbridge/core/rso-322|MOD2x1 225,0,0|MOD2x1 -225,0,0,0,180|MOD2x1 -225,0,150,0,180
cerus/modbridge/core/rso-332f|MOD3x1 225,0,150|MOD3x1 -225,0,0,0,180|MOD3x1 -225,0,150,0,180|MOD3x2 -225,0,75,0,180
cerus/modbridge/core/rso-332|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD3x1 -225,0,150,0,180|MOD3x2 -225,0,75,0,180
cerus/modbridge/core/rst-312|MOD1x1 225,0,0|MOD1x1 -225,0,0,0,180|MOD1x1 -225,0,150,0,180
cerus/modbridge/core/rst-322l|MOD2x1 225,0,0|MOD2x1 -225,0,0,0,180|MOD2x1 -225,0,150,0,180|MOD1x1 -225,75,0,0,180
cerus/modbridge/core/rst-322r|MOD2x1 225,0,0|MOD2x1 -225,0,0,0,180|MOD2x1 -225,0,150,0,180|MOD1x1 -225,-75,0,0,180
cerus/modbridge/core/rst-332cf|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD3x1 -225,0,-150,0,180|MOD1x1 -225,-150,-150,0,180|MOD1x1 -225,150,-150,0,180
cerus/modbridge/core/rst-332c|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD3x1 -225,0,150,0,180|MOD1x1 -225,-150,0,0,180|MOD1x1 -225,150,0,0,180
cerus/modbridge/core/rst-332f|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD3x1 -225,0,-150,0,180
cerus/modbridge/core/rst-332|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD3x1 -225,0,150,0,180
cerus/modbridge/core/s-111g|MOD1x1 75,0,0|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/s-111|MOD1x1 75,0,0|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/s-121|MOD2x1 75,0,0|MOD2x1 -75,0,0,0,180
cerus/modbridge/core/s-131|MOD3x1 75,0,0|MOD3x1 -75,0,0,0,180
cerus/modbridge/core/s-211|MOD1x1 225,0,0|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/s-221g|MOD2x1 150,0,0|MOD2x1 -150,0,0,0,180
cerus/modbridge/core/s-221|MOD2x1 150,0,0|MOD2x1 -150,0,0,0,180
cerus/modbridge/core/s-231|MOD3x1 75,0,0|MOD3x1 -225,0,0,0,180
cerus/modbridge/core/s-311|MOD1x1 225,0,0|MOD1x1 -225,0,0,0,180
cerus/modbridge/core/s-321|MOD2x1 300,0,0|MOD2x1 -150,0,0,0,180
cerus/modbridge/core/s-331eb|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD1x1e 0,0,75,-90
cerus/modbridge/core/s-331em|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD1x1e 0,0,-75,90|MOD1x1e 0,0,75,-90
cerus/modbridge/core/s-331et|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD1x1e 0,0,-75,90
cerus/modbridge/core/s-331g|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180
cerus/modbridge/core/s-331|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180
cerus/modbridge/core/s-332ep|MOD3x1 -224,0,74.25,0,180|MOD3x1 224,0,74.25|MOD3x1 -224,0,-74.25,0,180|MOD3x1 224,0,-74.25
cerus/modbridge/core/s-332|MOD3x2 225,0,75|MOD3x2 -225,0,75,0,180
cerus/modbridge/core/sc-111g|MOD1x1 75,0,0
cerus/modbridge/core/sc-111|MOD1x1 75,0,0
cerus/modbridge/core/sc-121|MOD2x1 75,0,0
cerus/modbridge/core/sc-131g2|MOD3x1 75,0,0
cerus/modbridge/core/sc-131g3|MOD3x1 75,0,0
cerus/modbridge/core/sc-131g|MOD3x1 75,0,0
cerus/modbridge/core/sc-131|MOD3x1 75,0,0
cerus/modbridge/core/sc-332|MOD3x2 -225,0,75,0,180
cerus/modbridge/core/spartan/c-111|MOD1x1 0,-75,0,0,-90|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/spartan/c-221|MOD2x1 0,150,0,0,90|MOD2x1 -150,0,0,0,180
cerus/modbridge/core/spartan/cv-11-31|MOD3x1 0,-75,0,0,-90|MOD1x1 0,75,0,0,90
cerus/modbridge/core/spartan/s-111|MOD1x1 75,0,0|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/spartan/s-121|MOD2x1 75,0,0|MOD2x1 -75,0,0,0,180
cerus/modbridge/core/spartan/s-131|MOD3x1 75,0,0|MOD3x1 -75,0,0,0,180
cerus/modbridge/core/spartan/s-211|MOD1x1 225,0,0|MOD1x1 -75,0,0,0,180
cerus/modbridge/core/spartan/s-221|MOD2x1 150,0,0|MOD2x1 -150,0,0,0,180
cerus/modbridge/core/spartan/s-231|MOD3x1 75,0,0|MOD3x1 -225,0,0,0,180
cerus/modbridge/core/spartan/s-311|MOD1x1 225,0,0|MOD1x1 -225,0,0,0,180
cerus/modbridge/core/spartan/s-321|MOD2x1 300,0,0|MOD2x1 -150,0,0,0,180
cerus/modbridge/core/spartan/s-331|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180
cerus/modbridge/core/t-111|MOD1x1 75,0,0|MOD1x1 -75,0,0,0,180|MOD1x1 0,-75,0,0,-90
cerus/modbridge/core/t-131|MOD1x1 225,0,0|MOD1x1 -225,0,0,0,180|MOD3x1 0,-75,0,0,-90
cerus/modbridge/core/t-221|MOD2x1 -150,0,0,0,180|MOD2x1 0,150,0,0,90|MOD2x1 0,-150,0,0,-90
cerus/modbridge/core/t-331|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD3x1 0,-225,0,0,-90
cerus/modbridge/core/t-332|MOD3x2 225,0,75|MOD3x2 -225,0,75,0,180|MOD3x2 0,225,75,0,90
cerus/modbridge/core/tc-131|MOD1x1 225,0,0|MOD1x1 -225,0,0,0,180|MOD1x1 0,75,0,0,90
cerus/modbridge/core/x-111|MOD1x1 75,0,0|MOD1x1 -75,0,0,0,180|MOD1x1 0,75,0,0,90|MOD1x1 0,-75,0,0,-90
cerus/modbridge/core/x-221|MOD2x1 150,0,0|MOD2x1 -150,0,0,0,180|MOD2x1 0,150,0,0,90|MOD2x1 0,-150,0,0,-90
cerus/modbridge/core/x-331|MOD3x1 225,0,0|MOD3x1 -225,0,0,0,180|MOD3x1 0,225,0,0,90|MOD3x1 0,-225,0,0,-90
cerus/modbridge/core/x-332|MOD3x2 225,0,75|MOD3x2 -225,0,75,0,180|MOD3x2 0,225,75,0,90|MOD3x2 0,-225,75,0,-90
cerus/modbridge/misc/doors/door11a|MOD1x1 -15,0,0|MOD1x1 -15,0,0,0,180
cerus/modbridge/misc/doors/door11b|MOD1x1 0,0,0|MOD1x1 0,0,0,0,180
cerus/modbridge/misc/doors/door12a|MOD2x1 0,0,0,0,90|MOD2x1 0,0,0,0,-90
cerus/modbridge/misc/doors/door12b|MOD2x1 0,0,0|MOD2x1 0,0,0,0,180
cerus/modbridge/misc/doors/door13a|MOD3x1 0,0,0,0,90|MOD3x1 0,0,0,0,-90
cerus/modbridge/misc/doors/door23a|MOD3x2 0,0,0|MOD3x2 0,0,0,0,180
cerus/modbridge/misc/doors/door33a|MOD3x2e 0,0,0,-90
cerus/modbridge/misc/elevator/eb111|MOD1x1 0,75,75,0,90|MOD1x1 0,-75,75,0,-90|MOD1x1e 0,0,150,-90
cerus/modbridge/misc/elevator/eb332|MOD3x2 0,225,150,0,90|MOD3x2 0,-225,150,0,-90|MOD3x2e 0,0,300,-90
cerus/modbridge/misc/elevator/ecb111|MOD1x1 0,75,75,0,90|MOD1x1e 0,0,150,-90
cerus/modbridge/misc/elevator/ecm111|MOD1x1 0,75,75,0,90|MOD1x1e 0,0,150,-90|MOD1x1e 0,0,0,90
cerus/modbridge/misc/elevator/ect111|MOD1x1 0,75,75,0,90|MOD1x1e 0,0,0,90
cerus/modbridge/misc/elevator/em111|MOD1x1 0,75,75,0,90|MOD1x1 0,-75,75,0,-90|MOD1x1e 0,0,0,90|MOD1x1e 0,0,150,-90
cerus/modbridge/misc/elevator/em332|MOD3x2 0,225,150,0,90|MOD3x2 0,-225,150,0,-90|MOD3x2e 0,0,0,90|MOD3x2e 0,0,300,-90
cerus/modbridge/misc/elevator/et111|MOD1x1 0,75,75,0,90|MOD1x1 0,-75,75,0,-90|MOD1x1e 0,0,0,90
cerus/modbridge/misc/elevator/et332|MOD3x2 0,225,150,0,90|MOD3x2 0,-225,150,0,-90|MOD3x2e 0,0,0,90
cerus/modbridge/misc/elevator/etm111g|MOD1x1e 0,0,0,90|MOD1x1e 0,0,150,-90
cerus/modbridge/misc/elevator/etm111|MOD1x1e 0,0,0,90|MOD1x1e 0,0,150,-90
cerus/modbridge/misc/elevator/etm112|MOD1x1e 0,0,0,90|MOD1x1e 0,0,300,-90
cerus/modbridge/misc/elevator/etm113g|MOD1x1e 0,0,-225,90|MOD1x1e 0,0,225,-90
cerus/modbridge/misc/elevator/etm113|MOD1x1e 0,0,-225,90|MOD1x1e 0,0,225,-90
cerus/modbridge/misc/engines/eng_p31|MOD3x1 0,0,-48,90,0,90
cerus/modbridge/misc/engines/eng_sq11b|MOD1x1 0,0,0,90,0,180
cerus/modbridge/misc/weapons/wep_ion1|MOD1x1 -150,0,0,180
cerus/modbridge/plate/bp111wd|MOD1x1 0,0,0,0,90
mandrac/smallbridgeaddon/2room|INSR 0,0,65.1,0,180
mandrac/smallbridgeaddon/biodome|SWSH 1004.4,0,-139.96|SWSH -1004.4,0,-139.96,0,180|SWSH 0,-1004.4,-139.96,0,-90|SWSH 0,1004.4,-139.96,0,90
mandrac/smallbridgeaddon/sbcockpit3addon|INSR 0,0,65.1,0,180
mandrac/smallbridgeaddon/sbenginecdw|DWSH 0,-111.6,0,0,-90
mandrac/smallbridgeaddon/sbenginemsw|SWSH -55.8,0,0,0,180
punisher239/punisher239_bridge_zeppeline_end_noramp|MBSH 256,0,128|MBSH -256,0,128,0,180
punisher239/punisher239_bridge_zeppeline_end_ramp|MBSH 256,0,128|MBSH -256,0,128,0,180
punisher239/punisher239_bridge_zeppeline_mid_noramp|MBSH 256,0,128|MBSH -256,0,128,0,180
punisher239/punisher239_bridge_zeppeline_mid_ramp|MBSH 256,0,128|MBSH -256,0,128,0,180
punisher239/punisher239_engine_lms|MBSH -256,0,128,0,180
punisher239/punisher239_mbshramp1|MBSH 256,0,0,180,180
sbep_community/d12mbbridge|MBSH -0.45,0,128
sbep_community/d12mbcubconsingle|MBSH 256,0,128|MBSH -256,0,128,0,180
sbep_community/d12mbdome|MBSH 256,0,128|MBSH -256,0,128,0,180
sbep_community/d12mbsframe|MBSH 256,0,128|MBSH -256,0,128,0,180
sbep_community/d12singengine|MBSH 120,0,128
slyfo/airlock_docksys|MBSH 29.3,0,0
slyfo/airlock|MBSH 128.04,0,0|MBSH -128.04,0,0,0,180
slyfo/backhatch_engine|MBSH 215,0,0
slyfo/backhatch_ramp|MBSH 215,0,0
slyfo/biodome|MBSH -550,0,121,0,180
slyfo/bottomless|MBSH 0,-256,0,0,-90|MBSH 0,256,0,0,90
slyfo/capturehull1|MBSH -595,0,-25,0,180
slyfo/cockpit_lground|MBSH -208.9,0,128,0,180|MBSH -208.9,0,-128,0,180
slyfo/cockpit_sideround|MBSH -208.9,128,0,0,180,90|MBSH -208.9,-128,0,0,180,90
slyfo/cockpit_smround|MBSH -164.85,0,0,0,180
slyfo/combat_cockpit_small|MBSH -204.77,0,0,0,180
slyfo/cruisercockpit|MBSH 0,-214.86,0,0,-90
slyfo/doubleclamp_x|MBSH 235,0,35|MBSH -235,0,35,0,180
slyfo/doubleclamp|MBSH 235,0,35
slyfo/doublehatch|MBSH 0,-256,0,0,-90|MBSH 0,256,0,0,90
slyfo/doublehullramp|MBSH 256,0,128|MBSH -256,0,128,0,180|MBSH 256,0,-128,0,0,180|MBSH -256,0,-128,0,180,180
slyfo/doublehull|MBSH 0,-256,128,0,-90|MBSH 0,256,128,0,90|MBSH 0,-256,-128,0,-90,180|MBSH 0,256,-128,0,90,180
slyfo/doublesideopen|MBSH 0,-256,0,0,-90|MBSH 0,256,0,0,90
slyfo/fishfacemki|MBSH 277,0,127|MBSH 277,0,-127,0,0,180
slyfo/gallant_class_engine1|MBSH 418.51,0,128|MBSH 418.51,0,-128,0,0,180
slyfo/gallant_class_engine2|MBSH 256,0,128|MBSH -256,0,128,0,180|MBSH 256,0,-128,0,0,180|MBSH -256,0,-128,0,180,180
slyfo/gallant_class_engine3|MBSH 256,0,-34|MBSH -256,0,-34,0,180
slyfo/gallant_class_engine4|MBSH 255.62,0,0
slyfo/gallant_class_engine5|MBSH 256,3,128|MBSH 256,3,-128,0,0,180
slyfo/gallant_class_engine6|MBSH 256,0,128
slyfo/hangar1|MBSH 256,0,0|MBSH -256,0,0,0,180
slyfo/hangar2|MBSH 128,0,128|MBSH -384,0,128,0,180|MBSH 128,0,-128,0,0,180|MBSH -384,0,-128,0,180,180
slyfo/hangar3|MBSH 128,0,128|MBSH -384,0,128,0,180|MBSH 128,0,-128,0,0,180|MBSH -384,0,-128,0,180,180
slyfo/inversebay|MBSH 256,0,6,0,0,180|MBSH -256,0,6,0,180,180
slyfo/inverter|MBSH 0,-256,0,0,-90|MBSH 0,256,0,0,90,180
slyfo/ljoint|MBSH -226,-29,0,0,180|MBSH 29,226,0,0,90
slyfo/longhangar|MBSH 575,0,0
slyfo/longlass|MBSH 0,256,0,0,90
slyfo/longnoglass|MBSH 0,256,0,0,90
slyfo/matthewenginelong|MBSH 0,-301,-8,0,-90
slyfo/matthewengineshort|MBSH 0,-255.75,-8,0,-90
slyfo/mcpdropbay|MBSH 256,0,8|MBSH -256,0,8,0,180
slyfo/mcpdropglass|MBSH 256,0,8|MBSH -256,0,8,0,180
slyfo/minelayer|MBSH 0,-256,128,0,-90|MBSH 0,256,128,0,90
slyfo/slypaneldoor1|MBSH 0,0,128,0,180
slyfo/straighthull|MBSH 0,-256,0,0,-90|MBSH 0,256,0,0,90
slyfo/tjointdouble|MBSH 29,-256,128,0,-90|MBSH -226,0,128,0,180|MBSH 29,256,128,0,90|MBSH 29,-256,-128,0,-90,180|MBSH -226,0,-128,0,180,180|MBSH 29,256,-128,0,90,180
slyfo/tjoint|MBSH 29,-256,0,0,-90|MBSH -226,0,0,0,180|MBSH 29,256,0,0,90
slyfo/xjointdouble|MBSH 0,-256,128,0,-90|MBSH 0,256,128,0,90|MBSH 0,-256,-128,0,-90,180|MBSH 0,256,-128,0,90,180|MBSH 256,0,128|MBSH -256,0,128,0,180|MBSH 256,0,-128,0,0,180|MBSH -256,0,-128,0,180,180
slyfo/xjoint|MBSH 256,0,0|MBSH -256,0,0,0,180|MBSH 0,-256,0,0,-90|MBSH 0,256,0,0,90
smallbridge/cohesion/hulls_sw/sbhulle1f1|SWSH 111,0,0|SWSH -111,0,0,0,180
smallbridge/cohesion/hulls_sw/sbhulle1f2|SWSH 111,0,0|SWSH -111,0,0,0,180
smallbridge/cohesion/hulls_sw/sbhullendf1|SWSH 111,0,0
smallbridge/cohesion/hulls_sw/sbhullrf1|SWSH 111,0,0|SWSH 0,111,0,0,90
smallbridge/cohesion/hulls_sw/sbhullrf2a|SWSH 111,0,0|SWSH 0,111,0,0,90
smallbridge/cohesion/hulls_sw/sbhullrf2|SWSH 111,0,0|SWSH 0,111,0,0,90
smallbridge/cohesion/hulls_sw/sbhullrf3|SWSH 111,0,0|SWSH 0,111,0,0,90
smallbridge/cohesion/hulls_sw/sbhulltf1|SWSH 111,0,0|SWSH 0,111,0,0,90|SWSH -111,0,0,0,180
smallbridge/cohesion/hulls_sw/sbhulltf2|SWSH 111,0,0|SWSH 0,111,0,0,90|SWSH -111,0,0,0,180
smallbridge/cohesion/hulls_sw/sbhulltf3|SWSH 111,0,0|SWSH 0,111,0,0,90|SWSH -111,0,0,0,180
smallbridge/cohesion/hulls_sw/sbhullxf1|SWSH 111,0,0|SWSH -111,0,0,0,180|SWSH 0,-111,0,0,-90|SWSH 0,111,0,0,90
smallbridge/cohesion/hulls_sw/sbhullxf2|SWSH 111,0,0|SWSH -111,0,0,0,180|SWSH 0,-111,0,0,-90|SWSH 0,111,0,0,90
smallbridge/elevators_large/sblelevbedh|DWDH 223.2,0,65.1|DWDH -223.2,0,65.1,0,180|ELRG 0,0,195.3,-90
smallbridge/elevators_large/sblelevbe|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|ELRG 0,0,65.1,-90
smallbridge/elevators_large/sblelevbr|DWSH 223.2,0,0|DWSH 0,223.2,0,0,90|ELRG 0,0,65.1,-90
smallbridge/elevators_large/sblelevbt|DWSH 223.2,0,0|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90|ELRG 0,0,65.1,-90
smallbridge/elevators_large/sblelevbx|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90|ELRG 0,0,65.1,-90
smallbridge/elevators_large/sblelevb|DWSH -223.2,0,0,0,180|ELRG 0,0,65.1,-90
smallbridge/elevators_large/sblelevmedh|DWDH 223.2,0,65.1|DWDH -223.2,0,65.1,0,180|ELRG 0,0,195.3,-90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevme|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|ELRG 0,0,65.1,-90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevmr|DWSH 223.2,0,0|DWSH 0,223.2,0,0,90|ELRG 0,0,65.1,-90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevmt|DWSH 223.2,0,0|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90|ELRG 0,0,65.1,-90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevmx|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90|ELRG 0,0,65.1,-90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevm|DWSH -223.2,0,0,0,180|ELRG 0,0,65.1,-90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevs2|ELRG 0,0,130.2,-90|ELRG 0,0,-130.2,90
smallbridge/elevators_large/sblelevs|ELRG 0,0,65.1,-90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevtedh|DWDH 223.2,0,65.1|DWDH -223.2,0,65.1,0,180|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevte|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevtr|DWSH 223.2,0,0|DWSH 0,223.2,0,0,90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevtt|DWSH 223.2,0,0|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevtx|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90|ELRG 0,0,-65.1,90
smallbridge/elevators_large/sblelevt|DWSH -223.2,0,0,0,180|ELRG 0,0,-65.1,90
smallbridge/elevators_small/sbselevbedh|SWDH 111.6,0,65.1|SWDH -111.6,0,65.1,0,180|ESML 0,0,195.3,-90
smallbridge/elevators_small/sbselevbedw|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180|ESML 0,0,65.1,-90
smallbridge/elevators_small/sbselevbe|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|ESML 0,0,65.1,-90
smallbridge/elevators_small/sbselevbr|SWSH 111.6,0,0|SWSH 0,111.6,0,0,90|ESML 0,0,65.1,-90
smallbridge/elevators_small/sbselevbt|SWSH 111.6,0,0|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90|ESML 0,0,65.1,-90
smallbridge/elevators_small/sbselevbx|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90|ESML 0,0,65.1,-90
smallbridge/elevators_small/sbselevb|SWSH 111.6,0,0|ESML 0,0,65.1,-90
smallbridge/elevators_small/sbselevmedh|SWDH 111.6,0,65.1|SWDH -111.6,0,65.1,0,180|ESML 0,0,195.3,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevmedw|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevme|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevmr|SWSH 111.6,0,0|SWSH 0,111.6,0,0,90|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevmt|SWSH 111.6,0,0|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevmx|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevm|SWSH 111.6,0,0|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevs2|ESML 0,0,130.2,-90|ESML 0,0,-130.2,90
smallbridge/elevators_small/sbselevslant|SWSH 223.2,0,0|SWSH -223.2,0,0,0,180|SWSH 0,0,260.4|SWSH -223.2,0,260.4,0,180
smallbridge/elevators_small/sbselevs|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevtedh|SWDH 111.6,0,65.1|SWDH -111.6,0,65.1,0,180|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevtedw|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevte|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevtr|SWSH 111.6,0,0|SWSH 0,111.6,0,0,90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevtt|SWSH 111.6,0,0|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevtx|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90|ESML 0,0,-65.1,90
smallbridge/elevators_small/sbselevt|SWSH 111.6,0,0|ESML 0,0,-65.1,90
smallbridge/experimental/hulls_sw/sbhulle05|SWSH 55.5,0,0|SWSH -55.5,0,0,0,180
smallbridge/experimental/hulls_sw/sbhulle1|SWSH 111,0,0|SWSH -111,0,0,0,180
smallbridge/experimental/hulls_sw/sbhullend|SWSH 111,0,0
smallbridge/experimental/hulls_sw/sbhullr|SWSH 111,0,0|SWSH 0,111,0,0,90
smallbridge/experimental/hulls_sw/sbhullt|SWSH 111,0,0|SWSH 0,111,0,0,90|SWSH -111,0,0,0,180
smallbridge/experimental/hulls_sw/sbhullx|SWSH 111,0,0|SWSH -111,0,0,0,180|SWSH 0,-111,0,0,-90|SWSH 0,111,0,0,90
smallbridge/hangars/sbdb1m12|SWSH -111.6,0,0,0,180|SWSH -111.6,0,130.2,0,180
smallbridge/hangars/sbdb1m1|SWSH -111.6,0,0,0,180
smallbridge/hangars/sbdbcomp1|SWSH -446.4,0,0,0,180|SWSH -446.4,0,130.2,0,180
smallbridge/hangars/sbdbseg1ss|SWSH -111.6,0,0,0,180|SWSH -111.6,0,130.2,0,180
smallbridge/hangars/sbdbseg1s|SWSH -111.6,0,0,0,180|SWSH -111.6,0,130.2,0,180
smallbridge/height_transfer/sbhtcramp2d|DWSH 111.6,0,65.1|DWSH -111.6,0,65.1,0,180|SWSH 111.6,334.8,0|SWSH -111.6,334.8,0,0,180|SWSH 111.6,-334.8,0|SWSH -111.6,-334.8,0,0,180
smallbridge/height_transfer/sbhtcramp2u|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180|SWSH 111.6,334.8,65.1|SWSH -111.6,334.8,65.1,0,180|SWSH 111.6,-334.8,65.1|SWSH -111.6,-334.8,65.1,0,180
smallbridge/height_transfer/sbhtcrampdl|SWSH 223.2,111.6,65.1|SWSH -223.2,111.6,65.1,0,180|SWSH 223.2,-111.6,0|SWSH -223.2,-111.6,0,0,180
smallbridge/height_transfer/sbhtcramp|SWSH 111.6,111.6,65.1|SWSH -111.6,111.6,65.1,0,180|SWSH 111.6,-111.6,0|SWSH -111.6,-111.6,0,0,180
smallbridge/height_transfer/sbhtramp05|SWSH 111.6,0,-65.1|SWSH -111.6,0,0,0,180
smallbridge/height_transfer/sbhtrampdw05|DWSH 111.6,0,0|DWSH -111.6,0,65.1,0,180
smallbridge/height_transfer/sbhtrampdw|DWSH 111.6,0,-65.1|DWSH -111.6,0,65.1,0,180
smallbridge/height_transfer/sbhtramp|SWSH 111.6,0,-65.1|SWSH -111.6,0,65.1,0,180
smallbridge/height_transfer/sbhtsdwrampd|DWSH 111.6,0,-65.1|DWSH 111.6,0,65.1|DWSH -111.6,0,65.1,0,180
smallbridge/height_transfer/sbhtsdwrampm|DWSH 111.6,0,-65.1|DWSH 111.6,0,65.1|DWSH -111.6,0,0,0,180
smallbridge/height_transfer/sbhtsdwrampu|DWSH 111.6,0,-65.1|DWSH 111.6,0,65.1|DWSH -111.6,0,-65.1,0,180
smallbridge/height_transfer/sbhtsrampd|SWSH 111.6,0,-65.1|SWSH 111.6,0,65.1|SWSH -111.6,0,65.1,0,180
smallbridge/height_transfer/sbhtsrampm|SWSH 111.6,0,-65.1|SWSH 111.6,0,65.1|SWSH -111.6,0,0,0,180
smallbridge/height_transfer/sbhtsrampu|SWSH 111.6,0,-65.1|SWSH 111.6,0,65.1|SWSH -111.6,0,-65.1,0,180
smallbridge/height_transfer/sbhtsrampzdh|SWDH 111.6,0,65.1|SWSH -111.6,0,0,0,180|SWSH -111.6,0,130.2,0,180
smallbridge/height_transfer/sbhtsrampzdwdh|DWDH 111.6,0,65.1|DWSH -111.6,0,0,0,180|DWSH -111.6,0,130.2,0,180
smallbridge/height_transfer/sbhtsrampzdw|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180|DWSH 111.6,0,130.2|DWSH -111.6,0,130.2,0,180
smallbridge/height_transfer/sbhtsrampz|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|SWSH 111.6,0,130.2|SWSH -111.6,0,130.2,0,180
smallbridge/hulls_dw/sbhulldwe05|DWSH 55.8,0,0|DWSH -55.8,0,0,0,180
smallbridge/hulls_dw/sbhulldwe1|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180|INSR 0,0,0,0,90
smallbridge/hulls_dw/sbhulldwe2|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180
smallbridge/hulls_dw/sbhulldwe3|DWSH 334.8,0,0|DWSH -334.8,0,0,0,180
smallbridge/hulls_dw/sbhulldwe4|DWSH 446.4,0,0|DWSH -446.4,0,0,0,180
smallbridge/hulls_dw/sbhulldwedh05|DWDH 55.8,0,65.1|DWDH -55.8,0,65.1,0,180
smallbridge/hulls_dw/sbhulldwedh2|DWDH 223.2,0,65.1|DWDH -223.2,0,65.1,0,180
smallbridge/hulls_dw/sbhulldwedh3|DWDH 334.8,0,65.1|DWDH -334.8,0,65.1,0,180
smallbridge/hulls_dw/sbhulldwedh4|DWDH 446.4,0,65.1|DWDH -446.4,0,65.1,0,180
smallbridge/hulls_dw/sbhulldwedh|DWDH 111.6,0,65.1|DWDH -111.6,0,65.1,0,180
smallbridge/hulls_dw/sbhulldweflip|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180,180
smallbridge/hulls_dw/sbhulldwend2|DWSH 223.2,0,0
smallbridge/hulls_dw/sbhulldwenddh2|DWDH 223.2,0,65.1
smallbridge/hulls_dw/sbhulldwenddh|DWDH 111.6,0,65.1
smallbridge/hulls_dw/sbhulldwend|DWSH 111.6,0,0
smallbridge/hulls_dw/sbhulldwrdh|DWDH 223.2,0,65.1|DWDH 0,223.2,65.1,0,90
smallbridge/hulls_dw/sbhulldwr|DWSH 223.2,0,0|DWSH 0,223.2,0,0,90
smallbridge/hulls_dw/sbhulldwtdh|DWDH 223.2,0,65.1|DWDH 0,-223.2,65.1,0,-90|DWDH 0,223.2,65.1,0,90
smallbridge/hulls_dw/sbhulldwtdl|SWSH 223.2,0,0|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90
smallbridge/hulls_dw/sbhulldwtsl|SWSH 223.2,0,0|DWSH 0,-111.6,0,0,-90|DWSH 0,111.6,0,0,90|INSR 0,0,0
smallbridge/hulls_dw/sbhulldwt|DWSH 223.2,0,0|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90
smallbridge/hulls_dw/sbhulldwxdh|DWDH 223.2,0,65.1|DWDH -223.2,0,65.1,0,180|DWDH 0,-223.2,65.1,0,-90|DWDH 0,223.2,65.1,0,90
smallbridge/hulls_dw/sbhulldwxdl|SWSH 223.2,0,0|SWSH -223.2,0,0,0,180|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90
smallbridge/hulls_dw/sbhulldwx|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|DWSH 0,-223.2,0,0,-90|DWSH 0,223.2,0,0,90
smallbridge/hulls_sw/sbhullcurvel|SWSH 446.4,-334.8,0|SWSH -334.8,446.4,0,0,90
smallbridge/hulls_sw/sbhullcurvem|SWSH 334.8,-223.2,0|SWSH -223.2,334.8,0,0,90
smallbridge/hulls_sw/sbhullcurves|SWSH 223.2,-111.6,0|SWSH -111.6,223.2,0,0,90
smallbridge/hulls_sw/sbhulle05|SWSH 55.8,0,0|SWSH -55.8,0,0,0,180
smallbridge/hulls_sw/sbhulle1|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180
smallbridge/hulls_sw/sbhulle2|SWSH 223.2,0,0|SWSH -223.2,0,0,0,180
smallbridge/hulls_sw/sbhulle3|SWSH 334.8,0,0|SWSH -334.8,0,0,0,180
smallbridge/hulls_sw/sbhulle4|SWSH 446.4,0,0|SWSH -446.4,0,0,0,180
smallbridge/hulls_sw/sbhulledh05|SWDH 55.8,0,65.1|SWDH -55.8,0,65.1,0,180
smallbridge/hulls_sw/sbhulledh2|SWDH 223.2,0,65.1|SWDH -223.2,0,65.1,0,180
smallbridge/hulls_sw/sbhulledh3|SWDH 334.8,0,65.1|SWDH -334.8,0,65.1,0,180
smallbridge/hulls_sw/sbhulledh4|SWDH 446.4,0,65.1|SWDH -446.4,0,65.1,0,180
smallbridge/hulls_sw/sbhulledh|SWDH 111.6,0,65.1|SWDH -111.6,0,65.1,0,180
smallbridge/hulls_sw/sbhulleflip|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180,180
smallbridge/hulls_sw/sbhullenddh|SWDH 111.6,0,65.1
smallbridge/hulls_sw/sbhullend|SWSH 111.6,0,0
smallbridge/hulls_sw/sbhullrdh|SWDH 111.6,0,65.1|SWDH 0,111.6,65.1,0,90
smallbridge/hulls_sw/sbhullrtri|SWSH 111.6,0,0|SWSH 0,111.6,0,0,90
smallbridge/hulls_sw/sbhullr|SWSH 111.6,0,0|SWSH 0,111.6,0,0,90
smallbridge/hulls_sw/sbhullslanthalfl|SWSH 111.6,55.8,0|SWSH -111.6,-55.8,0,0,180
smallbridge/hulls_sw/sbhullslanthalfr|SWSH 111.6,-55.8,0|SWSH -111.6,55.8,0,0,180
smallbridge/hulls_sw/sbhullslantl|SWSH 111.6,111.6,0|SWSH -111.6,-111.6,0,0,180
smallbridge/hulls_sw/sbhullslantr|SWSH 111.6,-111.6,0|SWSH -111.6,111.6,0,0,180
smallbridge/hulls_sw/sbhulltdh|SWDH 111.6,0,65.1|SWDH -111.6,0,65.1,0,180|SWDH 0,111.6,65.1,0,90
smallbridge/hulls_sw/sbhulltdldw|DWSH 111.6,0,0|SWSH 0,-223.2,0,0,-90|SWSH 0,223.2,0,0,90
smallbridge/hulls_sw/sbhulltdl|SWSH 111.6,0,0|SWSH 0,-223.2,0,0,-90|SWSH 0,223.2,0,0,90
smallbridge/hulls_sw/sbhulltri1|SWSH -74.4,0,0,0,180
smallbridge/hulls_sw/sbhulltri2|SWSH -74.4,0,0,0,180|SWSH 37.2,64.43,0,0,60
smallbridge/hulls_sw/sbhulltri3|SWSH -74.4,0,0,0,180|SWSH 37.2,64.43,0,0,60|SWSH 37.2,-64.43,0,0,-60
smallbridge/hulls_sw/sbhullt|SWSH 111.6,0,0|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90
smallbridge/hulls_sw/sbhullxdh|SWDH 111.6,0,65.1|SWDH -111.6,0,65.1,0,180|SWDH 0,-111.6,65.1,0,-90|SWDH 0,111.6,65.1,0,90
smallbridge/hulls_sw/sbhullxdldw|SWSH 223.2,0,0|SWSH -223.2,0,0,0,180|DWSH 0,-111.6,0,0,-90|DWSH 0,111.6,0,0,90|INSR 0,0,0
smallbridge/hulls_sw/sbhullxdl|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|SWSH 0,-223.2,0,0,-90|SWSH 0,223.2,0,0,90
smallbridge/hulls_sw/sbhullx|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|SWSH 0,-111.6,0,0,-90|SWSH 0,111.6,0,0,90
smallbridge/life_support/sbhullcache|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180
smallbridge/panels/1w2wpanel|DWSH 4.65,0,0|SWSH -4.65,0,0,0,180
smallbridge/panels/2w2hsplitter1|SWDH 4.65,0,65.1|DWDH -4.65,0,65.1,0,180
smallbridge/panels/2w2hsplitter2|DWDH 4.65,0,65.1|SWDH -4.65,111.6,65.1,0,180|SWDH -4.65,-111.6,65.1,0,180
smallbridge/panels/sbpaneldhdw|DWDH 0,0,65.1|DWDH 0,0,65.1,0,180
smallbridge/panels/sbpaneldh|SWDH 0,0,65.1|SWDH 0,0,65.1,0,180
smallbridge/panels/sbpaneldockin|SWSH 0,0,0|SWSH 0,0,0,0,180
smallbridge/panels/sbpaneldockout|SWSH 0,0,0|SWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoordhdw|DWDH 0,0,65.1|DWDH 0,0,65.1,0,180
smallbridge/panels/sbpaneldoordh|SWDH 0,0,65.1|SWDH 0,0,65.1,0,180
smallbridge/panels/sbpaneldoordw2|DWSH 0,0,0|DWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoordw|DWSH 0,0,0|DWSH 0,0,0,0,180
smallbridge/panels/sbpaneldooriris|SWSH 0,0,0|SWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoorsquaredw2|DWSH 0,0,0|DWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoorsquaredw|DWSH 0,0,0|DWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoorsquare|SWSH 0,0,0|SWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoorwide2|DWSH 0,0,0|DWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoorwide|DWSH 0,0,0|DWSH 0,0,0,0,180
smallbridge/panels/sbpaneldoor|SWSH 0,0,0|SWSH 0,0,0,0,180
smallbridge/panels/sbpanelsoliddw|DWSH 0,0,0|DWSH 0,0,0,0,180
smallbridge/panels/sbpanelsolid|SWSH 0,0,0|SWSH 0,0,0,0,180
smallbridge/ship_parts/sbcockpit1|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbcockpit2o|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbcockpit2|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbcockpit3|SWSH -111.6,0,0,0,180|INSR 0,0,0
smallbridge/ship_parts/sbcockpit4|SWSH -27.9,0,0,0,180
smallbridge/ship_parts/sbcockpit5dw|DWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbcockpith2|SWDH 111.6,0,65.1
smallbridge/ship_parts/sbcockpitw2h2|DWDH 111.6,0,65.1
smallbridge/ship_parts/sbengine1|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine2o|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine2|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine3|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine42h|SWDH 111.6,0,65.1
smallbridge/ship_parts/sbengine4dw|DWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine4l|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine4m|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine4r|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbengine5dwdh|DWDH -111.6,0,65.1,0,180
smallbridge/ship_parts/sbengine5|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbenginebo|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbhulldoorevad|ESML -13.95,0,0,180
smallbridge/ship_parts/sbhulldsdwe2|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180
smallbridge/ship_parts/sbhulldsdwe|DWSH 111.6,0,0|DWSH -111.6,0,0,0,180|INSR 0,0,0,0,90
smallbridge/ship_parts/sbhulldse2|SWSH 223.2,0,0|SWSH -223.2,0,0,0,180
smallbridge/ship_parts/sbhulldseb|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbhulldse|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180
smallbridge/ship_parts/sbhulldst|SWSH 111.6,0,0|SWSH -111.6,0,0,0,180|SWSH 0,-111.6,0,0,-90
smallbridge/ship_parts/sblandrampdwdh|DWDH 111.6,0,65.1|LRC5 0,0,65.1,0,180
smallbridge/ship_parts/sblandrampdw|DWSH 111.6,0,0|LRC3 0,0,0,0,180
smallbridge/ship_parts/sblandramp|SWSH 111.6,0,0|LRC1 0,0,0,0,180
smallbridge/ship_parts/sblandurampdwdh|DWDH 111.6,0,65.1|LRC6 0,0,65.1,0,180
smallbridge/ship_parts/sblandurampdw|DWSH 111.6,0,0|LRC4 0,0,0,0,180
smallbridge/ship_parts/sblanduramp|SWSH 111.6,0,0|LRC2 0,0,0,0,180
smallbridge/splitters/sbconvmbdh|SWDH -111.6,0,130.2,0,180|MBSH 111.6,0,128
smallbridge/splitters/sbconvmbdwdh|DWDH -111.6,0,130.2,0,180|MBSH 111.6,0,128
smallbridge/splitters/sbconvmbdw|DWSH -111.6,0,65.1,0,180|MBSH 111.6,0,128
smallbridge/splitters/sbconvmb|SWSH -111.6,0,65.1,0,180|MBSH 111.6,0,128
smallbridge/splitters/sbsplit2s-2sw|SWSH 111.6,111.6,0|SWSH -111.6,111.6,0,0,180|SWSH 111.6,-111.6,0|SWSH -111.6,-111.6,0,0,180
smallbridge/splitters/sbsplit2s-dw|DWSH 111.6,0,0|SWSH -111.6,111.6,0,0,180|SWSH -111.6,-111.6,0,0,180
smallbridge/splitters/sbsplitdws-dhd|DWSH 111.6,0,130.2|DWDH -111.6,0,65.1,0,180
smallbridge/splitters/sbsplitdws-dhm|DWSH 111.6,0,65.1|DWDH -111.6,0,65.1,0,180
smallbridge/splitters/sbsplitdws-dhu|DWSH 111.6,0,0|DWDH -111.6,0,65.1,0,180
smallbridge/splitters/sbsplits-dhd|SWSH 111.6,0,130.2|SWDH -111.6,0,65.1,0,180
smallbridge/splitters/sbsplits-dhm|SWSH 111.6,0,65.1|SWDH -111.6,0,65.1,0,180
smallbridge/splitters/sbsplits-dhu|SWSH 111.6,0,0|SWDH -111.6,0,65.1,0,180
smallbridge/splitters/sbsplits-dwa|SWSH 111.6,0,0|DWSH -111.6,0,0,0,180
smallbridge/splitters/sbsplits-dwdh|SWDH 111.6,0,65.1|DWDH -111.6,0,65.1,0,180
smallbridge/splitters/sbsplits-dw|DWSH 111.6,0,0|SWSH -111.6,0,0,0,180
smallbridge/splitters/sbsplitvdh|SWDH 111.6,0,65.1|SWDH -111.6,111.6,65.1,0,180|SWDH -111.6,-111.6,65.1,0,180
smallbridge/splitters/sbsplitvw|SWSH -111.6,0,0,0,180|SWSH 111.6,167.4,0|SWSH 111.6,-167.4,0
smallbridge/splitters/sbsplitv|SWSH -111.6,0,0,0,180|SWSH 111.6,111.6,0|SWSH 111.6,-111.6,0
smallbridge/station_parts/sbbayaps|SWSH 55.8,0,0
smallbridge/station_parts/sbbaydps|SWSH 55.8,0,0
smallbridge/station_parts/sbbridgecommdw|DWSH -18.6,0,0,0,180
smallbridge/station_parts/sbbridgecommelev|ESML 46.5,0,-65.1,90
smallbridge/station_parts/sbbridgecomm|SWSH -18.6,0,0,0,180
smallbridge/station_parts/sbbridgesphere|SWSH -223.2,0,0,0,180
smallbridge/station_parts/sbbridgevisorb|ESML 0,0,65.1,-90
smallbridge/station_parts/sbbridgevisorm|ESML 0,0,65.1,-90|ESML 0,0,-65.1,90
smallbridge/station_parts/sbbridgevisort|ESML 0,0,-65.1,90
smallbridge/station_parts/sbbridgevisor|DWSH -223.2,0,0,0,180
smallbridge/station_parts/sbdockcs|SWSH 223.2,0,-9.3
smallbridge/station_parts/sbhangarld|SWSH 223.2,0,0|SWSH -223.2,0,0,0,180|DWDH 223.2,334.8,65.1|DWDH -223.2,334.8,65.1,0,180|DWDH 223.2,-334.8,65.1|DWDH -223.2,-334.8,65.1,0,180
smallbridge/station_parts/sbhangarlud2|DWSH 223.2,0,0|DWSH -223.2,0,0,0,180|DWSH 223.2,0,130.2|DWSH -223.2,0,130.2,0,180|DWDH 223.2,446.4,65.1|DWDH -223.2,446.4,65.1,0,180|DWDH 223.2,-446.4,65.1|DWDH -223.2,-446.4,65.1,0,180
smallbridge/station_parts/sbhangarlud|SWSH 223.2,0,0|SWSH -223.2,0,0,0,180|SWSH 223.2,0,130.2|SWSH -223.2,0,130.2,0,180|DWDH 223.2,334.8,65.1|DWDH -223.2,334.8,65.1,0,180|DWDH 223.2,-334.8,65.1|DWDH -223.2,-334.8,65.1,0,180
smallbridge/station_parts/sbhangarlu|SWSH 223.2,0,130.2|SWSH -223.2,0,130.2,0,180|DWDH 223.2,334.8,65.1|DWDH -223.2,334.8,65.1,0,180|DWDH 223.2,-334.8,65.1|DWDH -223.2,-334.8,65.1,0,180
smallbridge/station_parts/sbhuble|SWSH 558,0,0|SWSH -558,0,0,0,180|SWSH 0,-558,0,0,-90|SWSH 0,558,0,0,90|ESML 0,0,195.3,-90|ESML 0,0,-195.3,90
smallbridge/station_parts/sbhubls|SWSH 558,0,0|SWSH -558,0,0,0,180|SWSH 0,-558,0,0,-90|SWSH 0,558,0,0,90
smallbridge/station_parts/sbhubl|SWSH 558,0,0|SWSH -558,0,0,0,180|SWSH 0,-558,0,0,-90|SWSH 0,558,0,0,90
smallbridge/station_parts/sbhubs|SWSH 334.8,0,0|SWSH -334.8,0,0,0,180|SWSH 0,-334.8,0,0,-90|SWSH 0,334.8,0,0,90
smallbridge/station_parts/sbrooml1|DWDH 409.2,0,120.9
smallbridge/station_parts/sbroomsgc|SWSH -446.4,0,325.5,0,180|SWSH 892.8,446.4,65.1|SWSH -446.4,446.4,65.1,0,180|SWSH 892.8,-446.4,65.1|SWSH -446.4,-446.4,65.1,0,180
spacebuild/medbridge2_angularbridge|MBSH 256,0,128
spacebuild/medbridge2_compflathull|MBSH 256,0,128|MBSH -256,0,128,0,180
spacebuild/medbridge2_emptyhull_90|MBSH -256,0,128,0,180|MBSH 0,-256,128,0,-90
spacebuild/medbridge2_emptyhull_t|MBSH 0,-256,128,0,-90|MBSH -256,0,128,0,180|MBSH 0,256,128,0,90
spacebuild/medbridge2_emptyhull_x|MBSH 256,0,128|MBSH -256,0,128,0,180|MBSH 0,-256,128,0,-90|MBSH 0,256,128,0,90
spacebuild/medbridge2_emptyhull|MBSH 256,0,128|MBSH -256,0,128,0,180
spacebuild/medbridge2_enginehull2|MBSH -256,0,128,0,180
spacebuild/medbridge2_enginehull4|MBSH 256,0,128
spacebuild/medbridge2_enginehull|MBSH 0,0,128
spacebuild/medbridge2_fighterbay2_noglass|MBSH 384,0,128|MBSH -384,0,128,0,180
spacebuild/medbridge2_fighterbay2|MBSH 384,0,128|MBSH -384,0,128,0,180
spacebuild/medbridge2_fighterbay3transcap|MBSH 256,0,-13
spacebuild/medbridge2_fighterbay3|MBSH 795.42,0,123
spacebuild/medbridge2_fighterbay_noglass|MBSH 384,0,128|MBSH -384,0,128,0,180
spacebuild/medbridge2_fighterbay|MBSH 384,0,128|MBSH -384,0,128,0,180
spacebuild/medbridge2_longbridge|MBSH 256,0,128
spacebuild/medbridge2_midsectionbridge|MBSH 384,0,128|MBSH -384,0,128,0,180
spacebuild/medbridge2|MBSH -256,0,128,0,180
spacebuild/nova/hull_lift1|MBSH 0,-256,0,0,-90|MBSH 0,256,0,0,90
spacebuild/nova/hull_lift_double|MBSH 0,-384,128,0,-90|MBSH 0,128,128,0,90|MBSH 0,-384,-128,0,-90,180|MBSH 0,128,-128,0,90,180
";
}
