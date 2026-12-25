using System.Buffers.Binary;
using System.Text;

namespace Unity;

/// <summary>Prefer the fields shipped in a bundle. Player builds can strip the trees, leaving just the editor version.</summary>
internal sealed class Layout
{
	readonly int major;
	readonly int minor;
	readonly Dictionary<ClassId, HashSet<string>> fields = [];
	readonly Dictionary<ClassId, TypeNode> trees = [];

	// Unity's built-in common-string table, for the entries used by ParticleSystem and ParticleSystemRenderer trees.
	static readonly Dictionary<int, string> CommonStrings = new()
	{
		[19] = "AnimationCurve",
		[49] = "Array",
		[55] = "Base",
		[60] = "BitField",
		[76] = "bool",
		[86] = "ColorRGBA",
		[106] = "data",
		[161] = "float",
		[222] = "int",
		[299] = "m_Curve",
		[349] = "m_Enabled",
		[374] = "m_GameObject",
		[548] = "PPtr<Component>",
		[564] = "PPtr<GameObject>",
		[581] = "PPtr<Material>",
		[633] = "PPtr<Object>",
		[659] = "PPtr<Sprite>",
		[702] = "PPtr<Texture2D>",
		[718] = "PPtr<Transform>",
		[795] = "size",
		[800] = "SInt16",
		[814] = "SInt64",
		[907] = "UInt16",
		[928] = "UInt8",
		[934] = "unsigned int",
		[981] = "vector",
		[988] = "Vector2f",
		[997] = "Vector3f",
		[1006] = "Vector4f",
		[1042] = "Gradient"
	};

	internal TypeNode Tree( ClassId type ) => trees.TryGetValue( type, out var tree ) ? tree : null;

	public Layout( string version )
	{
		var parts = version.Split( '.' );
		if ( parts.Length < 2 || !int.TryParse( parts[0], out major ) || !int.TryParse( parts[1], out minor ) )
			throw new InvalidDataException( $"Invalid Unity version '{version}'." );
	}

	public void ReadTree( ClassId type, ObjectReader reader )
	{
		int count = reader.Count( 32 );
		int length = reader.Int32();
		var nodes = reader.Take( count * 32 );
		var strings = reader.Take( length );
		if ( type is ClassId.ParticleSystem or ClassId.ParticleSystemRenderer )
		{
			var tree = TryParseTree( nodes, strings, count );
			if ( tree is not null ) trees[type] = tree;
		}

		if ( type is not (ClassId.Texture2D or ClassId.Cubemap or ClassId.Mesh or ClassId.MeshRenderer
			or ClassId.SkinnedMeshRenderer or ClassId.Rigidbody) && !ColliderData.Is( type ) ) return;

		// Format 22 nodes are 32 bytes. Only top-level, type-specific names are needed here.
		var names = fields[type] = [];
		for ( int i = 0; i < count; i++ )
		{
			var node = nodes[(i * 32)..];
			if ( node[2] != 1 ) continue;
			int offset = BinaryPrimitives.ReadInt32LittleEndian( node[8..] );
			if ( offset < 0 ) continue; // Unity's common string table
			int end = offset < strings.Length ? strings[offset..].IndexOf( (byte)0 ) : -1;
			if ( end < 0 ) throw new InvalidDataException( "Invalid Unity type tree string." );
			names.Add( Encoding.UTF8.GetString( strings.Slice( offset, end ) ) );
		}
	}

	static TypeNode TryParseTree( ReadOnlySpan<byte> nodes, ReadOnlySpan<byte> strings, int count )
	{
		var open = new List<(TypeNode Node, List<TypeNode> Children)>();
		TypeNode root = null;
		for ( int i = 0; i < count; i++ )
		{
			var raw = nodes.Slice( i * 32, 32 );
			int level = raw[2];
			string type = TypeString( strings, BinaryPrimitives.ReadInt32LittleEndian( raw[4..] ) );
			string name = TypeString( strings, BinaryPrimitives.ReadInt32LittleEndian( raw[8..] ) );
			if ( type is null || name is null ) return null;

			var node = new TypeNode( type, name, BinaryPrimitives.ReadInt32LittleEndian( raw[20..] ),
				BinaryPrimitives.ReadInt32LittleEndian( raw[12..] ) );
			while ( open.Count > level )
			{
				var close = open[^1];
				close.Node.Children = close.Children.ToArray();
				open.RemoveAt( open.Count - 1 );
			}

			if ( level == 0 )
			{
				if ( root is not null || open.Count != 0 )
					throw new InvalidDataException( "Invalid Unity type tree root." );
				root = node;
			}
			else
			{
				if ( open.Count != level )
					throw new InvalidDataException( "Invalid Unity type tree hierarchy." );
				open[^1].Children.Add( node );
			}
			open.Add( (node, []) );
		}

		while ( open.Count > 0 )
		{
			var close = open[^1];
			close.Node.Children = close.Children.ToArray();
			open.RemoveAt( open.Count - 1 );
		}
		if ( root is null ) throw new InvalidDataException( "Unity type tree has no nodes." );
		return root;
	}

	static string TypeString( ReadOnlySpan<byte> strings, int value )
	{
		if ( (value & unchecked( (int)0x80000000 )) != 0 )
			return CommonStrings.TryGetValue( value & 0x7fffffff, out var common ) ? common : null;
		int end = value >= 0 && value < strings.Length ? strings[value..].IndexOf( (byte)0 ) : -1;
		if ( end < 0 ) throw new InvalidDataException( "Invalid Unity type tree string." );
		return Encoding.UTF8.GetString( strings.Slice( value, end ) );
	}

	bool AtLeast( int year, int update = 0 ) => major > year || major == year && minor >= update;

	bool Has( ClassId type, string field, bool fallback ) =>
		fields.TryGetValue( type, out var names ) ? names.Contains( field ) : fallback;

	public int TextureFlags( ClassId type ) => Has( type, "m_DownscaleFallback", !AtLeast( 6000, 3 ) ) ? 8 : 4;
	public bool HasMipGroup( ClassId type ) => Has( type, "m_MipmapLimitGroupName", AtLeast( 2022, 2 ) );
	public bool HasCookingOptions => Has( ClassId.Mesh, "m_CookingOptions", AtLeast( 2022, 1 ) );
	public bool HasLayerOverrides( ClassId type ) => Has( type, "m_IncludeLayers", AtLeast( 2022, 2 ) );
	public bool HasMaskInteraction => Has( ClassId.SkinnedMeshRenderer, "m_MaskInteraction", AtLeast( 6000 ) );
	public int RendererFlags( ClassId type )
	{
		if ( Has( type, "m_ForceMeshLod", AtLeast( 6000, 2 ) ) ) return 24;
		return Has( type, "m_SmallMeshCulling", AtLeast( 6000 ) ) ? 16 : 12;
	}
}
