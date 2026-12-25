namespace Unity;

internal readonly record struct ParticleMaterialStyle( Texture Texture, Color Tint, bool Additive, bool Opaque );

/// <summary>Reads the particle texture, tint and blend mode from a Unity material.</summary>
internal static class ParticleMaterial
{
	public static ParticleMaterialStyle? Resolve( GameMount mount, MaterialData data )
	{
		var texture = mount.LoadTexture( data.Texture( "_MainTex" ) );
		if ( texture is null ) return null;

		var tint = data.Color( "_TintColor", Color.White );
		float src = data.Float( "_SrcBlend", 1 );
		float dst = data.Float( "_DstBlend", 0 );
		return new( texture, tint, src == 1 && dst == 1, dst == 0 );
	}
}
