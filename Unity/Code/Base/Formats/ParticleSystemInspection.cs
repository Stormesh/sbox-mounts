namespace Unity;

/// <summary>The core ParticleSystem fields available before module extraction can fail.</summary>
internal readonly record struct ParticleSystemSummary(
	bool Looping,
	bool PlayOnAwake,
	bool Prewarm,
	int ShapeType,
	bool InitialEnabled,
	bool ShapeEnabled,
	bool EmissionEnabled,
	bool HasBursts,
	string[] EnabledModules )
{
	/// <summary>Ambient systems are the loops a Unity scene starts on its own.</summary>
	public bool IsAmbient => Looping && PlayOnAwake;
}

/// <summary>Result of reading a Unity ParticleSystem root and, when supported, its conversion data.</summary>
internal sealed class ParticleSystemInspection
{
	public ParticleSystemSummary? Summary { get; init; }
	public ParticleSystemData Data { get; init; }
	public string Failure { get; init; }
	public bool RootRead => Summary.HasValue;
}
