namespace Unity;

/// <summary>One node of a Unity type tree. Field order is the serialized object's order.</summary>
internal sealed class TypeNode
{
	public string Type { get; }
	public string Name { get; }
	public int Flags { get; }
	public int ByteSize { get; }
	public TypeNode[] Children { get; internal set; } = [];

	public TypeNode( string type, string name, int flags, int byteSize )
	{
		Type = type;
		Name = name;
		Flags = flags;
		ByteSize = byteSize;
	}

	public bool IsAligned => (Flags & 0x4000) != 0;
}

/// <summary>A serialized value read through a <see cref="TypeNode"/>. Only one of the three collections is set.</summary>
internal sealed class TypeValue
{
	public object Primitive { get; }
	public Dictionary<string, TypeValue> Fields { get; }
	public TypeValue[] Items { get; }

	TypeValue( object primitive, Dictionary<string, TypeValue> fields, TypeValue[] items )
	{
		Primitive = primitive;
		Fields = fields;
		Items = items;
	}

	public static TypeValue FromPrimitive( object value ) => new( value, null, null );
	public static TypeValue FromFields( Dictionary<string, TypeValue> fields ) => new( null, fields, null );
	public static TypeValue FromItems( TypeValue[] items ) => new( null, null, items );
	public static TypeValue Unknown() => new( null, null, null );

	public TypeValue Field( string name ) =>
		Fields is not null && Fields.TryGetValue( name, out var value ) ? value : null;

	public TypeValue Require( string name ) =>
		Field( name ) ?? throw new InvalidDataException( $"Unity type tree is missing field '{name}'." );

	public float Float() => Convert.ToSingle( Primitive );
	public int Int() => Convert.ToInt32( Primitive );
	public long Int64() => Convert.ToInt64( Primitive );
	public bool Bool() => Convert.ToBoolean( Primitive );

	public Vector3 Vector3() => new( Require( "x" ).Float(), Require( "y" ).Float(), Require( "z" ).Float() );

	public Color Color() => new(
		Require( "r" ).Float(), Require( "g" ).Float(), Require( "b" ).Float(), Require( "a" ).Float() );
}
