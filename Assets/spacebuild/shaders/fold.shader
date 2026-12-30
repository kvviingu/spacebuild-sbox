// The veil of light between the leaves of a Fold Pad. It rises, creases run through it, and it goes white at the swap.
// HEADER: Description = "Veil of light for Fold Pads";

import sbox.pass.v1;

// The pad sets these
[Attribute( "Rise" )] float Rise = 1.0;   // how high it reaches, 0 to 1
[Attribute( "Flash" )] float Flash = 0.0; // 1 at the moment of the swap

[shader( "vertex" )]
PixelInput MainVs( VertexInput i )
{
	PixelInput o = ProcessVertex( i );
	return FinalizeVertex( o );
}

// A thin line wherever x is a whole number
float Crease( float x, float width )
{
	float d = abs( frac( x + 0.5 ) - 0.5 );
	return smoothstep( width, 0.0, d );
}

[Blend( BlendMode.Alpha ), NoDepthWrite, TwoSided, Translucent, ShaderFlag( "DoNotCastShadows" )]
[shader( "pixel" )]
float4 MainPs( PixelInput i ) : SV_Target0
{
	float2 uv = i.vTextureCoords.xy;
	if ( uv.y > Rise ) discard;

	float time = g_flTime * 0.6;
	float lines = Crease( ( uv.x + uv.y * 0.8 ) * 3.0 - time, 0.05 ) + Crease( ( uv.x - uv.y * 0.8 ) * 3.0 + time, 0.05 );
	float edge = smoothstep( 0.06, 0.0, Rise - uv.y ) * step( Rise, 0.999 );
	float fade = 1.0 - uv.y;

	float3 color = lerp( float3( 0.02, 0.45, 0.38 ), float3( 0.55, 1.0, 0.85 ), saturate( lines + edge ) );
	color = lerp( color, float3( 1, 1, 1 ), Flash );
	float opacity = saturate( ( 0.18 + lines * 0.5 ) * fade + edge * 0.8 + Flash * 0.85 );
	return float4( color * ( 1.4 + Flash ), opacity );
}
