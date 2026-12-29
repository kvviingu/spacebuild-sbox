// The air around a planet: haze that thins out with height, and a layer of clouds. It's drawn on a sphere around the
// planet and marched through per pixel up to whatever is behind it, so ships fly in and out of it.
// HEADER: Description = "Volumetric atmosphere and clouds in a sphere";

import sbox.pass.v1;

// The planet sets these
[Attribute( "PlanetCenter" )] float3 PlanetCenter;
[Attribute( "PlanetRadius" )] float PlanetRadius = 4096.0;
[Attribute( "GroundHeight" )] float GroundHeight = 0.0;
[Attribute( "HazeColor" )] float3 HazeColor = float3( 0.35, 0.6, 1.0 );
[Attribute( "HazeDensity" )] float HazeDensity = 1.0;
[Attribute( "CloudAmount" )] float CloudAmount = 0.5;
[Attribute( "CloudColor" )] float3 CloudColor = float3( 1, 1, 1 );
// For a planet that's a ball: how far out its surface is, in radii. 0 for ones with flat ground.
[Attribute( "GlobeSurface" )] float GlobeSurface = 0.0;
[Attribute( "GlobeWater" )] float GlobeWater = 0.0; // 1 if it's a ball of water
// How much the sky hides what's beyond it, for someone on the planet
[Attribute( "SkyCover" )] float SkyCover = 0.0;
[Attribute( "ToSun" )] float3 ToSun = float3( 0, 0, 1 );
[Attribute( "SunColor" )] float3 SunColor = float3( 1, 1, 1 );

// How far away the scene is, from the engine
[Attribute( "DepthChainDownsample" )] Texture2D SceneDepth;

static const int kHazeSteps = 12;
static const int kCloudSteps = 24;

[shader( "vertex" )]
PixelInput MainVs( VertexInput i )
{
	PixelInput o = ProcessVertex( i );
	return FinalizeVertex( o );
}

float2 HitSphere( float3 origin, float3 direction, float radius )
{
	float b = dot( origin, direction );
	float d = b * b - dot( origin, origin ) + radius * radius;
	if ( d <= 0.0 ) return float2( 1, -1 );
	d = sqrt( d );
	return float2( -b - d, -b + d );
}

// Extra cameras sometimes get an empty depth texture. Its smallest mip has the range of the whole view.
bool NoDepth()
{
	uint width, height, mips;
	SceneDepth.GetDimensions( 0, width, height, mips );
	SceneDepth.GetDimensions( mips - 1, width, height, mips );
	float most = 0;
	for ( uint x = 0; x < min( width, 4 ); x++ )
		for ( uint y = 0; y < min( height, 4 ); y++ )
		{
			float2 range = SceneDepth.Load( int3( x, y, mips - 1 ) ).rg;
			most = max( most, max( range.x, range.y ) );
		}
	return most <= 0.0;
}

float Hash( float3 p )
{
	p = frac( p * 0.3183099 + 0.1 );
	p *= 17.0;
	return frac( p.x * p.y * p.z * ( p.x + p.y + p.z ) );
}

float Noise( float3 x )
{
	float3 p = floor( x );
	float3 f = frac( x );
	f = f * f * ( 3.0 - 2.0 * f );
	return lerp( lerp( lerp( Hash( p ), Hash( p + float3( 1, 0, 0 ) ), f.x ),
		lerp( Hash( p + float3( 0, 1, 0 ) ), Hash( p + float3( 1, 1, 0 ) ), f.x ), f.y ),
		lerp( lerp( Hash( p + float3( 0, 0, 1 ) ), Hash( p + float3( 1, 0, 1 ) ), f.x ),
		lerp( Hash( p + float3( 0, 1, 1 ) ), Hash( p + float3( 1, 1, 1 ) ), f.x ), f.y ), f.z );
}

// How thick the haze is here, 0 to 1. The position is from the middle of the planet, in radii.
float Haze( float3 p )
{
	if ( GlobeSurface > 0.0 )
	{
		float r = length( p );
		float above = max( r - GlobeSurface, 0.0 ) / ( 1.0 - GlobeSurface );
		return exp( -above * 2.8 ) * smoothstep( 1.0, 0.6, above );
	}

	float height = p.z - GroundHeight / PlanetRadius;
	float falloff = height > 0.0 ? exp( -height * 3.5 ) : exp( height * 7.0 );
	return falloff * smoothstep( 1.0, 0.6, length( p ) );
}

// The cloud layer, in radii above the ground
static const float kCloudLow = 0.35;
static const float kCloudHigh = 0.49;

// The same around a ball, as a share of its air
static const float kGlobeCloudLow = 0.28;
static const float kGlobeCloudHigh = 0.5;

float Cloud( float3 p )
{
	float layer = ( p.z - GroundHeight / PlanetRadius - kCloudLow ) / ( kCloudHigh - kCloudLow );
	float side = smoothstep( 0.92, 0.6, length( p ) );
	if ( GlobeSurface > 0.0 )
	{
		float above = ( length( p ) - GlobeSurface ) / ( 1.0 - GlobeSurface );
		layer = ( above - kGlobeCloudLow ) / ( kGlobeCloudHigh - kGlobeCloudLow );
		side = 1.0;
	}
	float shape = saturate( layer * 5.0 ) * saturate( ( 1.0 - layer ) * 1.6 );
	shape *= side;
	if ( shape <= 0.0 ) return 0.0;

	float3 q = p * float3( 5.0, 5.0, 8.0 ) + float3( g_flTime * 0.006, g_flTime * 0.003, 0 );
	float n = Noise( q ) * 0.55 + Noise( q * 2.3 + 7.1 ) * 0.28 + Noise( q * 5.1 + 3.7 ) * 0.17;
	float edge = 0.95 - CloudAmount * 0.8;
	return smoothstep( edge, edge + 0.3, n * ( 0.55 + 0.45 * shape ) + 0.12 ) * shape;
}

[Blend( BlendMode.Alpha ), NoDepthWrite, NoDepthTest, TwoSided, Translucent, ShaderFlag( "DoNotCastShadows" )]
[shader( "pixel" )]
float4 MainPs( PixelInput i ) : SV_Target0
{
	float3 position = i.vPositionWithOffsetWs + g_vHighPrecisionLightingOffsetWs.xyz;
	float3 eye = g_vCameraPositionWs.xyz;
	float3 ray = normalize( position - eye );

	// The far side of the sphere is there from the inside and the outside, and only once
	if ( dot( ray, position - PlanetCenter ) < 0.0 ) discard;

	float3 origin = ( eye - PlanetCenter ) / PlanetRadius;
	float2 hit = HitSphere( origin, ray, 1.0 );
	hit.x = max( hit.x, 0.0 );

	if ( GlobeWater > 0.0 )
	{
		// The water isn't in the depth texture, so stop at its surface here
		if ( dot( origin, origin ) < GlobeSurface * GlobeSurface ) discard;
		float2 water = HitSphere( origin, ray, GlobeSurface );
		if ( water.y > water.x && water.x > 0.0 ) hit.y = min( hit.y, water.x );
	}

	float beyond = 1e6; // how far past the air the scene is
	bool solid = false;
	bool blind = false;
	float2 pixel = i.vPositionSs.xy - g_vViewportOffset;
	float depth = SceneDepth.Load( int3( int2( pixel ), 0 ) ).r;
	if ( depth > 0.0 )
	{
		float2 uv = pixel * g_vInvViewportSize;
		float normalized = saturate( ( depth - g_flViewportMinZ ) / ( g_flViewportMaxZ - g_flViewportMinZ ) );
		float4 scene = mul( g_matProjectionToWorld, float4( uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, normalized, 1.0 ) );
		float distance = length( scene.xyz / max( scene.w, 1e-10 ) ) / PlanetRadius;
		solid = distance < hit.y;
		beyond = distance - hit.y;
		hit.y = min( hit.y, distance );
	}
	else if ( GlobeSurface <= 0.0 && NoDepth() )
	{
		blind = true;
		if ( ray.z < -0.001 && dot( origin, origin ) < 1.0 )
		{
			// Guess where the ground is, or it'd be hazy like the sky
			float ground = ( GroundHeight / PlanetRadius - origin.z ) / ray.z;
			solid = ground > 0.0 && ground < hit.y && length( ( origin + ray * ground ).xy ) < 0.9;
			if ( solid ) hit.y = ground;
		}
	}

	// The planets are tiny, so the air is far thicker than it should be for its size. Thin it out in front of things on
	// the planet, or the other side of the base is lost in fog; the sky keeps all of it.
	float thickness = solid ? 0.16 : blind && dot( origin, origin ) >= 1.0 ? 0.4 : 1.0;
	if ( hit.y <= hit.x ) discard;

	float3 toSun = ToSun;
	float3 sun = SunColor;
	float facing = dot( ray, toSun );
	float jitter = frac( 52.9829189 * frac( dot( i.vPositionSs.xy, float2( 0.06711056, 0.00583715 ) ) ) );

	// Clouds first: how much light they add, how much they let through and how far away they are
	float3 cloudLight = 0;
	float cloudClear = 1;
	float cloudStart = 1e6;
	if ( CloudAmount > 0.0 )
	{
		float flat = abs( ray.z ) < 0.0001 ? 0.0001 : ray.z;
		float2 slab = ( float2( kCloudLow, kCloudHigh ) + GroundHeight / PlanetRadius - origin.z ) / flat;
		float from = max( hit.x, min( slab.x, slab.y ) );
		float to = min( hit.y, max( slab.x, slab.y ) );
		if ( GlobeSurface > 0.0 )
		{
			float2 shell = HitSphere( origin, ray, lerp( GlobeSurface, 1.0, kGlobeCloudHigh ) );
			from = max( hit.x, shell.x );
			to = min( hit.y, shell.y );
		}
		if ( to > from )
		{
			float size = ( to - from ) / kCloudSteps;
			float silver = 1.0 + 1.5 * pow( saturate( facing ), 8.0 );
			[loop]
			for ( int s = 0; s < kCloudSteps && cloudClear > 0.02; s++ )
			{
				float t = from + ( s + jitter ) * size;
				float3 p = origin + ray * t;
				float d = Cloud( p );
				if ( d <= 0.001 ) continue;

				cloudStart = min( cloudStart, t );
				float shade = exp( -Cloud( p + toSun * 0.045 ) * 2.6 );
				float3 light = CloudColor * ( sun * ( 0.12 + 0.88 * shade ) * silver * 0.52 + HazeColor * 0.24 );
				float through = exp( -d * size * 26.0 );
				cloudLight += light * cloudClear * ( 1.0 - through );
				cloudClear *= through;
			}
		}
	}

	// Haze, with the clouds added on the way
	float rayleigh = 0.75 * ( 1.0 + facing * facing );
	float glow = 0.24 / pow( 1.5776 - 1.52 * facing, 1.5 );
	float3 scatter = sun * 0.6 * ( HazeColor * rayleigh + glow * lerp( HazeColor, 1.0, 0.6 ) );

	float3 light = 0;
	float clear = 1;
	bool clouded = false;
	float size = ( hit.y - hit.x ) / kHazeSteps;
	[loop]
	for ( int s = 0; s < kHazeSteps; s++ )
	{
		float t = hit.x + ( s + jitter ) * size;
		if ( !clouded && t > cloudStart )
		{
			clouded = true;
			light += cloudLight * clear;
			clear *= cloudClear;
		}
		float through = exp( -Haze( origin + ray * t ) * size * HazeDensity * 2.6 * thickness );
		light += scatter * clear * ( 1.0 - through );
		clear *= through;
	}
	if ( !clouded )
	{
		light += cloudLight * clear;
		clear *= cloudClear;
	}

	// The sky itself, behind all of that. It fades in from the edge of the air, and hills that stick out of the air keep
	// clear of it. Cameras without depth can't tell hills from sky, so they don't get it.
	if ( SkyCover > 0.0 && !solid && !blind )
	{
		float r = length( origin );
		float inside = GlobeSurface > 0.0 ? smoothstep( 1.0, 0.7, ( r - GlobeSurface ) / ( 1.0 - GlobeSurface ) ) : smoothstep( 1.0, 0.9, r );
		float cover = SkyCover * inside * smoothstep( 0.05, 0.3, beyond );
		if ( cover > 0.0 )
		{
			float3 p = ( origin + ray * hit.y ) * float3( 2.2, 2.2, 6.0 ) + float3( g_flTime * 0.004, 0, 0 );
			float streaks = Noise( p ) * 0.6 + Noise( p * 2.7 + 5.3 ) * 0.4;
			cover *= 0.94 + 0.06 * streaks;
			light += scatter * ( 0.4 + 0.3 * streaks ) * clear * cover;
			clear *= 1.0 - cover;
		}
	}

	float opacity = 1.0 - clear;
	if ( opacity < 0.0005 ) discard;
	return float4( light / opacity, opacity );
}
