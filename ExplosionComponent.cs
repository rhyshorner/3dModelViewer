using System;
using System.Collections.Generic;
using System.Windows.Media.Media3D;

namespace ModelViewer
{
	internal sealed class ExplosionComponent
	{
		public readonly SceneItem Node;
		public readonly TranslateTransform3D Translation = new TranslateTransform3D();
		public Rect3D Bounds = Rect3D.Empty;
		public bool Visible;
		public bool Selected;
		public Vector3D Direction;
		public Vector3D Start;
		public Vector3D Target;

		public ExplosionComponent(SceneItem node)
		{
			Node = node;
		}

		public Point3D Centre
		{
			get { return Bounds.Location + new Vector3D(Bounds.SizeX, Bounds.SizeY, Bounds.SizeZ) / 2; }
		}

		public Vector3D Offset
		{
			get { return new Vector3D(Translation.OffsetX, Translation.OffsetY, Translation.OffsetZ); }
			set
			{
				if (Translation.OffsetX != value.X) Translation.OffsetX = value.X;
				if (Translation.OffsetY != value.Y) Translation.OffsetY = value.Y;
				if (Translation.OffsetZ != value.Z) Translation.OffsetZ = value.Z;
			}
		}

		public static void SetDirections(List<ExplosionComponent> components, Rect3D bounds, Vector3D axis)
		{
			if (components.Count < 2)
				return;

			var halfSize = new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ) / 2;
			var centre = bounds.Location + halfSize;
			double longest = Math.Max(halfSize.X, Math.Max(halfSize.Y, halfSize.Z));
			double tolerance = longest * 0.000001;
			double minHalfSpan = longest * 0.25;
			var scale = new Vector3D(Math.Max(halfSize.X, minHalfSpan),
				Math.Max(halfSize.Y, minHalfSpan), Math.Max(halfSize.Z, minHalfSpan));
			bool radial = axis.LengthSquared == 0;
			var first = components[0].Centre;
			bool spread = false;
			foreach (var component in components)
			{
				var delta = component.Centre - centre;
				var fromFirst = component.Centre - first;
				if (radial)
				{
					spread |= fromFirst.Length > tolerance;
					double length = delta.Length;
					var relative = new Vector3D(delta.X / scale.X, delta.Y / scale.Y, delta.Z / scale.Z);
					component.Direction = length <= tolerance ? new Vector3D() :
						delta / length * Math.Min(1, relative.Length);
				}
				else
				{
					spread |= Math.Abs(Vector3D.DotProduct(fromFirst, axis)) > tolerance;
					component.Direction = axis * (Vector3D.DotProduct(delta, axis) /
						Vector3D.DotProduct(scale, axis));
				}
			}

			// Keep centred parts as an anchor when there is already separation. When every
			// centre coincides along the chosen direction, spread instances in import order.
			if (!spread)
			{
				if (radial)
					axis = new Vector3D(1, 0, 0);
				for (int i = 0; i < components.Count; i++)
					components[i].Direction = axis * (2.0 * i / (components.Count - 1) - 1);
			}
		}
	}
}
