namespace Unity;

/// <summary>Turns a scene object like Rewired's RotateAroundAxis does.</summary>
[Hide]
public sealed class UnityRotateAroundAxis : Component
{
	// Properties keep their values when the editor copies a scene into play mode.
	[Property] public Vector3 Axis { get; set; }
	[Property] public float DegreesPerSecond { get; set; }
	[Property] public bool WorldSpace { get; set; }

	internal void Configure( RotationData data )
	{
		// Unity's left-handed axes and angles mirror across the coordinate change.
		Axis = Space.Direction( data.Axis );
		DegreesPerSecond = -data.DegreesPerSecond;
		WorldSpace = data.WorldSpace;
	}

	protected override void OnUpdate()
	{
		var delta = Rotation.FromAxis( Axis, DegreesPerSecond * Time.Delta );
		// Rotating around a world axis applies before the current turn; a local axis applies after it.
		WorldRotation = WorldSpace ? delta * WorldRotation : WorldRotation * delta;
	}
}

/// <summary>Flickers a light with the sine waves RoR2's FlickerLight stores.</summary>
[Hide]
public sealed class UnityFlickerLight : Component
{
	[Property] public Color BaseColor { get; set; }
	[Property] public float[] Amplitudes { get; set; }
	[Property] public float[] Frequencies { get; set; }
	[Property] public float[] Offsets { get; set; }

	float phase, elapsed;
	Light lightComponent;

	internal void Configure( Color color, LightFlickerData data )
	{
		BaseColor = color;
		Amplitudes = data.Amplitudes;
		Frequencies = data.Frequencies;
		Offsets = data.Offsets;
	}

	protected override void OnStart()
	{
		lightComponent = GetComponent<Light>();
		phase = Game.Random.Float( MathF.PI * 2 );
	}

	protected override void OnUpdate()
	{
		if ( !lightComponent.IsValid() ) return;
		elapsed += Time.Delta;
		float multiplier = 1;
		for ( int i = 0; i < Amplitudes.Length; i++ )
		{
			float cycle = Frequencies[i] * elapsed + Offsets[i] + phase;
			multiplier *= 1 + Amplitudes[i] * MathF.Sin( MathF.PI * 2 * cycle );
		}
		lightComponent.LightColor = BaseColor * multiplier;
	}
}
