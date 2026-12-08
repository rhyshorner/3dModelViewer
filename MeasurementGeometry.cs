using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Media3D;

namespace ModelViewer
{
	internal sealed class MeasurementTopology
	{
		private static readonly double FeatureCosine = Math.Cos(12 * Math.PI / 180);
		private readonly MeshGeometry3D mesh;
		private readonly EdgeGeometry.WeldedVertices vertices;
		private readonly Dictionary<TriangleKey, int> triangles = new Dictionary<TriangleKey, int>();
		private readonly TopologyEdge[] triangleEdges;
		private readonly Vector3D[] normals;
		private readonly PlanarRegion[] regions;
		private readonly List<TopologyEdge>[] featureJunctions;

		public MeasurementTopology(SceneMesh source, EdgeGeometry.WeldedVertices welded, Func<bool> cancelled)
		{
			mesh = source.Geometry;
			vertices = welded;
			int count = mesh.TriangleIndices.Count / 3;
			triangleEdges = new TopologyEdge[count * 3];
			normals = new Vector3D[count];
			regions = new PlanarRegion[count];
			featureJunctions = new List<TopologyEdge>[vertices.Positions.Count];
			var edges = new Dictionary<long, TopologyEdge>();
			for (int triangle = 0; triangle < count; triangle++)
			{
				CheckCancellation(triangle, cancelled);
				int index = triangle * 3;
				int a = mesh.TriangleIndices[index], b = mesh.TriangleIndices[index + 1], c = mesh.TriangleIndices[index + 2];
				var key = new TriangleKey(a, b, c);
				if (!triangles.ContainsKey(key))
					triangles.Add(key, triangle);
				var normal = Vector3D.CrossProduct(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
				normal.Normalize();
				normals[triangle] = normal;
				a = vertices.Ids[a]; b = vertices.Ids[b]; c = vertices.Ids[c];
				triangleEdges[index] = AddEdge(edges, a, b, triangle);
				triangleEdges[index + 1] = AddEdge(edges, b, c, triangle);
				triangleEdges[index + 2] = AddEdge(edges, c, a, triangle);
			}
			int indexInEdges = 0;
			foreach (var edge in edges.Values)
			{
				CheckCancellation(indexInEdges++, cancelled);
				edge.Feature = edge.Count != 2 ||
					Math.Abs(Vector3D.DotProduct(normals[edge.First], normals[edge.Second])) < FeatureCosine;
				if (edge.Feature)
				{
					AddJunction(edge.A, edge);
					AddJunction(edge.B, edge);
				}
			}
		}

		private static void CheckCancellation(int index, Func<bool> cancelled)
		{
			if ((index & 4095) == 0 && cancelled != null && cancelled())
				throw new OperationCanceledException();
		}

		private static TopologyEdge AddEdge(Dictionary<long, TopologyEdge> edges, int a, int b, int triangle)
		{
			if (a == b)
				return null;
			int first = Math.Min(a, b), second = Math.Max(a, b);
			long key = ((long)first << 32) | (uint)second;
			TopologyEdge edge;
			if (!edges.TryGetValue(key, out edge))
			{
				edge = new TopologyEdge(first, second, triangle);
				edges.Add(key, edge);
			}
			else if (edge.First != triangle)
			{
				if (edge.Count == 1)
					edge.Second = triangle;
				edge.Count++;
			}
			return edge;
		}

		private void AddJunction(int vertex, TopologyEdge edge)
		{
			if (featureJunctions[vertex] == null)
				featureJunctions[vertex] = new List<TopologyEdge>();
			featureJunctions[vertex].Add(edge);
		}

		public PlanarRegion FindFace(int a, int b, int c, bool build, Func<bool> cancelled)
		{
			int triangle;
			if (!triangles.TryGetValue(new TriangleKey(a, b, c), out triangle))
				return null;
			return regions[triangle] ?? (build ? BuildRegion(triangle, cancelled) : null);
		}

		private PlanarRegion BuildRegion(int seed, Func<bool> cancelled)
		{
			var region = new PlanarRegion(this, seed);
			var list = region.Triangles;
			list.Add(seed);
			regions[seed] = region;
			var normal = normals[seed];
			Point3D origin = TrianglePoint(seed, 0);
			double totalArea = 0;
			var weightedCentre = new Vector3D();
			for (int i = 0; i < list.Count; i++)
			{
				CheckCancellation(i, cancelled);
				int triangle = list[i];
				var a = TrianglePoint(triangle, 0) - origin;
				var b = TrianglePoint(triangle, 1) - origin;
				var c = TrianglePoint(triangle, 2) - origin;
				double area = Vector3D.CrossProduct(b - a, c - a).Length;
				totalArea += area;
				weightedCentre += (a + b + c) * (area / 3);
				for (int side = 0; side < 3; side++)
				{
					var edge = triangleEdges[triangle * 3 + side];
					if (edge == null || edge.Count != 2)
						continue;
					int other = edge.First == triangle ? edge.Second : edge.First;
					if (regions[other] != null || Math.Abs(Vector3D.DotProduct(normal, normals[other])) < 1 - 1e-10)
						continue;
					if (!OnPlane(other, origin, normal))
						continue;
					regions[other] = region;
					list.Add(other);
				}
			}
			region.Centre = totalArea > 0 ? origin + weightedCentre / totalArea : origin;

			var features = new List<TopologyEdge>();
			var added = new HashSet<TopologyEdge>();
			for (int i = 0; i < list.Count; i++)
			{
				CheckCancellation(i, cancelled);
				int triangle = list[i];
				for (int side = 0; side < 3; side++)
				{
					var edge = triangleEdges[triangle * 3 + side];
					if (edge == null || (edge.Count == 2 && regions[edge.First] == region && regions[edge.Second] == region))
						continue;
					if (added.Add(edge))
					{
						region.Boundary.Add(edge);
						if (edge.Feature)
							features.Add(edge);
					}
				}
			}
			if (features.Count > 0)
				region.Features = new FeatureTree(this, features, 0, features.Count);
			return region;
		}

		private bool OnPlane(int triangle, Point3D origin, Vector3D normal)
		{
			for (int corner = 0; corner < 3; corner++)
				if (Math.Abs(Vector3D.DotProduct(TrianglePoint(triangle, corner) - origin, normal)) > vertices.Tolerance)
					return false;
			return true;
		}

		public Point3D TrianglePoint(int triangle, int corner)
		{
			return mesh.Positions[mesh.TriangleIndices[3 * triangle + corner]];
		}

		public Point3D Vertex(int index)
		{
			return vertices.Positions[index];
		}

		public StraightEdge GetStraightEdge(TopologyEdge edge)
		{
			if (edge.Straight != null)
				return edge.Straight;
			Point3D origin = Vertex(edge.A);
			Vector3D direction = Vertex(edge.B) - origin;
			direction.Normalize();
			var chain = new List<TopologyEdge> { edge };
			int a = Extend(edge, edge.A, origin, -direction, chain);
			int b = Extend(edge, edge.B, origin, direction, chain);
			var straight = new StraightEdge(Vertex(a), Vertex(b));
			foreach (var member in chain)
				member.Straight = straight;
			return straight;
		}

		private int Extend(TopologyEdge previous, int vertex, Point3D origin, Vector3D direction, List<TopologyEdge> chain)
		{
			while (true)
			{
				TopologyEdge next = null;
				int nextVertex = vertex;
				foreach (var edge in featureJunctions[vertex])
				{
					if (edge == previous)
						continue;
					int other = edge.A == vertex ? edge.B : edge.A;
					var step = Vertex(other) - Vertex(vertex);
					double length = step.Length;
					// Compare to the original straight line on every step. A chain of
					// shallow turns on a tessellated curve must never become a straight edge.
					if (Vector3D.DotProduct(step, direction) < length * (1 - 1e-10) ||
						Vector3D.CrossProduct(Vertex(other) - origin, direction).Length > vertices.Tolerance)
						continue;
					if (next != null)
						return vertex;
					next = edge;
					nextVertex = other;
				}
				if (next == null)
					return vertex;
				chain.Add(next);
				previous = next;
				vertex = nextVertex;
			}
		}

		internal sealed class TopologyEdge
		{
			public readonly int A, B, First;
			public int Second, Count = 1;
			public bool Feature;
			public StraightEdge Straight;

			public TopologyEdge(int a, int b, int first)
			{
				A = a; B = b; First = first;
			}
		}

		internal sealed class StraightEdge
		{
			public readonly Point3D A, B;
			public StraightEdge(Point3D a, Point3D b) { A = a; B = b; }
		}

		internal sealed class PlanarRegion
		{
			public readonly MeasurementTopology Topology;
			public readonly int Seed;
			public readonly List<int> Triangles = new List<int>();
			public readonly List<TopologyEdge> Boundary = new List<TopologyEdge>();
			public Point3D Centre;
			public FeatureTree Features;

			public PlanarRegion(MeasurementTopology topology, int seed)
			{
				Topology = topology;
				Seed = seed;
			}
		}

		internal sealed class FeatureTree
		{
			private Rect3D bounds = Rect3D.Empty;
			private readonly FeatureTree left, right;
			private readonly List<TopologyEdge> edges;
			private readonly int start, count;

			public FeatureTree(MeasurementTopology topology, List<TopologyEdge> items, int start, int count)
			{
				for (int i = start; i < start + count; i++)
				{
					bounds.Union(topology.Vertex(items[i].A));
					bounds.Union(topology.Vertex(items[i].B));
				}
				if (count <= 12)
				{
					edges = items;
					this.start = start;
					this.count = count;
					return;
				}
				int axis = bounds.SizeX >= Math.Max(bounds.SizeY, bounds.SizeZ) ? 0 : bounds.SizeY >= bounds.SizeZ ? 1 : 2;
				items.Sort(start, count, new EdgeComparer(topology, axis));
				int half = count / 2;
				left = new FeatureTree(topology, items, start, half);
				right = new FeatureTree(topology, items, start + half, count - half);
			}

			private static double Coordinate(Point3D point, int axis)
			{
				return axis == 0 ? point.X : axis == 1 ? point.Y : point.Z;
			}

			private sealed class EdgeComparer : IComparer<TopologyEdge>
			{
				private readonly MeasurementTopology topology;
				private readonly int axis;
				public EdgeComparer(MeasurementTopology topology, int axis) { this.topology = topology; this.axis = axis; }
				public int Compare(TopologyEdge a, TopologyEdge b)
				{
					return Coordinate(topology.Vertex(a.A), axis).CompareTo(Coordinate(topology.Vertex(b.A), axis));
				}
			}

			public void Collect(ViewportProjection projection, Matrix3D world, Rect target, List<TopologyEdge> result)
			{
				if (!projection.MayIntersect(bounds, world, target))
					return;
				if (edges != null)
				{
					for (int i = start; i < start + count; i++)
						result.Add(edges[i]);
					return;
				}
				left.Collect(projection, world, target, result);
				right.Collect(projection, world, target, result);
			}
		}

		private struct TriangleKey : IEquatable<TriangleKey>
		{
			private readonly int a, b, c;
			public TriangleKey(int x, int y, int z)
			{
				a = Math.Min(x, Math.Min(y, z));
				c = Math.Max(x, Math.Max(y, z));
				b = (int)((long)x + y + z - a - c);
			}
			public bool Equals(TriangleKey other) { return a == other.a && b == other.b && c == other.c; }
			public override bool Equals(object obj) { return obj is TriangleKey && Equals((TriangleKey)obj); }
			public override int GetHashCode() { return unchecked((a * 73856093) ^ (b * 19349663) ^ (c * 83492791)); }
		}
	}

	internal struct ViewportProjection
	{
		private readonly Point3D eye;
		private readonly Vector3D forward, right, up;
		private readonly bool perspective;
		private readonly double scale, near;
		public readonly Rect Screen;

		public ViewportProjection(ProjectionCamera camera, double width, double height)
		{
			eye = camera.Position;
			forward = camera.LookDirection;
			forward.Normalize();
			right = Vector3D.CrossProduct(forward, camera.UpDirection);
			right.Normalize();
			up = Vector3D.CrossProduct(right, forward);
			near = camera.NearPlaneDistance;
			var perspectiveCamera = camera as PerspectiveCamera;
			perspective = perspectiveCamera != null;
			scale = perspective ? width / (2 * Math.Tan(perspectiveCamera.FieldOfView * Math.PI / 360)) :
				width / ((OrthographicCamera)camera).Width;
			Screen = new Rect(0, 0, width, height);
		}

		public bool Project(Point3D position, out Point point, out double depth)
		{
			var relative = position - eye;
			depth = Vector3D.DotProduct(relative, forward);
			point = new Point();
			if (!(depth >= near) || (perspective && depth <= 0))
				return false;
			double factor = perspective ? scale / depth : scale;
			point = new Point(Screen.Width * 0.5 + factor * Vector3D.DotProduct(relative, right),
				Screen.Height * 0.5 - factor * Vector3D.DotProduct(relative, up));
			return !double.IsInfinity(point.X) && !double.IsInfinity(point.Y) &&
				!double.IsNaN(point.X) && !double.IsNaN(point.Y);
		}

		public bool Project(Point3D position, out Point point)
		{
			double depth;
			return Project(position, out point, out depth);
		}

		public bool ProjectSegment(Point3D a, Point3D b, out Point first, out Point second, out double from, out double to,
			out double firstDepth, out double secondDepth)
		{
			double da = Vector3D.DotProduct(a - eye, forward), db = Vector3D.DotProduct(b - eye, forward);
			from = 0; to = 1;
			first = second = new Point();
			firstDepth = secondDepth = 0;
			double clip = Math.Max(near * 1.0000001, 1e-30);
			if (da < clip && db < clip)
				return false;
			if (da < clip) from = (clip - da) / (db - da);
			if (db < clip) to = (clip - da) / (db - da);
			var delta = b - a;
			return Project(a + delta * from, out first, out firstDepth) &&
				Project(a + delta * to, out second, out secondDepth);
		}

		public double NearestOnSegment(Point cursor, Point3D a, Point3D b, out double parameter)
		{
			Point first, second;
			double from, to, da, db;
			parameter = 0;
			if (!ProjectSegment(a, b, out first, out second, out from, out to, out da, out db))
				return double.PositiveInfinity;
			var line = second - first;
			double screenT = line.LengthSquared == 0 ? 0 :
				Math.Max(0, Math.Min(1, Vector.Multiply(cursor - first, line) / line.LengthSquared));
			double t = perspective ? screenT * da / (db * (1 - screenT) + da * screenT) : screenT;
			parameter = from + (to - from) * t;
			return (cursor - (first + line * screenT)).LengthSquared;
		}

		public bool MayIntersect(Rect3D bounds, Matrix3D world, Rect target)
		{
			var projected = Rect.Empty;
			for (int i = 0; i < 8; i++)
			{
				Point point;
				if (!Project(world.Transform(MeasurementMath.Corner(bounds, i)), out point))
					return true; // A box crossing the near plane has no finite projected corner bounds.
				projected.Union(point);
			}
			return projected.IntersectsWith(target);
		}
	}
}
