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

	const float M = Space.Scale;

	// Minimal parity exceptions not reproduced by the generic Unity-to-s&box particle mapping.
	// These only adjust matched systems; they are not selection rules.
	static readonly Dictionary<(string Name, string Material), Action<UnityAmbientParticles>> AmbientOverrides = new()
	{
		[("Rain", "matRain")] = p => p.StretchTime = 0.05f,
		[("GiantDust?", "matWPCameraDustBig")] = p =>
		{
			// The serialized startSize is constant 20 m; the verified preset look is 0.6-20 m.
			p.Size = new( 0.6f * M, 20f * M );
			p.ConeNear = 100f * M;
			p.ConeAngle = 5.71f;
		}
	};

	internal override void AddAmbientParticles( SceneNode node, ObjectRef particleSystem, GameObject parent )
	{
		var inspection = ParticleSystemData.Inspect( particleSystem );
		if ( inspection.Summary is not { } summary )
		{
			Log.Info( $"[RoR2 particles] skipped {node}: {inspection.Failure}" );
			return;
		}
		// Active-on-path is guaranteed by map traversal; serialized looping and play-on-awake select the rest.
		if ( !summary.IsAmbient ) return;
		if ( inspection.Data is not { } data )
		{
			Log.Info( $"[RoR2 particles] skipped {node}: {inspection.Failure}" );
			return;
		}

		int systemCount = 0;
		int rendererCount = 0;
		ObjectRef rendererRef = default;
		foreach ( var component in node.Components )
		{
			if ( component.Class == ClassId.ParticleSystem ) systemCount++;
			else if ( component.Class == ClassId.ParticleSystemRenderer )
			{
				rendererCount++;
				rendererRef = component;
			}
		}
		if ( systemCount != 1 || rendererCount != 1 )
		{
			Log.Info( $"[RoR2 particles] skipped {node}: {systemCount} ParticleSystem and {rendererCount} ParticleSystemRenderer components on node" );
			return;
		}

		var rendererData = new ParticleRendererData( rendererRef );
		if ( rendererData.Materials.Length == 0 || rendererData.Materials[0].IsNull )
		{
			Log.Info( $"[RoR2 particles] skipped {node}: renderer has no material" );
			return;
		}

		var materialRef = rendererData.Materials[0];
		var materialName = materialRef.Name;
		var material = ParticleMaterial.Resolve( this, new MaterialData( materialRef.Open() ) );
		if ( material is null )
		{
			Log.Info( $"[RoR2 particles] skipped {node} ({materialName}): missing _MainTex" );
			return;
		}

		// Weather systems under CameraRelative are mounted relative to the active camera.
		SceneNode cameraGroup = null;
		for ( var ancestor = node.Parent; ancestor is not null; ancestor = ancestor.Parent )
			if ( ancestor.Name == "CameraRelative" ) { cameraGroup = ancestor; break; }

		Transform transform;
		if ( cameraGroup is not null && System.Numerics.Matrix4x4.Invert( cameraGroup.World, out var inverse ) )
			(node.World * inverse).TryDecompose( out transform );
		else
			node.World.TryDecompose( out transform );

		var ignored = new List<string>();
		if ( !UnityParticleConverter.TryAnalyze( data, rendererData, ignored, out var conversion, out var blocker ) )
		{
			Log.Info( $"[RoR2 particles] skipped {node} ({materialName}): {blocker}" );
			return;
		}

		var particles = UnityParticleConverter.Create(
			node, data, conversion, material.Value, transform, parent, ignored );

		var key = (node.Name, materialName);
		if ( AmbientOverrides.TryGetValue( key, out var applyOverrides ) )
			applyOverrides( particles );

		var go = particles.GameObject;
		if ( cameraGroup is not null )
		{
			var follow = go.AddComponent<UnityCameraRelative>();
			follow.OffsetPosition = transform.Position;
			follow.OffsetRotation = transform.Rotation;
		}

		particles.Build();
		go.Enabled = true;
	}
}
