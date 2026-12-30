// The sheet of light in an open Rift Gate. It unfolds from a seam in the middle to the edges of the gate.
// HEADER: Description = "Sheet of light for Rift Gates";

import sbox.pass.v1;

// The gate sets these
[Attribute( "Open" )] float Open = 1.0;     // 0 is a closed seam, 1 fills the gate
[Attribute( "Pulse" )] float Pulse = 0.0;   // goes to 1 for a moment when something passes
[Attribute( "Detail" )] float Detail = 1.0; // more on a big gate, or its pattern looks blown up

static const float3 kDeep = float3( 0.05, 0.01, 0.16 );
static const float3 kViolet = float3( 0.42, 0.12, 1.0 );
static const float3 kAmber = float3( 1.0, 0.48, 0.1 );

[shader( "vertex" )]
PixelInput MainVs( VertexInput i )
{
	PixelInput o = ProcessVertex( i );
	return FinalizeVertex( o );
}

float Hash( float2 p )
{
	p = frac( p * float2( 0.1031, 0.1137 ) );
	p += dot( p, p.yx + 33.33 );
	return frac( ( p.x + p.y ) * p.x * 7.13 );
}

float Noise( float2 x )
{
	float2 p = floor( x );
	float2 f = frac( x );
	f = f * f * ( 3.0 - 2.0 * f );
	return lerp( lerp( Hash( p ), Hash( p + float2( 1, 0 ) ), f.x ), lerp( Hash( p + float2( 0, 1 ) ), Hash( p + float2( 1, 1 ) ), f.x ), f.y );
}

[Blend( BlendMode.Alpha ), NoDepthWrite, TwoSided, Translucent, ShaderFlag( "DoNotCastShadows" )]
[shader( "pixel" )]
float4 MainPs( PixelInput i ) : SV_Target0
{
	float2 uv = i.vTextureCoords.xy;
	float side = abs( uv.x * 2.0 - 1.0 );
	float ragged = ( Noise( float2( uv.y * 9.0 * Detail, g_flTime * 3.0 ) ) - 0.5 ) * 0.16 * ( 1.0 - Open );
	float reach = Open * 1.05 + ragged;
	if ( side > reach ) discard;

	// Curtains of light that drift up
	float2 p = float2( ( uv.x - 0.5 ) * 7.0, uv.y * 2.4 ) * Detail;
	float bend = Noise( p * 0.7 + float2( 0, -g_flTime * 0.35 ) );
	float folds = Noise( float2( p.x * 1.8 + bend * 3.2, p.y * 0.55 - g_flTime * 0.5 ) );
	float fine = Noise( float2( p.x * 5.0 + bend * 6.0, p.y * 1.5 - g_flTime * 1.1 ) );
	float light = smoothstep( 0.35, 0.95, folds * 0.7 + fine * 0.35 );

	float rim = smoothstep( 0.8, 1.0, side ) + smoothstep( 0.12, 0.0, reach - side ) * ( 1.0 - Open ) * 2.0;
	float seam = smoothstep( 0.05, 0.0, side ) * 0.6;

	float3 color = lerp( kDeep, kViolet, light );
	color += kAmber * ( rim * 1.4 + seam * light + Pulse * ( 0.4 + folds ) );
	float opacity = saturate( 0.72 + light * 0.25 + rim * 0.3 + Pulse );
	return float4( color * 1.6, opacity );
}
