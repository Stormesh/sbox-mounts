namespace Unity.RiskOfRain2;

/// <summary>Keeps a weather emitter at a fixed offset from the active camera, like RoR2's CameraRelative group.</summary>
[Hide]
public sealed class UnityCameraRelative : Component
{
	[Property] public Vector3 OffsetPosition { get; set; }
	[Property] public Rotation OffsetRotation { get; set; } = Rotation.Identity;

	protected override void OnUpdate()
	{
		if ( !Game.IsPlaying ) return;
		var camera = Scene.Camera;
		if ( camera is null ) return;

		WorldPosition = camera.WorldPosition + camera.WorldRotation * OffsetPosition;
		WorldRotation = camera.WorldRotation * OffsetRotation;
	}
}
