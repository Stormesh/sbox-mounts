namespace Unity;

/// <summary>
/// The supported ParticleSystem modules read through the bundle's embedded type tree.
/// Values stay in Unity units: metres, seconds, radians and Unity's left-handed axes.
/// </summary>
internal sealed class ParticleSystemData
{
	public bool Looping { get; private set; }
	public bool PlayOnAwake { get; private set; }
	public bool Prewarm { get; private set; }
	public float Duration { get; private set; }
	public float GravityModifier { get; private set; }
	public int MaxParticles { get; private set; }
	public float Rate { get; private set; }
	public Vector2 Lifetime { get; private set; }
	public Vector2 StartSpeed { get; private set; }
	public Vector2 Size { get; private set; }
	public Vector2 StartRotationRadians { get; private set; }
	public Color StartColorA { get; private set; }
	public Color StartColorB { get; private set; }

	public int ShapeType { get; private set; }
	public Vector3 ShapePosition { get; private set; }
	public Vector3 ShapeRotationEuler { get; private set; }
	public Vector3 ShapeScale { get; private set; }
	public float ShapeRadius { get; private set; }
	public float ShapeAngle { get; private set; }
	public float ShapeLength { get; private set; }

	public float[] SizeTimes { get; private set; } = [0, 1];
	public float[] SizeValues { get; private set; } = [1, 1];
	public float[] AlphaTimes { get; private set; } = [0, 1];
	public float[] AlphaValues { get; private set; } = [1, 1];
	public bool GradientColorsAreWhite { get; private set; } = true;

	public Vector2 RotationSpeedRadians { get; private set; }
	public Vector3 VelocityMin { get; private set; }
	public Vector3 VelocityMax { get; private set; }
	public bool HasBursts { get; private set; }
	public string[] EnabledModules { get; private set; } = [];

	static readonly string[] UnsupportedVelocityCurves =
	[
		"orbitalX", "orbitalY", "orbitalZ",
		"orbitalOffsetX", "orbitalOffsetY", "orbitalOffsetZ"
	];

	public static bool TryRead( ObjectRef system, out ParticleSystemData data ) =>
		TryRead( system, out data, out _ );

	public static bool TryRead( ObjectRef system, out ParticleSystemData data, out string failure )
	{
		data = null;
		failure = null;
		if ( system.IsNull || system.Class != ClassId.ParticleSystem )
		{
			failure = "missing ParticleSystem component";
			return false;
		}

		var tree = system.File.Fields.Tree( ClassId.ParticleSystem );
		if ( tree is null )
		{
			failure = "missing embedded ParticleSystem type tree";
			return false;
		}

		try
		{
			var reader = system.Open();
			var root = TypeTreeReader.Read( reader, tree );
			if ( reader.Remaining != 0 )
			{
				failure = $"ParticleSystem type tree left {reader.Remaining} unread bytes";
				return false;
			}
			data = Extract( root, tree );
			return true;
		}
		catch ( Exception e )
		{
			// Unsupported modes or a tree/layout mismatch skip the system instead of guessing fields.
			failure = $"{e.GetType().Name}: {e.Message}";
			return false;
		}
	}

	static ParticleSystemData Extract( TypeValue root, TypeNode tree )
	{
		var initial = root.Require( "InitialModule" );
		var shape = root.Require( "ShapeModule" );
		var emission = root.Require( "EmissionModule" );
		if ( !initial.Require( "enabled" ).Bool() )
			throw new NotSupportedException( "InitialModule is disabled." );
		if ( !shape.Require( "enabled" ).Bool() )
			throw new NotSupportedException( "ShapeModule is disabled." );
		if ( !emission.Require( "enabled" ).Bool() )
			throw new NotSupportedException( "EmissionModule is disabled." );

		var startColor = initial.Require( "startColor" );
		int colorState = startColor.Require( "minMaxState" ).Int();
		if ( colorState is not (0 or 2) )
			throw new NotSupportedException( $"Unsupported startColor minMaxState {colorState}." );

		float rate = Constant( emission.Require( "rateOverTime" ) );
		if ( Constant( emission.Require( "rateOverDistance" ) ) != 0 )
			throw new NotSupportedException( "Non-zero rateOverDistance is unsupported." );

		var data = new ParticleSystemData
		{
			Looping = root.Require( "looping" ).Bool(),
			PlayOnAwake = root.Require( "playOnAwake" ).Bool(),
			Prewarm = root.Require( "prewarm" ).Bool(),
			Duration = root.Require( "lengthInSec" ).Float(),
			GravityModifier = Constant( initial.Require( "gravityModifier" ) ),
			MaxParticles = initial.Require( "maxNumParticles" ).Int(),
			Rate = rate,
			Lifetime = ConstantRange( initial.Require( "startLifetime" ) ),
			StartSpeed = ConstantRange( initial.Require( "startSpeed" ) ),
			Size = ConstantRange( initial.Require( "startSize" ) ),
			StartRotationRadians = ConstantRange( initial.Require( "startRotation" ) ),
			StartColorA = startColor.Require( "minColor" ).Color(),
			StartColorB = startColor.Require( "maxColor" ).Color(),

			ShapeType = shape.Require( "type" ).Int(),
			ShapePosition = shape.Require( "m_Position" ).Vector3(),
			ShapeRotationEuler = shape.Require( "m_Rotation" ).Vector3(),
			ShapeScale = shape.Require( "m_Scale" ).Vector3(),
			ShapeRadius = shape.Require( "radius" ).Require( "value" ).Float(),
			ShapeAngle = shape.Require( "angle" ).Float(),
			ShapeLength = shape.Require( "length" ).Float(),

			HasBursts = emission.Require( "m_Bursts" ).Items is { Length: > 0 },
			EnabledModules = ReadEnabledModules( root, tree )
		};

		ReadSizeCurve( root, data );
		ReadAlphaCurve( root, data );
		ReadRotation( root, data );
		ReadVelocity( root, data );
		return data;
	}

	static void ReadSizeCurve( TypeValue root, ParticleSystemData data )
	{
		var module = root.Field( "SizeModule" );
		if ( module is null || !module.Require( "enabled" ).Bool() ) return;
		if ( !TryReadCurve( module.Require( "curve" ), out var times, out var values ) )
			throw new NotSupportedException( "Unsupported SizeModule curve." );
		data.SizeTimes = times;
		data.SizeValues = values;
	}

	static void ReadAlphaCurve( TypeValue root, ParticleSystemData data )
	{
		var module = root.Field( "ColorModule" );
		if ( module is null || !module.Require( "enabled" ).Bool() ) return;

		var gradient = module.Require( "gradient" );
		if ( gradient.Require( "minMaxState" ).Int() != 1 )
			throw new NotSupportedException( "Unsupported ColorModule gradient mode." );

		var max = gradient.Require( "maxGradient" );
		int alphaCount = max.Require( "m_NumAlphaKeys" ).Int();
		int colorCount = max.Require( "m_NumColorKeys" ).Int();
		if ( alphaCount is < 2 or > 8 || colorCount is < 1 or > 8 )
			throw new NotSupportedException( "Unsupported ColorModule gradient key count." );

		var times = new float[alphaCount];
		var values = new float[alphaCount];
		float previous = -1;
		for ( int i = 0; i < alphaCount; i++ )
		{
			var key = max.Require( $"key{i}" );
			values[i] = key.Require( "a" ).Float();
			times[i] = max.Require( $"atime{i}" ).Int() / 65535f;
			if ( times[i] < previous || !float.IsFinite( values[i] ) )
				throw new InvalidDataException( "Invalid ColorModule alpha gradient." );
			previous = times[i];
		}

		bool white = true;
		for ( int i = 0; i < colorCount; i++ )
		{
			var color = max.Require( $"key{i}" ).Color();
			if ( MathF.Abs( color.r - 1 ) > 1e-4f || MathF.Abs( color.g - 1 ) > 1e-4f || MathF.Abs( color.b - 1 ) > 1e-4f )
				white = false;
		}
		data.AlphaTimes = times;
		data.AlphaValues = values;
		data.GradientColorsAreWhite = white;
	}

	static void ReadRotation( TypeValue root, ParticleSystemData data )
	{
		var module = root.Field( "RotationModule" );
		if ( module is null || !module.Require( "enabled" ).Bool() ) return;
		if ( module.Field( "separateAxes" ) is TypeValue separate && separate.Bool() )
			throw new NotSupportedException( "Separate-axis RotationModule is unsupported." );
		data.RotationSpeedRadians = ConstantRange( module.Require( "curve" ) );
	}

	static void ReadVelocity( TypeValue root, ParticleSystemData data )
	{
		var module = root.Field( "VelocityModule" );
		if ( module is null || !module.Require( "enabled" ).Bool() ) return;

		var x = ConstantRange( module.Require( "x" ) );
		var y = ConstantRange( module.Require( "y" ) );
		var z = ConstantRange( module.Require( "z" ) );
		if ( Constant( module.Require( "radial" ) ) != 0
			|| Constant( module.Require( "speedModifier" ) ) != 1 )
			throw new NotSupportedException( "Unsupported VelocityModule radial or speed modifier." );
		foreach ( var name in UnsupportedVelocityCurves )
			if ( Constant( module.Require( name ) ) != 0 )
				throw new NotSupportedException( "Unsupported VelocityModule orbital velocity." );

		data.VelocityMin = new( x.x, y.x, z.x );
		data.VelocityMax = new( x.y, y.y, z.y );
	}

	static string[] ReadEnabledModules( TypeValue root, TypeNode tree )
	{
		var names = new List<string>();
		foreach ( var node in tree.Children )
		{
			if ( !node.Name.EndsWith( "Module", StringComparison.Ordinal ) ) continue;
			var enabled = root.Field( node.Name )?.Field( "enabled" );
			if ( enabled is not null && enabled.Bool() ) names.Add( node.Name );
		}
		return names.ToArray();
	}

	static float Constant( TypeValue curve )
	{
		int state = curve.Require( "minMaxState" ).Int();
		if ( state != 0 ) throw new NotSupportedException( $"Unsupported MinMaxCurve state {state}." );
		return curve.Require( "scalar" ).Float();
	}

	static Vector2 ConstantRange( TypeValue curve )
	{
		int state = curve.Require( "minMaxState" ).Int();
		if ( state == 0 )
		{
			float value = curve.Require( "scalar" ).Float();
			return new( value, value );
		}
		if ( state == 3 )
		{
			float scalar = curve.Require( "scalar" ).Float();
			float minScalar = curve.Require( "minScalar" ).Float();
			return new( MathF.Min( scalar, minScalar ), MathF.Max( scalar, minScalar ) );
		}
		throw new NotSupportedException( $"Unsupported MinMaxCurve state {state}." );
	}

	static bool TryReadCurve( TypeValue curve, out float[] times, out float[] values )
	{
		times = null;
		values = null;
		int state = curve.Require( "minMaxState" ).Int();
		if ( state == 0 )
		{
			float value = curve.Require( "scalar" ).Float();
			times = [0, 1];
			values = [value, value];
			return float.IsFinite( value );
		}
		if ( state != 1 ) return false;

		var keys = curve.Require( "maxCurve" ).Require( "m_Curve" ).Items;
		if ( keys is null || keys.Length < 2 ) return false;

		times = new float[keys.Length];
		values = new float[keys.Length];
		float previous = -1;
		for ( int i = 0; i < keys.Length; i++ )
		{
			float time = keys[i].Require( "time" ).Float();
			float value = keys[i].Require( "value" ).Float();
			if ( !float.IsFinite( time ) || !float.IsFinite( value ) || time < 0 || time > 1 || time < previous )
				return false;
			times[i] = time;
			values[i] = value;
			previous = time;
		}
		return true;
	}
}
