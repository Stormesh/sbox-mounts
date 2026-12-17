namespace Unity.RiskOfRain2;

public sealed class Mount : GameMount
{
	public override string Ident => "ror2";
	public override string Title => "Risk of Rain 2";
	public override long? SteamAppId => 632360;
	protected override string DataFolder => "Risk of Rain 2_Data";

	const string BundleFolder = "StreamingAssets/aa/StandaloneWindows64";

	// Maps are Addressables scenes, which the shared index does not discover yet.
	internal override bool IsMap( string scene ) => false;

	internal override IEnumerable<string> BundleFiles( BaseFileSystem files )
	{
		foreach ( var name in files.FindFile( $"{DataFolder}/{BundleFolder}", "*.bundle" ).Order( StringComparer.OrdinalIgnoreCase ) )
		{
			// Stage scenes are Addressables scenes, not prefab files. Register their files so
			// references resolve, but don't index the scene hierarchies as models.
			bool scene = name.Contains( "_scenes_all_", StringComparison.OrdinalIgnoreCase );
			foreach ( var file in Data.AddBundle( files, $"{DataFolder}/{BundleFolder}/{name}" ) )
				if ( !scene ) yield return file;
		}
	}
}
