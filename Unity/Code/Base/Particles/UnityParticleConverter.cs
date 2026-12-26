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
		if ( !TryMapShape( data, out var shape, out var boxOnEdge, out var coneNear, out var coneFar,
			out var coneAngle, out var coneOffsetMetres, out blocker ) )
			return false;

		// Unity is left-handed, Y up, in metres; s&box is right-handed, Z up, in inches.
		var shapeQuat = UnityEuler( data.ShapeRotationEuler );
		var shapePosition = data.ShapePosition;
		if ( shape == AmbientShape.ConeVolume )
		{
			// The s&box InVolume cone emits a frustum from the emitter along its forward;
			// Unity's ConeVolume starts at its base circle and narrows toward the apex at
			// radius / tan(angle). Place the emitter at the volume's far plane with its axis
			// flipped, and the s&box frustum expands back through the exact Unity volume.
			var offset = System.Numerics.Vector3.Transform( new System.Numerics.Vector3( 0, 0, 1 ), shapeQuat ) * coneOffsetMetres;
			shapePosition = new(
				data.ShapePosition.x + offset.X,
				data.ShapePosition.y + offset.Y,
				data.ShapePosition.z + offset.Z );
			shapeQuat *= new Quaternion( 0, 1, 0, 0 ); // 180 degrees about Unity +Y flips the axis
		}
		Vector3 shapeSize = Space.Size( data.ShapeScale ) * Space.Scale;
		Vector3 shapeOffset = Space.Position( shapePosition );
		Rotation shapeRotation = Space.Rotate( new Rotation( shapeQuat.X, shapeQuat.Y, shapeQuat.Z, shapeQuat.W ) );

		Vector3 velocityMin = new( data.VelocityMin.z, -data.VelocityMax.x, data.VelocityMin.y );
		Vector3 velocityMax = new( data.VelocityMax.z, -data.VelocityMin.x, data.VelocityMax.y );
		velocityMin *= Space.Scale;
		velocityMax *= Space.Scale;

		Vector2 speed = default;
		if ( shape is AmbientShape.Sphere or AmbientShape.Cone )
			speed = data.StartSpeed * Space.Scale;
		else
		{
			// Box emitters and cone volumes launch along the rotated local +Z; fold that into the velocity range.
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
			ConeFar = coneFar,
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
		particles.ConeFar = conversion.ConeFar;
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
		out float coneNear, out float coneFar, out float coneAngle,
		out float coneOffsetMetres, out string blocker )
	{
		shape = default;
		boxOnEdge = false;
		coneNear = 0;
		coneFar = 0;
		coneAngle = 0;
		coneOffsetMetres = 0;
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
			case 8:
				return TryMapConeVolume( data, out shape, out coneNear, out coneFar, out coneAngle, out coneOffsetMetres, out blocker );
			case 15:
				shape = AmbientShape.Box;
				boxOnEdge = true;
				return true;
			default:
				blocker = $"unsupported shape type {data.ShapeType}";
				return false;
		}
	}

	/// <summary>
	/// Unity ConeVolume: a base circle of radius at the shape origin, narrowing toward the
	/// apex at radius / tan(angle), with particles filling the frustum up to length along +Z.
	/// The s&box InVolume cone emits a frustum of depth (far - near) from the emitter origin,
	/// expanding along its forward with radius (near + t) * tan(angle) at depth t. Placing the
	/// emitter at the volume's far plane with its forward flipped reproduces Unity's frustum
	/// exactly, with coneNear = apex - length and coneFar = apex.
	/// </summary>
	static bool TryMapConeVolume(
		ParticleSystemData data, out AmbientShape shape, out float coneNear, out float coneFar,
		out float coneAngle, out float coneOffsetMetres, out string blocker )
	{
		shape = AmbientShape.ConeVolume;
		coneNear = 0;
		coneFar = 0;
		coneAngle = 0;
		coneOffsetMetres = 0;
		blocker = null;

		if ( data.ShapeRadiusThickness != 1 )
		{
			blocker = "cone volume with shell emission (radiusThickness != 1) is unsupported";
			return false;
		}
		var scale = data.ShapeScale;
		if ( scale.x != scale.y )
		{
			// An elliptical base circle has no s&box counterpart.
			blocker = "cone volume with non-uniform xy shape scale is unsupported";
			return false;
		}
		if ( data.ShapeAngle <= 0 )
		{
			// A zero angle is a cylinder volume; the s&box cone needs an apex to place.
			blocker = "cone volume with a zero cone angle is unsupported";
			return false;
		}
		if ( scale.x <= 0 || scale.z <= 0 || data.ShapeRadius <= 0 )
		{
			blocker = "cone volume with a degenerate scale or radius is unsupported";
			return false;
		}

		// Scaling xy by s and z by t scales the base radius by s, the length by t,
		// and the cone slope to s * tan(angle) / t.
		float slope = scale.x * MathF.Tan( data.ShapeAngle * (MathF.PI / 180f) ) / scale.z;
		float radius = data.ShapeRadius * scale.x;
		float length = data.ShapeLength * scale.z;
		float apex = radius / slope; // distance from the base plane to the apex, in metres

		if ( apex >= length )
		{
			coneOffsetMetres = length; // emitter at the far plane
			coneNear = (apex - length) * Space.Scale;
			coneFar = apex * Space.Scale;
		}
		else
		{
			// The volume closes at the apex before the serialized length: emit the full cone.
			coneOffsetMetres = apex; // emitter at the apex
			coneNear = 0;
			coneFar = apex * Space.Scale;
		}
		coneAngle = MathF.Atan( slope ) * (180f / MathF.PI);
		return true;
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
