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
	string[] EnabledModules );

/// <summary>Result of reading a Unity ParticleSystem root and, when supported, its conversion data.</summary>
internal sealed class ParticleSystemInspection
{
	public ParticleSystemSummary? Summary { get; init; }
	public ParticleSystemData Data { get; init; }
	public string Failure { get; init; }
	public bool RootRead => Summary.HasValue;
}
