import sbox.surface.v1;

public struct RoR2StandardVaryings
{
	public float4 Color : COLOR0;
}

// Risk of Rain 2's Hopoo Games/Deferred/HGStandard: one albedo overlaid with a
// second one (the snow slot) where painted vertex colours say so. The trim sheets
// and rocks on blackbeach project their albedo in world space instead of UVs.
[Stream( Stream.Color )]
public struct RoR2Standard : ISurface
{
	typealias Varyings = RoR2StandardVaryings;
	[Feature, AlphaTest] bool AlphaTest;
	[Feature, TwoSided] bool RenderBackfaces;

	[Srgb, TextureAttribute( "RepresentativeTexture" )] Texture2D Main;
	[Srgb] Texture2D Snow;
	Texture2D Normal;

	float4 MainTransform = float4( 1, 1, 0, 0 );
	float4 SnowTransform = float4( 1, 1, 0, 0 );
	float4 Color = 1;
	float SnowBias;
	float Depth = 0.2;
	float TextureFactor = 0.04;
	bool Triplanar;
	bool HasSnow;
	bool UseVertexColors;
	float NormalStrength = 1;
	float Smoothness;
	float AlphaTestReference = 0.5;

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

		float2 uvMain = i.Uv * MainTransform.xy + MainTransform.zw;
		float4 main = Triplanar ? SampleTriplanar( i, Main, MainTransform, triBlend, worldMeters ) : i.Sample( Main, uvMain );

		// Vertex colours drive the blend; a missing colour stream is black (no overlay).
		float vertexGreen = i.Varyings.Color.a > 0.5 ? i.Varyings.Color.g : 0.0;
		if ( !UseVertexColors ) vertexGreen = 0.0;
		float snow = smoothstep( 0.5 - Depth, 0.5 + Depth, saturate( vertexGreen + SnowBias ) );
		snow *= HasSnow ? 1 : 0;
		float4 albedo = HasSnow ? lerp( main, i.Sample( Snow, i.Uv * SnowTransform.xy + SnowTransform.zw ), snow ) : main;

		o.Albedo = albedo.rgb * Color.rgb;
		o.Opacity = albedo.a;
		o.AlphaTestReference = AlphaTestReference;
		o.Roughness = 1 - Smoothness;
		o.Metalness = 0;
		if ( NormalStrength != 0 )
		{
			float4 packed = i.Sample( Normal, uvMain );
			float3 n = ComputeNormalFromRGTexture( float2( packed.r * packed.a, packed.g ) );
			n.xy *= NormalStrength;
			o.Normal = i.ToWorld( normalize( n ) );
		}
	}
}
