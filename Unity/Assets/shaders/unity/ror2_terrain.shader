import sbox.surface.v1;

public struct RoR2TerrainVaryings
{
	public float4 Color : COLOR0;
}

// Risk of Rain 2's Hopoo Games/Deferred/Triplanar Terrain Blend: three albedo channels
// picked by painted vertex colors, with the red channel using a top and a side texture.
[Stream( Stream.Color )]
public struct RoR2Terrain : ISurface
{
	typealias Varyings = RoR2TerrainVaryings;
	[Feature, AlphaTest] bool AlphaTest;
	[Feature, TwoSided] bool RenderBackfaces;

	[Srgb, TextureAttribute( "RepresentativeTexture" )] Texture2D RedTop;
	[Srgb] Texture2D RedSide;
	[Srgb] Texture2D Green;
	[Srgb] Texture2D Blue;
	[Srgb] Texture2D Splatmap;
	Texture2D Normal;

	float4 RedTopTransform = float4( 1, 1, 0, 0 );
	float4 RedSideTransform = float4( 1, 1, 0, 0 );
	float4 GreenTransform = float4( 1, 1, 0, 0 );
	float4 BlueTransform = float4( 1, 1, 0, 0 );
	float4 SplatmapTransform = float4( 1, 1, 0, 0 );

	float4 Color = 1;
	float TextureFactor = 0.04;
	float RedBias;
	float GreenBias;
	float BlueBias;
	float TopBias = 1;
	float Depth = 0.2;
	float BlendPower;
	float NormalStrength = 1;
	float Smoothness;
	float SpecularStrength;
	float SpecularExponent = 1;
	float AlphaTestReference = 0.5;
	bool UseVertexColors;
	bool UseAlphaMask;
	bool UseVerticalBias;
	bool UseMixColors;
	bool UseSplatmap;

	// RoR2 projects terrain textures in world space (meters); s&box positions are in inches.
	float4 SampleTriplanar( SurfaceInput<Varyings> i, MaterialTexture2D tex, float4 transform, float3 blend, float3 worldMeters )
	{
		float2 scale = transform.xy * max( TextureFactor, 0.001 );
		float2 offset = transform.zw;
		float4 cx = i.Sample( tex, worldMeters.yz * scale + offset );
		float4 cy = i.Sample( tex, worldMeters.xz * scale + offset );
		float4 cz = i.Sample( tex, worldMeters.xy * scale + offset );
		return cx * blend.x + cy * blend.y + cz * blend.z;
	}

	public void Evaluate( SurfaceInput<Varyings> i, inout SurfaceOutput o )
	{
		float3 worldMeters = i.Position / 39.37;
		float3 nAbs = abs( i.Normal );
		float3 triBlend = pow( max( nAbs, 0.0001 ), (float3)4.0 );
		triBlend /= max( triBlend.x + triBlend.y + triBlend.z, 0.0001 );

		// Up-facing surfaces use the red channel's top texture, steeper ones its side texture.
		float up = saturate( i.Normal.z );
		float top = smoothstep( 0.25, 0.75, up * max( TopBias, 0.01 ) );
		float4 redTop = SampleTriplanar( i, RedTop, RedTopTransform, triBlend, worldMeters );
		float4 redSide = SampleTriplanar( i, RedSide, RedSideTransform, triBlend, worldMeters );
		float4 red = lerp( redSide, redTop, top );
		float4 green = SampleTriplanar( i, Green, GreenTransform, triBlend, worldMeters );
		float4 blue = SampleTriplanar( i, Blue, BlueTransform, triBlend, worldMeters );

		// Convert vertex colors from sRGB to linear space before using as weights.
		float3 vertex = SrgbGammaToLinear( i.Varyings.Color.rgb );
		// A missing colour stream has alpha 0; fall back to an even mix instead of green.
		if ( i.Varyings.Color.a < 0.5 ) vertex = float3( 1, 1, 1 );
		float3 weights = UseVertexColors ? vertex : float3( 1, 1, 1 );
		if ( UseSplatmap )
		{
			float2 uvSplat = i.Uv * SplatmapTransform.xy + SplatmapTransform.zw;
			weights *= i.Sample( Splatmap, uvSplat ).rgb;
		}
		// Biases are powers of two so they shift channels by octaves rather than add up.
		weights *= exp2( float3( RedBias, GreenBias, BlueBias ) );
		if ( UseAlphaMask ) weights *= float3( red.a, green.a, blue.a );
		if ( UseVerticalBias ) weights.g *= smoothstep( 0.1, 0.6, i.Normal.z );

		// Blend depth sharpens or softens the transitions between channels.
		weights = max( weights, 0.0001 );
		float sharpness = clamp( 1 + Depth * (BlendPower > 0 ? BlendPower * 0.25 : 4), 1, 8 );
		weights = pow( weights, (float3)sharpness );
		weights /= max( weights.r + weights.g + weights.b, 0.0001 );

		float3 albedo = (red.rgb * weights.r + green.rgb * weights.g + blue.rgb * weights.b) * Color.rgb;
		if ( UseMixColors ) albedo *= lerp( float3( 1, 1, 1 ), saturate( vertex * 3 ), 0.35 );

		o.Albedo = albedo;
		o.Opacity = 1;
		o.AlphaTestReference = AlphaTestReference;
		o.Roughness = 1 - Smoothness;
		o.Metalness = 0;
		if ( NormalStrength != 0 )
		{
			float4 packed = i.Sample( Normal, i.Uv );
			float3 n = ComputeNormalFromRGTexture( float2( packed.r * packed.a, packed.g ) );
			n.xy *= NormalStrength;
			o.Normal = i.ToWorld( normalize( n ) );
		}
	}
}
