using System.Numerics;

namespace Unity;

/// <summary>Geometry that turns or moves together with the object it is built under, in that object's local space.</summary>
internal sealed class AnimatedGeometry
{
	sealed class Batch
	{
		public readonly List<Vertex> Vertices = [];
		public readonly List<int> Indices = [];
	}

	readonly Dictionary<(Material Material, bool Shadows), Batch> batches = [];

	public void Add( Vertex[] vertices, int[] indices, Material material, bool shadows )
	{
		if ( material is null || indices.Length == 0 ) return;
		if ( !batches.TryGetValue( (material, shadows), out var batch ) ) batches[(material, shadows)] = batch = new();
		batch.Vertices.AddRange( vertices );
		batch.Indices.AddRange( indices );
	}

	public void Build( GameObject parent, string path, List<Model> models )
	{
		foreach ( var ((material, shadows), batch) in batches )
		{
			var vertices = batch.Vertices.ToArray();
			var indices = batch.Indices.ToArray();
			var bounds = BBox.FromPoints( vertices.Select( v => v.Position ) );
			var mesh = new Mesh( material ) { Bounds = bounds };
			mesh.CreateVertexBuffer( vertices.Length, vertices );
			mesh.CreateIndexBuffer( indices.Length, indices );

			var model = Model.Builder.WithName( $"{path}/anim_{models.Count}" ).AddMesh( mesh ).Create();
			models.Add( model );
			var go = new GameObject( false, "Animated geometry" ) { Parent = parent };
			go.Tags.Add( "world" );
			var renderer = go.AddComponent<ModelRenderer>();
			renderer.Model = model;
			renderer.RenderType = shadows ? ModelRenderer.ShadowRenderType.On : ModelRenderer.ShadowRenderType.Off;
			go.Enabled = true;
		}
	}
}

/// <summary>A scene object that moves by itself, with the geometry that stays rigid inside it.</summary>
internal sealed class AnimatedGroup
{
	public GameObject Object { get; }
	public AnimatedGeometry Geometry { get; } = new();
	public Matrix4x4 InverseWorld { get; }

	public AnimatedGroup( SceneNode node, GameObject parent )
	{
		node.World.TryDecompose( out var transform );
		Object = new GameObject( false, node.Name ) { Parent = parent, WorldTransform = transform };
		InverseWorld = Matrix4x4.Invert( node.World, out var inverse ) ? inverse : Matrix4x4.Identity;
	}
}
