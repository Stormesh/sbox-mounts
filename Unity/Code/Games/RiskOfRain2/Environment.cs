using System.Numerics;

namespace Unity.RiskOfRain2;

/// <summary>Environment scripts that animate props and lights at runtime.</summary>
public sealed partial class Mount
{
	// Rewired's simple spinner: a speed, an axis and the space it turns in, all in Unity conventions.
	internal override RotationData? RotationOf( SceneNode node )
	{
		foreach ( var component in node.Components )
		{
			if ( component.Class != ClassId.MonoBehaviour ) continue;
			var script = ScriptData.Read( component );
			if ( script.Name != "RotateAroundAxis" ) continue;

			var fields = script.Fields;
			int speed = fields.Int32();
			float slow = fields.Single(), fast = fields.Single();
			int axis = fields.Int32(), space = fields.Int32();
			bool reverse = fields.Bool();
			if ( speed == 0 ) return null;

			float degrees = (speed == 2 ? fast : slow) * (reverse ? -1 : 1);
			Vector3 direction = axis switch
			{
				0 => new( 1, 0, 0 ),
				1 => new( 0, 1, 0 ),
				_ => new( 0, 0, 1 )
			};
			// UnityEngine.Space.World is 0 and Space.Self is 1.
			return new( degrees, direction, space == 0 );
		}
		return null;
	}

	// FlickerLight drives a Light on the same object. Scripts on other objects all copy that same flicker.
	internal override LightFlickerData? LightFlickerOf( SceneNode node )
	{
		var light = node.Component( ClassId.Light );
		if ( light.IsNull ) return null;
		foreach ( var component in node.Components )
		{
			if ( component.Class != ClassId.MonoBehaviour ) continue;
			var script = ScriptData.Read( component );
			if ( script.Name != "FlickerLight" ) continue;

			var fields = script.Fields;
			if ( fields.Reference() != light ) return null;
			int count = fields.Count( 12 );
			var amplitudes = new float[count];
			var frequencies = new float[count];
			var offsets = new float[count];
			for ( int i = 0; i < count; i++ )
			{
				amplitudes[i] = fields.Single();
				frequencies[i] = fields.Single();
				offsets[i] = fields.Single();
			}
			return new( amplitudes, frequencies, offsets );
		}
		return null;
	}
}
