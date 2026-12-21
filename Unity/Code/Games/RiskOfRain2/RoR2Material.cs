namespace Unity.RiskOfRain2;

/// <summary>Builds s&box materials that approximate Risk of Rain 2's Hopoo shaders.</summary>
internal static class RoR2Material
{
	// Triplanar Terrain Blend is the only Hopoo shader with a red channel split into top and side maps.
	static bool IsTerrainBlend( MaterialData data ) => HasTexture( data, "_RedChannelTopTex" ) || HasTexture( data, "_RedChannelSideTex" );

	static bool HasTexture( MaterialData data, string slot ) => data.Textures.TryGetValue( slot, out var texture ) && !texture.Texture.IsNull;

	// SpeedTree leaves/fronds, Hopoo cutout, grass cards, and treeline billboards don't use Unity's _ALPHATEST_ON keyword.
	static bool IsGrass( MaterialData data ) =>
		data.Colors.ContainsKey( "_WindVector" ) && data.Floats.ContainsKey( "_VertexOffsetStrength" );

	static bool IsCutout( MaterialData data )
	{
		if ( data.Keywords.Contains( "CUTOUT" ) || data.Float( "_EnableCutout" ) != 0 ) return true;
		if ( data.Keywords.Contains( "GEOM_TYPE_LEAF" ) || data.Keywords.Contains( "GEOM_TYPE_FROND" ) ) return true;
		if ( IsGrass( data ) ) return true;
		float cutoff = data.Float( "_Cutoff", 0.5f );
		return data.Float( "_Cull", 2 ) == 0 && cutoff is > 0 and < 0.5f && data.Floats.ContainsKey( "_AlphaBoost" );
	}

	// HGStandard's binary blend paints a second albedo over the main one with vertex colours.
	static bool IsBinaryBlend( MaterialData data ) =>
		!IsTerrainBlend( data ) && ( data.Keywords.Contains( "BINARYBLEND" ) || data.Float( "_BinaryBlendOn" ) != 0 )
		&& ( HasTexture( data, "_MainTex" ) || HasTexture( data, "_SnowTex" ) );

	static bool IsWater( MaterialData data ) => data.Colors.ContainsKey( "_Scroll" ) && HasTexture( data, "_Normal1Tex" );

	static bool IsFoam( MaterialData data ) => data.Colors.ContainsKey( "_TintColor" ) && HasTexture( data, "_Cloud1Tex" );

	public static Material Create( GameMount mount, string path, MaterialData data )
	{
		Material material;
		if ( IsTerrainBlend( data ) ) material = CreateTerrainBlend( mount, path, data );
		else if ( IsWater( data ) ) material = CreateWater( mount, path, data );
		else if ( IsFoam( data ) ) material = CreateFoam( mount, path, data );
		else if ( IsBinaryBlend( data ) ) material = CreateBinaryBlend( mount, path, data );
		else if ( IsCutout( data ) ) material = CreateCutout( mount, path, data );
		else if ( data.Colors.ContainsKey( "_EmColor" ) ) material = StandardMaterial.Create( mount, path, data );
		else return null;

		// The terrain shader has no emissive input; other Hopoo shaders use EmColor rather than Unity's _EmissionColor.
		if ( material is not null && material.ShaderName != "shaders/unity/ror2_terrain.shader" ) ApplyEmission( mount, material, data );
		return material;
	}

	static Material CreateCutout( GameMount mount, string path, MaterialData data )
	{
		var material = StandardMaterial.Create( mount, path, data );
		material.SetFeature( "F_ALPHA_TEST", 1 );
		// SpeedTree quads and Hopoo cards are two-sided; branches with _Cull 2 stay one-sided.
		bool twoSided = data.Float( "_Cull", 2 ) == 0 || IsGrass( data ) || data.Floats.ContainsKey( "_WindQuality" );
		material.SetFeature( "F_RENDER_BACKFACES", twoSided ? 1 : 0 );
		material.Set( "g_flAlphaTestReference", data.Float( "_Cutoff", 0.5f ) );
		return material;
	}

	static void ApplyEmission( GameMount mount, Material material, MaterialData data )
	{
		var emission = data.Color( "_EmColor", Color.Black );
		if ( emission.r + emission.g + emission.b <= 0 ) return;
		material.Set( "g_vEmissionColor", (Vector4)(emission * data.Float( "_EmPower", 1 )) );
		if ( !StandardMaterial.SetTexture( material, mount, "g_tEmission", data, "_EmTex" ) )
			StandardMaterial.SetTexture( material, mount, "g_tEmission", data, "_GreenChannelTex" );
	}

	static Material CreateWater( GameMount mount, string path, MaterialData data )
	{
		var material = Material.Create( path, "shaders/unity/standard.shader" );
		material.Set( "g_bWater", true );
		material.SetFeature( "F_TRANSLUCENT", 1 );
		material.SetFeature( "F_RENDER_BACKFACES", 1 );
		var color = data.Color( "_Color", Color.White );
		material.Set( "g_vMainColor", color );
		material.Set( "g_vDepthColor", (Vector4)(color * 0.5f) );
		StandardMaterial.SetTexture( material, mount, "g_tNormal", data, "_Normal1Tex" );
		material.Set( "g_flNormalStrength", data.Float( "_NormalStrength", 1 ) );
		material.Set( "g_flRoughness", 1 - data.Float( "_Smoothness", 1 ) );
		return material;
	}

	static Material CreateFoam( GameMount mount, string path, MaterialData data )
	{
		var material = StandardMaterial.Create( mount, path, data );
		material.Set( "g_bUnlit", true );
		material.SetFeature( "F_TRANSLUCENT", 1 );
		material.SetFeature( "F_ALPHA_TEST", 0 );
		StandardMaterial.SetTexture( material, mount, "g_tColor", data, "_Cloud1Tex" );
		return material;
	}

	static Material CreateBinaryBlend( GameMount mount, string path, MaterialData data )
	{
		var material = Material.Create( path, "shaders/unity/ror2_standard.shader" );
		material.SetFeature( "F_ALPHA_TEST", data.Keywords.Contains( "CUTOUT" ) || data.Float( "_EnableCutout" ) != 0 ? 1 : 0 );
		material.SetFeature( "F_RENDER_BACKFACES", data.Float( "_Cull", 2 ) == 0 ? 1 : 0 );

		StandardMaterial.SetTexture( material, mount, "g_tMain", data, "_MainTex" );
		SetTransform( material, data, "_MainTex", "g_vMainTransform" );
		StandardMaterial.SetTexture( material, mount, "g_tSnow", data, "_SnowTex" );
		SetTransform( material, data, "_SnowTex", "g_vSnowTransform" );
		StandardMaterial.SetTexture( material, mount, "g_tNormal", data, "_NormalTex" );

		bool triplanar = data.Keywords.Contains( "TRIPLANAR" ) || data.Float( "_TriplanarOn" ) != 0;
		material.Set( "g_bTriplanar", triplanar );
		material.Set( "g_bHasSnow", HasTexture( data, "_SnowTex" ) );
		material.Set( "g_bUseVertexColors", data.Keywords.Contains( "USE_VERTEX_COLORS" ) || data.Float( "_ColorsOn" ) != 0 || data.Float( "_VertexColorOn" ) != 0 );
		material.Set( "g_flTextureFactor", triplanar ? data.Float( "_TriplanarTextureFactor", data.Float( "_TextureFactor", 1 ) ) : 1 );
		material.Set( "g_vColor", (Vector4)data.Color( "_Color", Color.White ) );
		material.Set( "g_flSnowBias", data.Float( "_SnowBias" ) );
		material.Set( "g_flDepth", data.Float( "_Depth", 0.2f ) );
		material.Set( "g_flNormalStrength", HasTexture( data, "_NormalTex" ) ? data.Float( "_NormalStrength", 1 ) : 0 );
		material.Set( "g_flSmoothness", data.Float( "_Smoothness" ) );
		material.Set( "g_flAlphaTestReference", data.Float( "_Cutoff", 0.5f ) );
		return material;
	}

	static void SetTransform( Material material, MaterialData data, string slot, string name )
	{
		var transform = new Vector4( 1, 1, 0, 0 );
		if ( data.Textures.TryGetValue( slot, out var texture ) )
			transform = new( texture.Scale.x, texture.Scale.y, texture.Offset.x, texture.Offset.y );
		material.Set( name, transform );
	}

	static Material CreateTerrainBlend( GameMount mount, string path, MaterialData data )
	{
		bool Has( string keyword ) => data.Keywords.Contains( keyword );
		var material = Material.Create( path, "shaders/unity/ror2_terrain.shader" );
		bool cutout = Has( "CUTOUT" ) || data.Float( "_EnableCutout" ) != 0;
		material.SetFeature( "F_ALPHA_TEST", cutout ? 1 : 0 );
		material.SetFeature( "F_RENDER_BACKFACES", data.Float( "_Cull", 2 ) == 0 ? 1 : 0 );

		SetChannel( mount, material, data, "RedTop", "_RedChannelTopTex" );
		SetChannel( mount, material, data, "RedSide", "_RedChannelSideTex" );
		SetChannel( mount, material, data, "Green", "_GreenChannelTex" );
		SetChannel( mount, material, data, "Blue", "_BlueChannelTex" );
		SetChannel( mount, material, data, "Splatmap", "_SplatmapTex" );

		bool hasNormal = HasTexture( data, "_NormalTex" );
		StandardMaterial.SetTexture( material, mount, "g_tNormal", data, "_NormalTex" );
		material.Set( "g_flNormalStrength", hasNormal ? data.Float( "_NormalStrength", 1 ) : 0 );

		material.Set( "g_vColor", (Vector4)data.Color( "_Color", Color.White ) );
		material.Set( "g_flTextureFactor", data.Float( "_TextureFactor", 0.04f ) );
		material.Set( "g_flRedBias", data.Float( "_RedChannelBias" ) );
		material.Set( "g_flGreenBias", data.Float( "_GreenChannelBias" ) );
		material.Set( "g_flBlueBias", data.Float( "_BlueChannelBias" ) );
		material.Set( "g_flTopBias", data.Float( "_TopBias", 1 ) );
		material.Set( "g_flDepth", data.Float( "_Depth", 0.2f ) );
		material.Set( "g_flBlendPower", data.Float( "_BlendPower" ) );
		material.Set( "g_flSmoothness", data.Float( "_Smoothness" ) );
		material.Set( "g_flSpecularStrength", data.Float( "_SpecularStrength" ) );
		material.Set( "g_flSpecularExponent", data.Float( "_SpecularExponent", 1 ) );
		material.Set( "g_flAlphaTestReference", data.Float( "_Cutoff", 0.5f ) );
		material.Set( "g_bUseVertexColors", Has( "USE_VERTEX_COLORS" ) || data.Float( "_ColorsOn" ) != 0 );
		material.Set( "g_bUseAlphaMask", Has( "USE_ALPHA_AS_MASK" ) || data.Float( "_MaskOn" ) != 0 );
		material.Set( "g_bUseVerticalBias", Has( "USE_VERTICAL_BIAS" ) || data.Float( "_VerticalBiasOn" ) != 0 );
		material.Set( "g_bUseMixColors", Has( "MIX_VERTEX_COLORS" ) || data.Float( "_MixColorsOn" ) != 0 );
		material.Set( "g_bUseSplatmap", HasTexture( data, "_SplatmapTex" ) );
		return material;
	}

	static void SetChannel( GameMount mount, Material material, MaterialData data, string name, string slot )
	{
		StandardMaterial.SetTexture( material, mount, $"g_t{name}", data, slot );
		SetTransform( material, data, slot, $"g_v{name}Transform" );
	}
}
