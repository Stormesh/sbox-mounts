namespace Unity;

public enum AmbientShape
{
	Box,
	Sphere,
	Cone,
	/// <summary>Unity ConeVolume: emission fills a cone frustum instead of its base disc.</summary>
	ConeVolume
}

/// <summary>
/// A looping, play-on-awake ambient emitter converted from a Unity ParticleSystem.
/// One-shot effects and combat VFX are not mounted.
/// </summary>
public sealed class UnityAmbientParticles : Component, Component.ExecuteInEditor
{
	/// <summary>Particle count cap of the Unity system.</summary>
	[Property] public int MaxParticles { get; set; } = 100;

	/// <summary>Particles created per second.</summary>
	[Property] public float Rate { get; set; }

	/// <summary>Lifetime range of a particle, in seconds.</summary>
	[Property] public Vector2 Lifetime { get; set; } = new( 1, 1 );

	/// <summary>Random initial speed range, in s&box units per second (applied in a random direction).</summary>
	[Property] public Vector2 Speed { get; set; }

	/// <summary>Particle size range, in s&box units.</summary>
	[Property] public Vector2 Size { get; set; } = new( 1, 1 );

	/// <summary>Scale multiplier over lifetime, normalised key times and values.</summary>
	[Property] public float[] SizeTimes { get; set; } = [0, 1];
	[Property] public float[] SizeValues { get; set; } = [1, 1];

	/// <summary>Downward acceleration, in s&box units per second squared.</summary>
	[Property] public float Gravity { get; set; }

	[Property] public AmbientShape Shape { get; set; }

	/// <summary>Box dimensions, sphere radius is set through <see cref="SphereRadius"/>.</summary>
	[Property] public Vector3 ShapeSize { get; set; } = new( 100, 100, 100 );

	/// <summary>Local offset of the emission shape, in s&box units.</summary>
	[Property] public Vector3 ShapeOffset { get; set; }

	/// <summary>Local rotation of the emission shape (Unity shape module rotation).</summary>
	[Property] public Rotation ShapeRotation { get; set; } = Rotation.Identity;

	/// <summary>Per-axis initial velocity range in world space, in s&box units per second.</summary>
	[Property] public Vector3 VelocityMin { get; set; }
	[Property] public Vector3 VelocityMax { get; set; }

	/// <summary>Start colour range, picked per particle (linear, from Unity startColor).</summary>
	[Property] public Color ColorA { get; set; } = Color.White;
	[Property] public Color ColorB { get; set; } = Color.White;

	/// <summary>Alpha over lifetime, normalised key times and values.</summary>
	[Property] public float[] AlphaTimes { get; set; } = [0, 1];
	[Property] public float[] AlphaValues { get; set; } = [1, 1];

	[Property] public bool PreWarm { get; set; }
	[Property] public float PreWarmSeconds { get; set; } = 5;

	/// <summary>Material tint (linear, from Unity's _TintColor).</summary>
	[Property] public Color Tint { get; set; } = Color.White;

	[Property] public bool Additive { get; set; }
	[Property] public bool Opaque { get; set; }

	[Property] public bool FaceVelocity { get; set; }
	[Property] public bool VelocityStretch { get; set; }
	[Property] public float StretchTime { get; set; } = 0.1f;

	/// <summary>Initial roll range, in degrees.</summary>
	[Property] public Vector2 StartRotation { get; set; }

	/// <summary>Roll speed range, in degrees per second.</summary>
	[Property] public Vector2 RotationSpeed { get; set; }

	/// <summary>Cone emitter near/far distances and half-angle, in s&box units and degrees.</summary>
	[Property] public float ConeNear { get; set; }
	[Property] public float ConeFar { get; set; }
	[Property] public float ConeAngle { get; set; }
	[Property] public float SphereRadius { get; set; }

	/// <summary>Emit only from the box faces rather than its volume (Unity BoxShell).</summary>
	[Property] public bool BoxOnEdge { get; set; }

	/// <summary>Enabled Unity modules that this parity converter intentionally does not simulate.</summary>
	[Property] public string[] IgnoredModules { get; set; } = [];

	/// <summary>Texture of the particle material, assigned by the mount.</summary>
	[Property] public Texture Texture { get; set; }

	/// <summary>Sprites made at runtime aren't carried into the play-mode scene copy, so rebuild it here.</summary>
	protected override void OnAwake() => ApplySprite();

	protected override void OnEnabled() => ApplySprite();

	void ApplySprite()
	{
		if ( Texture is null ) return;
		var renderer = GameObject.GetComponent<ParticleSpriteRenderer>( true );
		if ( renderer is not null && renderer.Sprite is null )
			renderer.Sprite = Sprite.FromTexture( Texture );
	}

	/// <summary>Creates the s&box particle components that render this preset.</summary>
	internal void Build()
	{
		var effect = GameObject.AddComponent<ParticleEffect>();
		effect.MaxParticles = MaxParticles;
		effect.PreWarm = PreWarm ? PreWarmSeconds : 0;
		effect.Lifetime = new ParticleFloat( Lifetime.x, Lifetime.y );
		effect.InitialScale = new ParticleFloat( Size.x, Size.y );
		effect.Scale = LifeCurve( SizeTimes, SizeValues );
		effect.ApplyShape = true;
		effect.LocalSpace = 0;

		if ( Gravity != 0 )
		{
			effect.Force = true;
			effect.ForceDirection = Vector3.Down;
			effect.ForceScale = Gravity;
		}

		if ( VelocityMin != Vector3.Zero || VelocityMax != Vector3.Zero )
		{
			effect.InitialVelocity = new ParticleVector3
			{
				X = new ParticleFloat( VelocityMin.x, VelocityMax.x ),
				Y = new ParticleFloat( VelocityMin.y, VelocityMax.y ),
				Z = new ParticleFloat( VelocityMin.z, VelocityMax.z )
			};
		}

		if ( Speed.y > 0 )
			effect.StartVelocity = new ParticleFloat( Speed.x, Speed.y );

		effect.ApplyColor = true;
		effect.Tint = Tint;
		effect.Gradient = new ParticleGradient
		{
			Type = ParticleGradient.ValueType.Range,
			Evaluation = ParticleGradient.EvaluationType.Particle,
			ConstantA = ColorA,
			ConstantB = ColorB
		};

		effect.ApplyAlpha = true;
		effect.Alpha = LifeCurve( AlphaTimes, AlphaValues );

		if ( StartRotation.y > 0 )
		{
			effect.ApplyRotation = true;
			effect.InitialRoll = new ParticleFloat( StartRotation.x, StartRotation.y );
		}
		if ( RotationSpeed.y > 0 )
		{
			effect.ApplyRotation = true;
			effect.AngularVelocity = new ParticleVector3
			{
				Z = new ParticleFloat( RotationSpeed.x, RotationSpeed.y )
			};
		}

		var renderer = GameObject.AddComponent<ParticleSpriteRenderer>();
		renderer.Sprite = Texture is not null ? Sprite.FromTexture( Texture ) : null;
		renderer.Scale = 1;
		renderer.Additive = Additive;
		renderer.Opaque = Opaque;
		renderer.Lighting = false;
		renderer.FaceVelocity = FaceVelocity;
		renderer.VelocityStretch = VelocityStretch;
		renderer.StretchTime = StretchTime;

		var emitterGo = new GameObject( GameObject, false, "Emitter" );
		emitterGo.LocalPosition = ShapeOffset;
		emitterGo.LocalRotation = ShapeRotation;

		ParticleEmitter emitter;
		switch ( Shape )
		{
			case AmbientShape.Box:
				var box = emitterGo.AddComponent<ParticleBoxEmitter>();
				box.Size = ShapeSize;
				box.OnEdge = BoxOnEdge;
				emitter = box;
				break;

			case AmbientShape.Cone:
				var cone = emitterGo.AddComponent<ParticleConeEmitter>();
				cone.ConeNear = ConeNear;
				cone.ConeFar = ConeNear + 100;
				cone.ConeAngle = ConeAngle;
				emitter = cone;
				break;

			case AmbientShape.ConeVolume:
				// InVolume emits through the ConeNear..ConeFar frustum instead of the near disc.
				var volume = emitterGo.AddComponent<ParticleConeEmitter>();
				volume.ConeNear = ConeNear;
				volume.ConeFar = ConeFar;
				volume.ConeAngle = ConeAngle;
				volume.InVolume = true;
				emitter = volume;
				break;

			default:
				var sphere = emitterGo.AddComponent<ParticleSphereEmitter>();
				sphere.Radius = SphereRadius;
				// Presets set their own initial velocity; clear the sphere emitter's default radial kick.
				sphere.Velocity = 0;
				emitter = sphere;
				break;
		}

		emitter.Rate = Rate;
		emitter.Burst = 0;
		emitter.Loop = true;
		emitter.Duration = 100000f;
		emitterGo.Enabled = true;
	}

	ParticleFloat LifeCurve( float[] times, float[] values )
	{
		int count = Math.Min( times.Length, values.Length );
		var frames = new Curve.Frame[count];
		for ( int i = 0; i < count; i++ )
			frames[i] = new Curve.Frame( times[i], values[i] ) { Mode = Curve.HandleMode.Linear };

		return new ParticleFloat
		{
			Type = ParticleFloat.ValueType.Curve,
			Evaluation = ParticleFloat.EvaluationType.Life,
			CurveA = new Curve( frames )
		};
	}
}
