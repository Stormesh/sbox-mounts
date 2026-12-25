namespace Unity;

/// <summary>Walks a serialized Unity object using its embedded type tree, matching Unity's field alignment.</summary>
internal static class TypeTreeReader
{
	public static TypeValue Read( ObjectReader reader, TypeNode root ) => ReadNode( reader, root );

	static TypeValue ReadNode( ObjectReader reader, TypeNode node )
	{
		bool align = node.IsAligned;
		TypeValue value;

		if ( node.Type == "string" )
		{
			value = TypeValue.FromPrimitive( reader.String() );
		}
		else if ( node.Type == "TypelessData" )
		{
			value = TypeValue.FromPrimitive( reader.Bytes() );
		}
		else if ( IsFixedPrimitive( node.Type ) )
		{
			value = TypeValue.FromPrimitive( ReadPrimitive( reader, node.Type ) );
		}
		else if ( node.Children.Length > 0 && node.Children[0].Type == "Array" )
		{
			var array = node.Children[0];
			if ( array.IsAligned ) align = true;
			if ( array.Children.Length < 2 )
				throw new InvalidDataException( $"Unity type tree array '{node.Name}' has no element type." );

			int count = reader.Int32();
			if ( count < 0 || count > reader.Remaining )
				throw new InvalidDataException( $"Unity type tree array '{node.Name}' has an invalid length of {count}." );

			var subtype = array.Children[1];
			var items = new TypeValue[count];
			if ( subtype.IsAligned && IsFixedPrimitive( subtype.Type ) )
			{
				// Bulk primitive arrays align once after the whole array, not after each element.
				for ( int i = 0; i < count; i++ )
					items[i] = TypeValue.FromPrimitive( ReadPrimitive( reader, subtype.Type ) );
				reader.Align();
			}
			else
			{
				for ( int i = 0; i < count; i++ )
					items[i] = ReadNode( reader, subtype );
				if ( subtype.IsAligned ) reader.Align();
			}
			value = TypeValue.FromItems( items );
		}
		else if ( node.Children.Length > 0 )
		{
			var fields = new Dictionary<string, TypeValue>( node.Children.Length );
			foreach ( var child in node.Children )
				fields[child.Name] = ReadNode( reader, child );
			value = TypeValue.FromFields( fields );
		}
		else if ( node.ByteSize > 0 )
		{
			// Unknown fixed-size leaves still consume their bytes so later fields stay aligned.
			reader.Skip( node.ByteSize );
			value = TypeValue.Unknown();
		}
		else
		{
			throw new NotSupportedException( $"Unsupported Unity type-tree leaf '{node.Type}' ({node.Name})." );
		}

		if ( align ) reader.Align();
		return value;
	}

	static bool IsFixedPrimitive( string type ) => type is
		"SInt8" or "UInt8" or "char" or "bool"
		or "short" or "SInt16" or "unsigned short" or "UInt16"
		or "int" or "SInt32" or "unsigned int" or "UInt32" or "Type*"
		or "long long" or "SInt64" or "unsigned long long" or "UInt64" or "FileSize"
		or "float" or "double";

	static object ReadPrimitive( ObjectReader reader, string type ) => type switch
	{
		"SInt8" => unchecked( (sbyte)reader.Byte() ),
		"UInt8" or "char" => reader.Byte(),
		"bool" => reader.Bool(),
		"short" or "SInt16" => reader.Int16(),
		"unsigned short" or "UInt16" => reader.UInt16(),
		"int" or "SInt32" => reader.Int32(),
		"unsigned int" or "UInt32" or "Type*" => reader.UInt32(),
		"long long" or "SInt64" => reader.Int64(),
		"unsigned long long" or "UInt64" or "FileSize" => reader.UInt64(),
		"float" => reader.Single(),
		"double" => reader.Double(),
		_ => throw new NotSupportedException( $"Unsupported Unity type-tree primitive '{type}'." )
	};
}
