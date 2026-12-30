// The shell of a Ship Shield. Hardly there until something hits it, then plates light up in a wave from that spot.
// HEADER: Description = "Shell for Ship Shields";

import sbox.pass.v1;

// The shield sets these
[Attribute( "Strength" )] float Strength = 1.0; // 0 is about to break
[Attribute( "Shown" )] float Shown = 1.0;       // fades in and out as it switches
[Attribute( "HalfSize" )] float3 HalfSize = float3( 100, 100, 100 );
[Attribute( "WaveSize" )] float WaveSize = 300.0;
// Where it was hit, and how long ago in seconds. Below 0 is no hit
[Attribute( "HitA" )] float4 HitA = float4( 0, 0, 0, -1 );
[Attribute( "HitB" )] float4 HitB = float4( 0, 0, 0, -1 );
[Attribute( "HitC" )] float4 HitC = float4( 0, 0, 0, -1 );
[Attribute( "HitD" )] float4 HitD = float4( 0, 0, 0, -1 );

[shader( "vertex" )]
PixelInput MainVs( VertexInput i )
{
	PixelInput o = ProcessVertex( i );
	return FinalizeVertex( o );
}

float Wave( float3 position, float4 hit )
{
	if ( hit.w < 0.0 || hit.w > 1.2 ) return 0.0;
	float away = length( position - hit.xyz ) / WaveSize;
	float ring = smoothstep( 0.35, 0.0, abs( away - hit.w * 1.6 ) );
	float spot = smoothstep( 0.5, 0.0, away ) * smoothstep( 0.4, 0.0, hit.w );
	return ( ring + spot * 1.5 ) * ( 1.0 - hit.w / 1.2 );
}

[Blend( BlendMode.Alpha ), NoDepthWrite, TwoSided, Translucent, ShaderFlag( "DoNotCastShadows" )]
[shader( "pixel" )]
float4 MainPs( PixelInput i ) : SV_Target0
{
	float3 position = i.vPositionWithOffsetWs + g_vHighPrecisionLightingOffsetWs.xyz;
	float3 ray = normalize( position - g_vCameraPositionWs.xyz );

	// Slanted plates with a gap between them
	// The model counts u up by 2 for each pair of sides, so plates can be the same size on all of them
	float side = floor( ( i.vTextureCoords.x + 0.25 ) / 2.0 );
	float2 p = float2( i.vTextureCoords.x - side * 2.0, i.vTextureCoords.y );
	float2 size = side < 0.5 ? HalfSize.yz : side < 1.5 ? HalfSize.xz : HalfSize.yx;
	p *= max( round( size * 2.0 / 55.0 ), 3.0 );
	p.x += p.y * 0.5;
	float2 cell = abs( frac( p ) - 0.5 ) * 2.0;
	float gap = smoothstep( 0.8, 0.97, max( cell.x, cell.y ) );

	float rim = pow( 1.0 - abs( dot( normalize( i.vNormalWs.xyz ), ray ) ), 3.0 );
	float wave = Wave( position, HitA ) + Wave( position, HitB ) + Wave( position, HitC ) + Wave( position, HitD );

	float3 color = lerp( float3( 1.0, 0.25, 0.06 ), float3( 0.12, 0.9, 0.66 ), smoothstep( 0.1, 0.6, Strength ) );
	color = lerp( color, float3( 1, 1, 1 ), saturate( wave * gap * 0.7 ) );
	float opacity = 0.012 + rim * 0.1 + gap * rim * 0.12 + wave * ( 0.12 + gap * 0.6 );
	return float4( color * ( 1.2 + wave ), saturate( opacity ) * Shown );
}
