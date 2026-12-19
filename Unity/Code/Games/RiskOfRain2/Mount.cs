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
}
