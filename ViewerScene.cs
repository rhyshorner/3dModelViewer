using Assimp;
using Assimp.Unmanaged;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media.Media3D;
using Vector3D = System.Windows.Media.Media3D.Vector3D;

namespace ModelViewer
{
	internal sealed class SceneItem
	{
		public readonly string Name;
		public readonly SceneItem Parent;
		public readonly List<SceneItem> Children = new List<SceneItem>();
		public readonly Matrix3D World;
		public readonly SceneMesh Mesh;
		public readonly bool HasOriginalName;
		public ExplosionComponent Component;
		public readonly Rect3D Bounds;
		public bool Visible = true;

		public SceneItem(string name, SceneItem parent, Matrix3D world, SceneMesh mesh, bool hasOriginalName)
		{
			Name = name;
			HasOriginalName = hasOriginalName;
			Parent = parent;
			World = world;
			Mesh = mesh;
			Bounds = Rect3D.Empty;
			if (mesh != null)
			{
				foreach (Point3D p in mesh.Geometry.Positions)
				{
					Point3D point = world.Transform(p);
					if (!IsFinite(point.X) || !IsFinite(point.Y) || !IsFinite(point.Z))
						throw new AssimpException("The model contains an invalid node transformation.");

					Bounds.Union(point);
				}
			}
		}

		private static bool IsFinite(double value)
		{
			return !double.IsNaN(value) && !double.IsInfinity(value);
		}
	}

	internal sealed class SceneMesh
	{
		public readonly string Name;
		public readonly string Material;
		public readonly MeshGeometry3D Geometry;
		public EdgeGeometry.Cache AllEdges;
		public EdgeGeometry.Cache FeatureEdges;
		public EdgeGeometry.WeldedVertices WeldedVertices;
		public MeasurementTopology MeasurementTopology;

		public SceneMesh(string name, string material, MeshGeometry3D geometry)
		{
			Name = name;
			Material = material;
			Geometry = geometry;
		}
	}

	internal sealed class ViewerScene
	{
		public SceneItem Root;
		public readonly List<SceneItem> Parts = new List<SceneItem>();
		public readonly List<ExplosionComponent> Components = new List<ExplosionComponent>();
		public Rect3D Bounds = Rect3D.Empty;
		public long VertexCount;
		public long TriangleCount;
		public readonly string CoordinateDescription;
		public double MetresPerModelUnit;
		public string MeasurementUnitSource;

		private ViewerScene(string extension)
		{
			switch (extension)
			{
				case ".glb":
				case ".gltf":
					CoordinateDescription = "Metres · Y up";
					MetresPerModelUnit = 1;
					MeasurementUnitSource = "glTF uses metres";
					break;
				case ".dae":
				case ".zae":
					CoordinateDescription = "Metres · Y up (Assimp COLLADA import)";
					MetresPerModelUnit = 1;
					MeasurementUnitSource = "Assimp normalizes COLLADA to metres";
					break;
				case ".stl":
				case ".obj":
				case ".ply":
					CoordinateDescription = "Units and up axis unspecified";
					break;
				default:
					CoordinateDescription = "Imported units and axes";
					break;
			}
		}

		public static List<string> GetSupportedExtensions()
		{
			var extensions = new HashSet<string>(StringComparer.Ordinal);
			foreach (string format in LoadAssimp().GetExtensionList())
			{
				string extension = "." + format.Trim().TrimStart('*', '.').ToLowerInvariant();
				if (extension.Length > 1 && !IsExcludedCadExtension(extension))
					extensions.Add(extension);
			}

			var sorted = new List<string>(extensions);
			sorted.Sort(StringComparer.Ordinal);
			return sorted;
		}

		private static bool IsExcludedCadExtension(string extension)
		{
			return extension == ".step" || extension == ".stp" ||
				extension == ".iges" || extension == ".igs" || extension == ".stpz";
		}

		private static AssimpLibrary LoadAssimp()
		{
			var library = AssimpLibrary.Instance;
			if (!library.IsLibraryLoaded)
			{
				try
				{
					if (!library.LoadLibrary())
						throw new DllNotFoundException("Assimp could not locate its native library.");
				}
				catch (AssimpException ex)
				{
					throw new DllNotFoundException(ex.Message, ex);
				}
			}
			return library;
		}

		public static ViewerScene Import(string path)
		{
			path = Path.GetFullPath(path);
			string extension = Path.GetExtension(path).ToLowerInvariant();
			if (IsExcludedCadExtension(extension))
				throw new AssimpException("STEP and IGES files are unsupported. Use a mesh export such as STL or OBJ.");

			LoadAssimp();
			var result = new ViewerScene(extension);
			using (var importer = new AssimpContext())
			{
				// Import by path so Assimp can find companion files. Keep the importer's node
				// transforms, including any format-specific axis and unit conversions.
				var scene = importer.ImportFile(path, PostProcessSteps.Triangulate);
				if (scene != null && scene.RootNode != null)
				{
					// Assimp 5.0 exposes the FBX centimetres-per-unit metadata and
					// leaves vertex and node coordinates in those units for this import.
					if (extension == ".fbx")
					{
						Metadata.Entry unit;
						if (scene.Metadata.TryGetValue("UnitScaleFactor", out unit) && unit.Data is double)
						{
							double scale = (double)unit.Data / 100;
							if (scale > 0 && !double.IsInfinity(scale))
							{
								result.MetresPerModelUnit = scale;
								result.MeasurementUnitSource = "FBX unit scale metadata";
							}
						}
					}
					var meshes = new SceneMesh[scene.MeshCount];
					for (int i = 0; i < meshes.Length; i++)
					{
						var mesh = scene.Meshes[i];
						var geometry = CreateGeometry(mesh);
						if (geometry.TriangleIndices.Count == 0)
							continue;

						string material = null;
						if ((uint)mesh.MaterialIndex < (uint)scene.MaterialCount)
						{
							var source = scene.Materials[mesh.MaterialIndex];
							if (source.HasName)
								material = source.Name;
						}

						geometry.Freeze();
						meshes[i] = new SceneMesh(NameOrDefault(mesh.Name, "Unnamed mesh"), material, geometry);
					}

					result.Root = result.AddNode(scene.RootNode, null, meshes);
				}
			}

			if (result.Bounds.IsEmpty)
				throw new AssimpException("The file contains no valid triangles to display.");

			return result;
		}

		private SceneItem AddNode(Node node, SceneItem parent, SceneMesh[] meshes)
		{
			var m = node.Transform;
			// Assimp uses column vectors. WPF uses row vectors and applies the local matrix first.
			var world = new Matrix3D(m.A1, m.B1, m.C1, m.D1, m.A2, m.B2, m.C2, m.D2,
				m.A3, m.B3, m.C3, m.D3, m.A4, m.B4, m.C4, m.D4);
			if (parent != null)
				world.Append(parent.World);

			var item = new SceneItem(NameOrDefault(node.Name, "Unnamed node"), parent, world, null,
				!string.IsNullOrEmpty(node.Name) && node.Name.Trim().Length != 0);
			foreach (int index in node.MeshIndices)
			{
				if ((uint)index >= (uint)meshes.Length || meshes[index] == null)
					continue;

				var mesh = meshes[index];
				var part = new SceneItem(mesh.Name, item, world, mesh, false);
				if (part.Bounds.SizeX == 0 && part.Bounds.SizeY == 0 && part.Bounds.SizeZ == 0)
					continue;

				item.Children.Add(part);
				Parts.Add(part);
				if (item.Component == null)
				{
					item.Component = new ExplosionComponent(item);
					Components.Add(item.Component);
				}
				part.Component = item.Component;
				item.Component.Bounds.Union(part.Bounds);
				Bounds.Union(part.Bounds);
				VertexCount += mesh.Geometry.Positions.Count;
				TriangleCount += mesh.Geometry.TriangleIndices.Count / 3;
			}

			foreach (var child in node.Children)
				item.Children.Add(AddNode(child, item, meshes));

			return item;
		}

		private static string NameOrDefault(string name, string fallback)
		{
			return string.IsNullOrEmpty(name) || name.Trim().Length == 0 ? fallback : name;
		}

		private static MeshGeometry3D CreateGeometry(Mesh mesh)
		{
			var geometry = new MeshGeometry3D();
			int vertexCount = mesh.VertexCount;
			var positionIndices = new int[vertexCount];
			var faceNormals = new Vector3D[vertexCount];

			foreach (var face in mesh.Faces)
			{
				if (face.IndexCount != 3)
					continue;

				int a = face.Indices[0];
				int b = face.Indices[1];
				int c = face.Indices[2];
				if ((uint)a >= (uint)vertexCount || (uint)b >= (uint)vertexCount ||
					(uint)c >= (uint)vertexCount)
					continue;

				Point3D first = ToPoint(mesh.Vertices[a]);
				Point3D second = ToPoint(mesh.Vertices[b]);
				Point3D third = ToPoint(mesh.Vertices[c]);
				var normal = Vector3D.CrossProduct(second - first, third - first);
				if (!IsFinite(normal) || normal.LengthSquared == 0)
					continue;

				AddTriangleVertex(geometry, positionIndices, a, first);
				AddTriangleVertex(geometry, positionIndices, b, second);
				AddTriangleVertex(geometry, positionIndices, c, third);

				// Accumulate area-weighted face normals for vertices without a usable imported normal.
				faceNormals[a] += normal;
				faceNormals[b] += normal;
				faceNormals[c] += normal;
			}

			var normals = new Vector3D[geometry.Positions.Count];
			for (int i = 0; i < vertexCount; i++)
			{
				if (positionIndices[i] == 0)
					continue;

				Vector3D normal = new Vector3D();
				if (i < mesh.Normals.Count)
				{
					var imported = mesh.Normals[i];
					normal = new Vector3D(imported.X, imported.Y, imported.Z);
				}

				if (!IsFinite(normal) || normal.LengthSquared == 0)
					normal = faceNormals[i];

				if (normal.LengthSquared == 0)
					normal = new Vector3D(0, 1, 0);
				else
					normal.Normalize();

				normals[positionIndices[i] - 1] = normal;
			}

			geometry.Normals = new Vector3DCollection(normals);
			return geometry;
		}

		private static Point3D ToPoint(Assimp.Vector3D vector)
		{
			return new Point3D(vector.X, vector.Y, vector.Z);
		}

		private static bool IsFinite(Vector3D vector)
		{
			double lengthSquared = vector.LengthSquared;
			return !double.IsNaN(lengthSquared) && !double.IsInfinity(lengthSquared);
		}

		private static void AddTriangleVertex(MeshGeometry3D geometry, int[] positionIndices,
			int sourceIndex, Point3D position)
		{
			// Zero marks a source vertex that hasn't been used by a valid triangle.
			if (positionIndices[sourceIndex] == 0)
			{
				geometry.Positions.Add(position);
				positionIndices[sourceIndex] = geometry.Positions.Count;
			}

			geometry.TriangleIndices.Add(positionIndices[sourceIndex] - 1);
		}

	}
}
