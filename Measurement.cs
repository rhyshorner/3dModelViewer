using System;
using System.Collections.Generic;
using System.Windows.Media.Media3D;

namespace ModelViewer
{
	internal enum MeasurementMode { Distance, Edge, Face, Angle, Bounds }
	internal enum MeasurementAngle { Points, Edges, Planes, Normals }
	internal enum MeasurementSnap { Automatic, Vertex, FeatureEdge, Midpoint, NearestEdge, FaceCentre, Surface, Free }
	internal enum MeasurementUnit { Model, Millimetres, Centimetres, Metres, Inches, Feet }

	internal static class MeasurementMath
	{
		public static readonly double[] Metres = { 0, 0.001, 0.01, 1, 0.0254, 0.3048 };
		public static readonly string[] UnitSuffix = { "model units", "mm", "cm", "m", "in", "ft" };

		public static double ConvertLength(double value, double sourceScale, MeasurementUnit unit)
		{
			return unit == MeasurementUnit.Model || !(sourceScale > 0) ? value :
				value * (sourceScale / Metres[(int)unit]);
		}

		public static double Angle(Vector3D first, Vector3D second, bool unsigned)
		{
			if (!(first.LengthSquared > 0) || !(second.LengthSquared > 0))
				return double.NaN;
			first.Normalize();
			second.Normalize();
			double cosine = Vector3D.DotProduct(first, second);
			if (unsigned)
				cosine = Math.Abs(cosine);
			return Math.Acos(Math.Max(-1, Math.Min(1, cosine))) * 180 / Math.PI;
		}

		public static double PlaneSeparation(Point3D a, Vector3D normalA, Point3D b, Vector3D normalB)
		{
			double angle = Angle(normalA, normalB, true);
			if (double.IsNaN(angle) || angle > 0.001)
				return double.NaN;
			normalA.Normalize();
			return Math.Abs(Vector3D.DotProduct(b - a, normalA));
		}

		public static Point3D Corner(Rect3D bounds, int index)
		{
			return new Point3D(bounds.X + ((index & 1) != 0 ? bounds.SizeX : 0),
				bounds.Y + ((index & 2) != 0 ? bounds.SizeY : 0),
				bounds.Z + ((index & 4) != 0 ? bounds.SizeZ : 0));
		}

		public static bool TryLocalFrame(SceneItem node, out Matrix3D frame)
		{
			frame = Matrix3D.Identity;
			if (node == null)
				return false;
			var x = node.World.Transform(new Vector3D(1, 0, 0));
			var y = node.World.Transform(new Vector3D(0, 1, 0));
			var z = node.World.Transform(new Vector3D(0, 0, 1));
			if (!(x.LengthSquared > 0 && y.LengthSquared > 0 && z.LengthSquared > 0))
				return false;
			x.Normalize(); y.Normalize(); z.Normalize();
			if (Math.Abs(Vector3D.DotProduct(x, y)) > 1e-6 ||
				Math.Abs(Vector3D.DotProduct(x, z)) > 1e-6 || Math.Abs(Vector3D.DotProduct(y, z)) > 1e-6)
				return false;
			// Use the component axes with unit lengths. Imported non-uniform scale
			// stays in the measured geometry, so dimensions retain the world unit.
			frame = new Matrix3D(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0,
				node.World.OffsetX, node.World.OffsetY, node.World.OffsetZ, 1);
			return true;
		}
	}

	internal sealed class MeasurementPick
	{
		public readonly SceneItem Part;
		public readonly Point3D Local;
		public readonly MeasurementSnap Snap;
		public MeasurementTopology.StraightEdge Edge;
		public MeasurementTopology.PlanarRegion Face;

		public MeasurementPick(SceneItem part, Point3D local, MeasurementSnap snap)
		{
			Part = part;
			Local = local;
			Snap = snap;
		}

		public Point3D Position(bool displayed) { return Transform(Local, displayed); }

		public Point3D Transform(Point3D point, bool displayed)
		{
			Point3D world = Part.World.Transform(point);
			return displayed ? world + Part.Component.Offset : world;
		}

		public Vector3D EdgeDirection
		{
			get { return Part.World.Transform(Edge.B - Edge.A); }
		}

		public Vector3D Normal
		{
			get
			{
				var topology = Face.Topology;
				Point3D a = topology.TrianglePoint(Face.Seed, 0);
				var u = Part.World.Transform(topology.TrianglePoint(Face.Seed, 1) - a);
				var v = Part.World.Transform(topology.TrianglePoint(Face.Seed, 2) - a);
				return Vector3D.CrossProduct(u, v);
			}
		}

		public string ComponentName
		{
			get
			{
				var node = Part.Component.Node;
				return node.HasOriginalName ? node.Name : Part.Mesh.Name;
			}
		}
	}

	internal sealed class Measurement
	{
		public readonly MeasurementMode Mode;
		public readonly MeasurementAngle AngleMode;
		public readonly List<MeasurementPick> Picks = new List<MeasurementPick>(3);
		public bool Displayed;
		public bool Visible = true;
		public MeasurementBounds Bounds;

		public Measurement(MeasurementMode mode, MeasurementAngle angleMode, bool displayed)
		{
			Mode = mode;
			AngleMode = angleMode;
			Displayed = displayed;
		}

		public int RequiredPicks
		{
			get
			{
				if (Mode == MeasurementMode.Bounds) return 0;
				if (Mode == MeasurementMode.Edge) return 1;
				return Mode == MeasurementMode.Angle && AngleMode == MeasurementAngle.Points ? 3 : 2;
			}
		}

		public bool Complete { get { return Mode == MeasurementMode.Bounds ? Bounds != null : Picks.Count == RequiredPicks; } }

		public double Value
		{
			get
			{
				var first = Picks[0];
				switch (Mode)
				{
					case MeasurementMode.Distance:
						return AxisDelta.Length;
					case MeasurementMode.Edge:
						return first.EdgeDirection.Length;
					case MeasurementMode.Face:
						return MeasurementMath.PlaneSeparation(first.Position(Displayed), first.Normal,
							Picks[1].Position(Displayed), Picks[1].Normal);
					case MeasurementMode.Angle:
						if (AngleMode == MeasurementAngle.Edges)
							return MeasurementMath.Angle(first.EdgeDirection, Picks[1].EdgeDirection, true);
						if (AngleMode == MeasurementAngle.Planes || AngleMode == MeasurementAngle.Normals)
							return MeasurementMath.Angle(first.Normal, Picks[1].Normal, AngleMode == MeasurementAngle.Planes);
						var vertex = Picks[1].Position(Displayed);
						return MeasurementMath.Angle(first.Position(Displayed) - vertex, Picks[2].Position(Displayed) - vertex, false);
					default:
						return double.NaN;
				}
			}
		}

		public Vector3D AxisDelta { get { return Picks[1].Position(Displayed) - Picks[0].Position(Displayed); } }

		public string AssociatedComponents
		{
			get
			{
				if (Mode == MeasurementMode.Bounds)
					return Bounds == null ? "" : Bounds.Description;
				var names = new List<string>();
				foreach (var pick in Picks)
					if (!names.Contains(pick.ComponentName))
						names.Add(pick.ComponentName);
				return string.Join(" / ", names.ToArray());
			}
		}

		public string Space { get { return Displayed ? "Displayed geometry" : "Original assembly"; } }
	}

	internal sealed class MeasurementBounds
	{
		private readonly List<PartBounds> parts = new List<PartBounds>();
		public readonly Matrix3D Frame;
		private readonly Matrix3D inverse;
		public readonly bool Local;
		public readonly bool VisibleOnly;
		public readonly string Description;

		public MeasurementBounds(IEnumerable<SceneItem> selected, Matrix3D frame, bool local, bool visibleOnly, string description)
		{
			Frame = frame;
			inverse = frame;
			inverse.Invert();
			Local = local;
			VisibleOnly = visibleOnly;
			Description = description;
			foreach (var part in selected)
			{
				var bounds = part.Bounds;
				if (local)
				{
					var toLocal = part.World;
					toLocal.Append(inverse);
					bounds = Rect3D.Empty;
					foreach (var vertex in part.Mesh.Geometry.Positions)
						bounds.Union(toLocal.Transform(vertex));
				}
				parts.Add(new PartBounds { Part = part, Bounds = bounds });
			}
		}

		public Rect3D GetBounds(bool displayed, Predicate<SceneItem> isVisible, out bool anyVisible, out Vector3D anchor)
		{
			anyVisible = false;
			anchor = new Vector3D();
			ExplosionComponent common = null;
			bool multiple = false;
			var result = Rect3D.Empty;
			foreach (var entry in parts)
			{
				bool visible = isVisible(entry.Part);
				anyVisible |= visible;
				if (VisibleOnly && !visible)
					continue;
				var component = entry.Part.Component;
				if (common == null)
					common = component;
				else if (common != component)
					multiple = true;
				var bounds = entry.Bounds;
				if (displayed)
					bounds.Offset(inverse.Transform(component.Offset));
				result.Union(bounds);
			}
			// An original box for a single component follows its marker placement.
			// A multi-component assembly box stays in the measured assembly frame.
			if (!displayed && !multiple && common != null)
				anchor = common.Offset;
			return result;
		}

		private struct PartBounds
		{
			public SceneItem Part;
			public Rect3D Bounds;
		}
	}
}
