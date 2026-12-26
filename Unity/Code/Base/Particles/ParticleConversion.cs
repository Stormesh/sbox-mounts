namespace Unity;

/// <summary>Converted emission-shape and velocity values from a Unity ParticleSystem.</summary>
internal sealed class ParticleConversion
{
	public AmbientShape Shape { get; init; }
	public bool BoxOnEdge { get; init; }
	public Vector2 Speed { get; init; }
	public Vector3 ShapeSize { get; init; }
	public Vector3 ShapeOffset { get; init; }
	public Rotation ShapeRotation { get; init; }
	public float SphereRadius { get; init; }
	public float ConeNear { get; init; }
	public float ConeFar { get; init; }
	public float ConeAngle { get; init; }
	public Vector3 VelocityMin { get; init; }
	public Vector3 VelocityMax { get; init; }
	public bool FaceVelocity { get; init; }
	public bool VelocityStretch { get; init; }
}
