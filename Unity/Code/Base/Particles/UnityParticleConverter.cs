using System.Numerics;

namespace Unity;

/// <summary>Converts Unity ParticleSystem data into the base mount's ambient particle component.</summary>
internal static class UnityParticleConverter
{
	const float RadiansToDegrees = 180f / MathF.PI;

	static readonly HashSet<string> MappedModules =
	[
		"InitialModule", "ShapeModule", "EmissionModule",
		"SizeModule", "ColorModule", "RotationModule", "VelocityModule"
	];

	public static bool TryAnalyze(
		ParticleSystemData data, ParticleRendererData renderer, List<string> ignored,
		out ParticleConversion conversion, out string blocker )
	{
		conversion = null;
		blocker = null;
		if ( data.HasBursts )
		{
			blocker = "bursts enabled";
			return false;
		}
		if ( renderer.RenderMode is not (0 or 1) )
		{
			blocker = $"unsupported render mode {renderer.RenderMode}";
			return false;
		}
		if ( !TryMapShape( data, out var shape, out var boxOnEdge, out var coneNear, out var coneAngle, out blocker ) )
			return false;

		// Unity is left-handed, Y up, in metres; s&box is right-handed, Z up, in inches.
		Vector3 shapeSize = Space.Size( data.ShapeScale ) * Space.Scale;
		Vector3 shapeOffset = Space.Position( data.ShapePosition );
		Rotation shapeRotation = ShapeRotation( data.ShapeRotationEuler );

		Vector3 velocityMin = new( data.VelocityMin.z, -data.VelocityMax.x, data.VelocityMin.y );
		Vector3 velocityMax = new( data.VelocityMax.z, -data.VelocityMin.x, data.VelocityMax.y );
		velocityMin *= Space.Scale;
		velocityMax *= Space.Scale;

		Vector2 speed = default;
		if ( shape is AmbientShape.Sphere or AmbientShape.Cone )
			speed = data.StartSpeed * Space.Scale;
		else
		{
			// Unity box emitters launch along the rotated local +Z; fold that into the velocity range.
			var forward = System.Numerics.Vector3.Transform(
				new System.Numerics.Vector3( 0, 0, 1 ), UnityEuler( data.ShapeRotationEuler ) );
			var startMin = Space.Direction( forward * data.StartSpeed.x ) * Space.Scale;
			var startMax = Space.Direction( forward * data.StartSpeed.y ) * Space.Scale;
			velocityMin += new Vector3(
				MathF.Min( startMin.x, startMax.x ), MathF.Min( startMin.y, startMax.y ), MathF.Min( startMin.z, startMax.z ) );
			velocityMax += new Vector3(
				MathF.Max( startMin.x, startMax.x ), MathF.Max( startMin.y, startMax.y ), MathF.Max( startMin.z, startMax.z ) );
		}

		foreach ( var module in data.EnabledModules )
			if ( !MappedModules.Contains( module ) ) ignored.Add( module );
		if ( !data.GradientColorsAreWhite ) ignored.Add( "ColorModule RGB keys" );

		conversion = new()
		{
			Shape = shape,
			BoxOnEdge = boxOnEdge,
			Speed = speed,
			ShapeSize = shapeSize,
			ShapeOffset = shapeOffset,
			ShapeRotation = shapeRotation,
			SphereRadius = data.ShapeRadius * Space.Scale,
			ConeNear = coneNear,
			ConeAngle = coneAngle,
			VelocityMin = velocityMin,
			VelocityMax = velocityMax,
			FaceVelocity = renderer.RenderMode == 1,
			VelocityStretch = renderer.RenderMode == 1
		};
		return true;
	}

	public static UnityAmbientParticles Create(
		SceneNode node, ParticleSystemData data, ParticleConversion conversion,
		ParticleMaterialStyle material, Transform transform, GameObject parent, IReadOnlyList<string> ignored )
	{
		var go = new GameObject( false, node.Name )
		{
			Parent = parent,
			WorldTransform = transform
		};
		go.AddComponent<UnityAmbientParticles>();
		var particles = go.GetComponent<UnityAmbientParticles>( true );

		particles.MaxParticles = data.MaxParticles;
		particles.Rate = data.Rate;
		particles.Lifetime = data.Lifetime;
		particles.Speed = conversion.Speed;
		particles.Size = data.Size * Space.Scale;
		particles.SizeTimes = data.SizeTimes;
		particles.SizeValues = data.SizeValues;
		particles.Gravity = data.GravityModifier * 9.81f * Space.Scale;
		particles.Shape = conversion.Shape;
		particles.ShapeSize = conversion.ShapeSize;
		particles.ShapeOffset = conversion.ShapeOffset;
		particles.ShapeRotation = conversion.ShapeRotation;
		particles.SphereRadius = conversion.SphereRadius;
		particles.VelocityMin = conversion.VelocityMin;
		particles.VelocityMax = conversion.VelocityMax;
		particles.ColorA = data.StartColorA;
		particles.ColorB = data.StartColorB;
		particles.AlphaTimes = data.AlphaTimes;
		particles.AlphaValues = data.AlphaValues;
		particles.PreWarm = data.Prewarm;
		if ( data.Prewarm )
			particles.PreWarmSeconds = data.Duration;
		var ignoredModules = new string[ignored.Count];
		for ( int i = 0; i < ignoredModules.Length; i++ )
			ignoredModules[i] = ignored[i];
		particles.IgnoredModules = ignoredModules;

		particles.FaceVelocity = conversion.FaceVelocity;
		particles.VelocityStretch = conversion.VelocityStretch;
		particles.StartRotation = data.StartRotationRadians * RadiansToDegrees;
		particles.RotationSpeed = data.RotationSpeedRadians * RadiansToDegrees;
		particles.ConeNear = conversion.ConeNear;
		particles.ConeAngle = conversion.ConeAngle;
		particles.BoxOnEdge = conversion.BoxOnEdge;
		particles.Texture = material.Texture;
		particles.Tint = material.Tint;
		particles.Additive = material.Additive;
		particles.Opaque = material.Opaque;
		return particles;
	}

	static bool TryMapShape(
		ParticleSystemData data, out AmbientShape shape, out bool boxOnEdge,
		out float coneNear, out float coneAngle, out string blocker )
	{
		shape = default;
		boxOnEdge = false;
		coneNear = 0;
		coneAngle = 0;
		blocker = null;

		switch ( data.ShapeType )
		{
			case 0:
				shape = AmbientShape.Sphere;
				return true;
			case 4:
				// Provisional cone mapping; RoR2's GiantDust? parity override supplies its tuned cone.
				shape = AmbientShape.Cone;
				coneNear = data.ShapeRadius * Space.Scale;
				coneAngle = data.ShapeAngle;
				return true;
			case 5:
				shape = AmbientShape.Box;
				return true;
			case 15:
				shape = AmbientShape.Box;
				boxOnEdge = true;
				return true;
			default:
				blocker = $"unsupported shape type {data.ShapeType}";
				return false;
		}
	}

	static Rotation ShapeRotation( Vector3 eulerDegrees )
	{
		var q = UnityEuler( eulerDegrees );
		return Space.Rotate( new Rotation( q.X, q.Y, q.Z, q.W ) );
	}

	// Unity's Quaternion.Euler applies Z, then X, then Y before mapping to s&box's handedness.
	static Quaternion UnityEuler( Vector3 degrees )
	{
		var result = Quaternion.Identity;
		foreach ( char axis in "ZXY" )
		{
			int index = axis - 'X';
			var (sin, cos) = MathF.SinCos( degrees[index] * (MathF.PI / 360f) );
			result = new Quaternion( axis == 'X' ? sin : 0, axis == 'Y' ? sin : 0, axis == 'Z' ? sin : 0, cos ) * result;
		}
		return result;
	}
}
