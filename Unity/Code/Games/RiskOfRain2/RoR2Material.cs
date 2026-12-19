namespace Unity.RiskOfRain2;

/// <summary>Builds s&amp;box materials that approximate Risk of Rain 2's Hopoo shaders.</summary>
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

	public static Material Create( GameMount mount, string path, MaterialData data )
	{
		if ( IsTerrainBlend( data ) ) return CreateTerrainBlend( mount, path, data );
		if ( IsCutout( data ) )
		{
			var material = StandardMaterial.Create( mount, path, data );
			material.SetFeature( "F_ALPHA_TEST", 1 );
			if ( IsGrass( data ) ) material.SetFeature( "F_RENDER_BACKFACES", 1 );
			material.Set( "g_flAlphaTestReference", data.Float( "_Cutoff", 0.5f ) );
			return material;
		}
		return null;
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

		material.Set( "g_vColor", data.Color( "_Color", Color.White ).ToLinear() );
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
		var transform = new Vector4( 1, 1, 0, 0 );
		if ( data.Textures.TryGetValue( slot, out var texture ) )
			transform = new( texture.Scale.x, texture.Scale.y, texture.Offset.x, texture.Offset.y );
		material.Set( $"g_v{name}Transform", transform );
	}
}
