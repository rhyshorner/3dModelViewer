using System;
using System.Collections.Generic;
using System.Windows.Media.Media3D;

namespace ModelViewer
{
	internal static class EdgeGeometry
	{
		public const int InstanceBudget = 90000;
		private const int MeshBudget = 30000;
		private const int EdgesToInspect = 180000;
		private const int IndicesPerEdge = 18;

		public static MeshGeometry3D Get(SceneMesh mesh, bool featuresOnly, double angle, double thickness)
		{
			if (featuresOnly)
				return Get(mesh, true, angle, thickness, ref mesh.FeatureEdges);
			return Get(mesh, false, 0, thickness, ref mesh.AllEdges);
		}

		private static MeshGeometry3D Get(SceneMesh mesh, bool featuresOnly, double angle,
			double thickness, ref Cache cache)
		{
			if (cache == null)
				cache = BuildAdjacency(mesh, featuresOnly);
			if (cache.Edges == null || (angle == cache.Angle && thickness == cache.Thickness))
				return cache.Geometry;

			cache.Angle = angle;
			cache.Thickness = thickness;
			cache.Geometry = BuildTubes(cache, featuresOnly);
			return cache.Geometry;
		}

		public static int Count(MeshGeometry3D geometry)
		{
			return geometry.TriangleIndices.Count / IndicesPerEdge;
		}

		private static Cache BuildAdjacency(SceneMesh mesh, bool featuresOnly)
		{
			var source = mesh.Geometry;
			var cache = new Cache();
			// Bound the weld pass as well as the edge dictionary and generated geometry.
			if (source.TriangleIndices.Count / 3 > EdgesToInspect * 2)
				return cache;

			var vertices = featuresOnly ? GetWeldedVertices(mesh) : new WeldedVertices(source, false);
			cache.Scale = vertices.Scale;
			if (!(cache.Scale > 0) || double.IsInfinity(cache.Scale))
				return cache;

			var welded = vertices.Ids;
			var edges = new Dictionary<EdgeKey, Edge>();
			var indices = source.TriangleIndices;
			int scanLimit = featuresOnly ? EdgesToInspect : MeshBudget;
			for (int i = 0; i + 2 < indices.Count; i += 3)
			{
				int a = welded[indices[i]];
				int b = welded[indices[i + 1]];
				int c = welded[indices[i + 2]];
				if (a == b || b == c || c == a)
					continue;
				// Use source planes so welding cannot tilt a coplanar face.
				Point3D first = source.Positions[indices[i]];
				var normal = Vector3D.CrossProduct(source.Positions[indices[i + 1]] - first,
					source.Positions[indices[i + 2]] - first);
				if (!(normal.LengthSquared > 0) || double.IsInfinity(normal.LengthSquared))
					continue;
				normal.Normalize();
				AddEdge(edges, a, b, normal);
				AddEdge(edges, b, c, normal);
				AddEdge(edges, c, a, normal);

				if (edges.Count > scanLimit)
					return cache;
			}

			cache.Positions = vertices.Positions;
			cache.Edges = edges.Values;
			return cache;
		}

		public static WeldedVertices GetWeldedVertices(SceneMesh mesh)
		{
			if (mesh.WeldedVertices == null)
				mesh.WeldedVertices = new WeldedVertices(mesh.Geometry, true);
			return mesh.WeldedVertices;
		}

		internal sealed class WeldedVertices
		{
			public readonly double Scale;
			public readonly double Tolerance;
			public readonly List<Point3D> Positions = new List<Point3D>();
			public readonly int[] Ids;

			public WeldedVertices(MeshGeometry3D source, bool spatial) : this(source, spatial, null) { }

			public WeldedVertices(MeshGeometry3D source, bool spatial, Func<bool> cancelled)
			{
				Rect3D bounds = source.Bounds;
				Scale = new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ).Length;
				// Assimp positions are single precision. Allow a few rounding steps
				// while retaining the imported triangle geometry and planes.
				Tolerance = Scale * 0.000001;
				Ids = new int[source.Positions.Count];
				var positionIds = new Dictionary<Point3D, int>();
				var cells = new Dictionary<Cell, List<int>>();
				for (int i = 0; i < Ids.Length; i++)
				{
					if ((i & 4095) == 0 && cancelled != null && cancelled())
						throw new OperationCanceledException();
					var point = source.Positions[i];
					int id;
					if (!positionIds.TryGetValue(point, out id))
					{
						id = spatial && Tolerance > 0 && !double.IsInfinity(Tolerance) ?
							Weld(point, bounds.Location, Tolerance, Positions, cells) : Positions.Count;
						if (id == Positions.Count)
							Positions.Add(point);
						positionIds.Add(point, id);
					}
					Ids[i] = id;
				}
			}
		}

		private static int Weld(Point3D point, Point3D origin, double tolerance,
			List<Point3D> positions, Dictionary<Cell, List<int>> cells)
		{
			var offset = (point - origin) / tolerance;
			var cell = new Cell((int)Math.Floor(offset.X), (int)Math.Floor(offset.Y), (int)Math.Floor(offset.Z));
			double closest = tolerance * tolerance;
			int match = positions.Count;
			for (int x = -1; x <= 1; x++)
				for (int y = -1; y <= 1; y++)
					for (int z = -1; z <= 1; z++)
					{
						List<int> neighbours;
						if (!cells.TryGetValue(new Cell(cell.X + x, cell.Y + y, cell.Z + z), out neighbours))
							continue;
						foreach (int id in neighbours)
						{
							double distance = (positions[id] - point).LengthSquared;
							if (distance < closest || (distance == closest && id < match))
							{
								match = id;
								closest = distance;
							}
						}
					}
			if (match == positions.Count)
			{
				List<int> members;
				if (!cells.TryGetValue(cell, out members))
					cells.Add(cell, members = new List<int>());
				members.Add(match);
			}
			return match;
		}

		private static MeshGeometry3D BuildTubes(Cache cache, bool featuresOnly)
		{
			var result = new MeshGeometry3D();
			double radius = cache.Scale * 0.00105 * cache.Thickness;
			double cosine = Math.Cos(cache.Angle * Math.PI / 180);
			int count = 0;
			foreach (var edge in cache.Edges)
			{
				// Preserve boundaries and ambiguous non-manifold junctions.
				if (featuresOnly && edge.Faces == 2 && edge.Alignment >= cosine - 1e-12)
					continue;
				if (++count > MeshBudget)
					return null;

				AddTube(result, cache.Positions[edge.Start], cache.Positions[edge.End], radius);
			}

			result.Freeze();
			return result;
		}

		private static void AddEdge(Dictionary<EdgeKey, Edge> edges, int start, int end, Vector3D normal)
		{
			int a = Math.Min(start, end);
			int b = Math.Max(start, end);
			// Orient each face against the canonical edge direction. This makes the
			// dihedral test independent of source winding and preserves folded seams.
			if (start != a)
				normal = -normal;
			var key = new EdgeKey(a, b);
			Edge edge;
			if (edges.TryGetValue(key, out edge))
			{
				edge.Faces++;
				edge.Alignment = -Vector3D.DotProduct(edge.Normal, normal);
			}
			else
			{
				edges.Add(key, new Edge { Start = a, End = b, Faces = 1, Normal = normal });
			}
		}

		public static void AddTube(MeshGeometry3D mesh, Point3D start, Point3D end, double radius)
		{
			var axis = end - start;
			axis.Normalize();
			var reference = Math.Abs(axis.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0);
			var u = Vector3D.CrossProduct(axis, reference);
			u.Normalize();
			var v = Vector3D.CrossProduct(axis, u);
			int index = mesh.Positions.Count;
			for (int side = 0; side < 3; side++)
			{
				double angle = side * 2 * Math.PI / 3;
				var offset = (u * Math.Cos(angle) + v * Math.Sin(angle)) * radius;
				mesh.Positions.Add(start + offset);
				mesh.Positions.Add(end + offset);
			}

			for (int side = 0; side < 3; side++)
			{
				int a = index + side * 2;
				int b = index + (side + 1) % 3 * 2;
				mesh.TriangleIndices.Add(a);
				mesh.TriangleIndices.Add(b);
				mesh.TriangleIndices.Add(a + 1);
				mesh.TriangleIndices.Add(a + 1);
				mesh.TriangleIndices.Add(b);
				mesh.TriangleIndices.Add(b + 1);
			}
		}

		private struct EdgeKey : IEquatable<EdgeKey>
		{
			private readonly int start;
			private readonly int end;

			public EdgeKey(int start, int end)
			{
				this.start = start;
				this.end = end;
			}

			public bool Equals(EdgeKey other)
			{
				return start == other.start && end == other.end;
			}

			public override bool Equals(object other)
			{
				return other is EdgeKey && Equals((EdgeKey)other);
			}

			public override int GetHashCode()
			{
				// Mixing each index independently avoids collisions between adjacent
				// vertices in regularly indexed meshes.
				return unchecked((start * 73856093) ^ (end * 19349663));
			}
		}

		internal sealed class Cache
		{
			public double Scale;
			public double Angle;
			public double Thickness;
			public List<Point3D> Positions;
			public ICollection<Edge> Edges;
			public MeshGeometry3D Geometry;
		}

		private struct Cell : IEquatable<Cell>
		{
			public readonly int X;
			public readonly int Y;
			public readonly int Z;

			public Cell(int x, int y, int z)
			{
				X = x;
				Y = y;
				Z = z;
			}

			public bool Equals(Cell other)
			{
				return X == other.X && Y == other.Y && Z == other.Z;
			}

			public override bool Equals(object other)
			{
				return other is Cell && Equals((Cell)other);
			}

			public override int GetHashCode()
			{
				return unchecked((X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791));
			}
		}

		internal sealed class Edge
		{
			public int Start;
			public int End;
			public int Faces;
			public Vector3D Normal;
			public double Alignment;
		}
	}
}
