namespace Unity.RiskOfRain2;

public sealed partial class Mount : GameMount
{
	public override string Ident => "ror2";
	public override string Title => "Risk of Rain 2";
	public override long? SteamAppId => 632360;
	protected override string DataFolder => "Risk of Rain 2_Data";

	const string BundleFolder = "StreamingAssets/aa/StandaloneWindows64";

	static readonly string[] StagePrefixes = ["ror2-base-", "ror2-dlc1-", "ror2-dlc2-", "ror2-dlc3-", "ror2-dlc4-"];
	readonly List<BundledScene> scenes = [];

	internal override IEnumerable<BundledScene> BundledScenes() => scenes;

	internal override bool IsMap( string scene ) => scene switch
	{
		"intro" or "outro" or "voidoutro" or "lobby" or "title" or "splash" or "loadingbasic" or "logbook" => false,
		"ror2-dlc1" or "ror2-testingscene" or "artreview" or "soul_perftest" or "testotherbrother" => false,
		_ when scene.StartsWith( "ror2-junk-", StringComparison.OrdinalIgnoreCase )
			|| scene.StartsWith( "ror2-dev-", StringComparison.OrdinalIgnoreCase ) => false,
		_ => true
	};

	// Player spawns in RoR2 scenes are the SurvivorPodSpawnPoint objects carrying the SpawnPoint script.
	internal override bool IsPlayerStart( SceneNode node ) => HasScript( node, "SpawnPoint" );

	// RoR2 is built in linear color space, so stored material and light colours are already linear.
	internal override bool LinearColorSpace => true;

	// RoR2 disables its survivor pod meshes at runtime; don't bake them into the mounted map.
	internal override bool IsHidden( SceneNode node )
	{
		if ( base.IsHidden( node ) ) return true;
		if ( HasScript( node, "DisableOnStart" ) ) return true;
		// RoR2's wake-altar placeholders and visualizer spheres use editor-only temporary materials.
		return UsesEditorTemporaryMaterial( node );
	}

	bool UsesEditorTemporaryMaterial( SceneNode node )
	{
		foreach ( var component in node.Components )
		{
			if ( component.Class is not (ClassId.MeshRenderer or ClassId.SkinnedMeshRenderer) ) continue;
			foreach ( var material in new RendererData( component ).Materials )
				if ( !material.IsNull && Path.GetFileName( PathOf( material ) ?? "" ).StartsWith( "matEditorTemporary", StringComparison.OrdinalIgnoreCase ) )
					return true;
		}
		return false;
	}

	internal override Material CreateMaterial( string path, MaterialData data ) =>
		RoR2Material.Create( this, path, data ) ?? base.CreateMaterial( path, data );

	static bool HasScript( SceneNode node, string name )
	{
		foreach ( var component in node.Components )
			if ( component.Class == ClassId.MonoBehaviour && ScriptData.Read( component ).Name == name ) return true;
		return false;
	}

	internal override IEnumerable<string> BundleFiles( BaseFileSystem files )
	{
		Log.Info( $"RoR2 BundleFiles starting" );
		scenes.Clear();
		foreach ( var name in files.FindFile( $"{DataFolder}/{BundleFolder}", "*.bundle" ).Order( StringComparer.OrdinalIgnoreCase ) )
		{
			string scene = SceneName( name );
			string primary = null;
			foreach ( var file in Data.AddBundle( files, $"{DataFolder}/{BundleFolder}/{name}" ) )
			{
				if ( scene is null )
				{
					yield return file;
					continue;
				}

				// A scene bundle holds one serialized file per scene plus a sharedAssets file.
				// Register every file for reference resolution; index shared assets and only
				// the primary scene so alternate or test scenes don't become map or model content.
				if ( file.EndsWith( ".sharedAssets", StringComparison.OrdinalIgnoreCase ) )
				{
					yield return file;
				}
				else if ( primary is null )
				{
					primary = file;
					yield return file;
				}
			}
			if ( primary is not null ) scenes.Add( new( primary, scene ) );
		}
		Log.Info( $"RoR2 BundleFiles finished, scenes={scenes.Count}" );
	}

	static string SceneName( string bundle )
	{
		var file = Path.GetFileNameWithoutExtension( bundle );
		int end = file.IndexOf( "_scenes_all_", StringComparison.OrdinalIgnoreCase );
		if ( end < 0 ) return null;
		var name = file[..end];
		foreach ( var prefix in StagePrefixes )
			if ( name.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) )
				return name[prefix.Length..];
		return name;
	}

	// Blackbeach ambient particle systems, matched by GameObject name and particle material.
	// Values come from the scene's ParticleSystem modules; speeds/sizes are converted from Unity metres.
	sealed class AmbientPreset
	{
		public int MaxParticles;
		public float Rate;
		public Vector2 Lifetime;
		public Vector2 Speed;
		public Vector2 Size;
		public float[] SizeTimes = [0, 1];
		public float[] SizeValues = [1, 1];
		public float Gravity;
		public AmbientShape Shape;
		public Vector3 ShapeSize;
		public Vector3 ShapeOffset;
		public Rotation ShapeRotation = Rotation.Identity;
		public float SphereRadius;
		public Vector3 VelocityMin, VelocityMax;
		public Color ColorA = Color.White, ColorB = Color.White;
		public float[] AlphaTimes = [0, 1];
		public float[] AlphaValues = [1, 1];
		public bool PreWarm;
		public bool FaceVelocity, VelocityStretch;
		public float StretchTime = 0.1f;
		public Vector2 StartRotation;
		public Vector2 RotationSpeed;
		public float ConeNear, ConeAngle;
		public bool BoxOnEdge;
	}

	const float M = Space.Scale;

	static readonly Dictionary<(string Name, string Material), AmbientPreset> AmbientPresets = new()
	{
		[("Rain", "matRain")] = new()
		{
			MaxParticles = 1000,
			Rate = 30,
			Lifetime = new( 0.2f, 0.2f ),
			Size = new( 0.05f * M, 0.05f * M ),
			Gravity = 9.81f * M,
			Shape = AmbientShape.Box,
			ShapeSize = new( 37f * M, 36.4f * M, 1f * M ),
			VelocityMin = new( 0, 0, -300f * M ),
			VelocityMax = new( 0, 0, -300f * M ),
			ColorA = new( 0.233f, 0.239f, 0.245f, 1 ),
			ColorB = new( 0.06f, 0.076f, 0.094f, 1 ),
			AlphaTimes = [0, 1],
			AlphaValues = [0.388f, 0.482f],
			FaceVelocity = true,
			VelocityStretch = true,
			StretchTime = 0.05f
		},
		[("Dust", "matGenericWeatherDust")] = new()
		{
			MaxParticles = 200,
			Rate = 15,
			Lifetime = new( 3, 5 ),
			Size = new( 0.05f * M, 0.1f * M ),
			Shape = AmbientShape.Box,
			ShapeSize = new( 45f * M, 45f * M, 6.9f * M ),
			ShapeOffset = new( 0, 0, -0.98f * M ),
			VelocityMin = new( -1.145f * M, -1.033f * M, -0.1f * M ),
			VelocityMax = new( -0.5f * M, -0.5f * M, 0.1f * M ),
			ColorA = new( 0.143f, 0.627f, 0.868f, 0.565f ),
			ColorB = new( 0.247f, 0.582f, 0.679f, 1 ),
			AlphaTimes = [0, 0.015f, 0.459f, 1],
			AlphaValues = [0, 0, 1, 0],
			StartRotation = new( 0, 360 ),
			RotationSpeed = new( 45, 360 )
		},
		[("GiantDust?", "matWPCameraDustBig")] = new()
		{
			MaxParticles = 10,
			Rate = 4,
			Lifetime = new( 1, 2 ),
			Speed = new( 20f * M, 20f * M ),
			Size = new( 0.6f * M, 20f * M ),
			Shape = AmbientShape.Cone,
			ShapeOffset = new( 40f * M, 0, 0 ),
			ShapeRotation = Rotation.FromAxis( Vector3.Right, 180f ),
			ConeNear = 100f * M,
			ConeAngle = 5.71f,
			ColorA = new( 1, 1, 1, 0.455f ),
			ColorB = Color.White,
			AlphaTimes = [0, 0.512f, 1],
			AlphaValues = [0, 1, 0],
			StartRotation = new( 0, 360 ),
			RotationSpeed = new( -10, 10 )
		},
		[("Big Distant Clouds", "matBBLowFog")] = new()
		{
			MaxParticles = 20,
			Rate = 2,
			Lifetime = new( 12, 20 ),
			Size = new( 100f * M, 450f * M ),
			Shape = AmbientShape.Box,
			// The node's scale is kept on the transform, so this is the unscaled shape size.
			ShapeSize = new( 456f * M, 288f * M, 176f * M ),
			BoxOnEdge = true,
			VelocityMin = new( 2.067f * M, -3f * M, 0 ),
			VelocityMax = new( 3f * M, -2.067f * M, 0 ),
			ColorA = new( 0.478f, 0.522f, 0.671f, 0.565f ),
			ColorB = new( 0.477f, 0.522f, 0.67f, 1 ),
			AlphaTimes = [0, 0.015f, 0.459f, 1],
			AlphaValues = [0, 0, 1, 0],
			PreWarm = true
		},
		[("Fire", "matFirePillarParticle")] = new()
		{
			MaxParticles = 1000,
			Rate = 40,
			Lifetime = new( 0.2f, 0.3f ),
			Size = new( 1f * M, 3f * M ),
			SizeTimes = [0, 1],
			SizeValues = [0, 1],
			Shape = AmbientShape.Sphere,
			SphereRadius = 0.39f * M,
			// Unity left-handed +Y up converts to s&box right-handed +Z up.
			VelocityMin = new( 0, 0, 0.4f * M ),
			VelocityMax = new( 0, 0, 0.4f * M ),
			AlphaTimes = [0, 1],
			AlphaValues = [1, 0],
			StartRotation = new( 0, 360 )
		}
	};

	internal override void AddAmbientParticles( SceneNode node, GameObject parent )
	{
		// Only the persistent weather and rescue-ship fire systems are converted; geyser, remaining ship and combat VFX are skipped.
		var rendererRef = node.Component( ClassId.ParticleSystemRenderer );
		if ( rendererRef.IsNull ) return;

		var rendererData = new ParticleRendererData( rendererRef );
		if ( rendererData.Materials.Length == 0 ) return;

		var materialRef = rendererData.Materials[0];
		if ( materialRef.IsNull ) return;

		if ( !AmbientPresets.TryGetValue( (node.Name, materialRef.Name), out var preset ) ) return;

		var materialData = new MaterialData( materialRef.Open() );
		var texture = LoadTexture( materialData.Texture( "_MainTex" ) );
		if ( texture is null ) return;

		// Rain, Dust and GiantDust? live under CameraRelative in the scene and follow the active camera.
		SceneNode cameraGroup = null;
		for ( var ancestor = node.Parent; ancestor is not null; ancestor = ancestor.Parent )
			if ( ancestor.Name == "CameraRelative" ) { cameraGroup = ancestor; break; }

		Transform transform;
		if ( cameraGroup is not null && System.Numerics.Matrix4x4.Invert( cameraGroup.World, out var inverse ) )
			(node.World * inverse).TryDecompose( out transform );
		else
			node.World.TryDecompose( out transform );

		var go = new GameObject( false, node.Name )
		{
			Parent = parent,
			WorldTransform = transform
		};
		go.AddComponent<UnityAmbientParticles>();
		var particles = go.GetComponent<UnityAmbientParticles>( true );

		particles.MaxParticles = preset.MaxParticles;
		particles.Rate = preset.Rate;
		particles.Lifetime = preset.Lifetime;
		particles.Speed = preset.Speed;
		particles.Size = preset.Size;
		particles.SizeTimes = preset.SizeTimes;
		particles.SizeValues = preset.SizeValues;
		particles.Gravity = preset.Gravity;
		particles.Shape = preset.Shape;
		particles.ShapeSize = preset.ShapeSize;
		particles.ShapeOffset = preset.ShapeOffset;
		particles.ShapeRotation = preset.ShapeRotation;
		particles.SphereRadius = preset.SphereRadius;
		particles.VelocityMin = preset.VelocityMin;
		particles.VelocityMax = preset.VelocityMax;
		particles.ColorA = preset.ColorA;
		particles.ColorB = preset.ColorB;
		particles.AlphaTimes = preset.AlphaTimes;
		particles.AlphaValues = preset.AlphaValues;
		particles.PreWarm = preset.PreWarm;
		particles.FaceVelocity = preset.FaceVelocity;
		particles.VelocityStretch = preset.VelocityStretch;
		particles.StretchTime = preset.StretchTime;
		particles.StartRotation = preset.StartRotation;
		particles.RotationSpeed = preset.RotationSpeed;
		particles.ConeNear = preset.ConeNear;
		particles.ConeAngle = preset.ConeAngle;
		particles.BoxOnEdge = preset.BoxOnEdge;
		particles.Texture = texture;
		particles.Tint = materialData.Color( "_TintColor", Color.White );

		float src = materialData.Float( "_SrcBlend", 1 ), dst = materialData.Float( "_DstBlend", 0 );
		particles.Additive = src == 1 && dst == 1;
		particles.Opaque = dst == 0;

		particles.Build();

		if ( cameraGroup is not null )
		{
			var follow = go.AddComponent<UnityCameraRelative>();
			follow.OffsetPosition = transform.Position;
			follow.OffsetRotation = transform.Rotation;
		}
		go.Enabled = true;
	}
}
