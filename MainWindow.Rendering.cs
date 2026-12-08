using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace ModelViewer
{
	public partial class MainWindow
	{
		private enum RenderingPreset { XRay, Cad, Smooth, Solid, Features, Mesh, Custom }
		private static readonly Color Highlight = Color.FromRgb(105, 166, 232);
		private readonly Dictionary<SceneItem, PartDisplay> displays = new Dictionary<SceneItem, PartDisplay>();
		private readonly Dictionary<Model3D, SceneItem> hitParts = new Dictionary<Model3D, SceneItem>();
		private readonly Viewport3D pickViewport = new Viewport3D();
		private static readonly Vector3D[] WorldAxes =
		{
			new Vector3D(1, 0, 0), new Vector3D(0, 1, 0), new Vector3D(0, 0, 1)
		};
		private readonly Line[] axisLines = new Line[3];
		private readonly TextBlock[] axisLabels = new TextBlock[3];
		private MeshGeometry3D groundGrid;
		private bool applyingPreset;
		private bool applyingRenderingPreset;
		private RenderingPreset basePreset;
		private object[] presetSettings;
		private readonly List<TransparentModel> transparentModels = new List<TransparentModel>();
		private Model3DGroup transparentGroup;
		private Vector3D? sortedCameraBack;
		private int omittedEdges;
		private int visibleParts;
		private Color modelColour;
		private Color edgeColour;
		private Color backgroundColour;
		private Color? lightBackground;
		private Color? darkBackground;
		private bool updatingBackground;
		private Color ambientColour = Colors.White;
		private Color directionalColour = Colors.White;

		private void RenderMode_Changed(object sender, SelectionChangedEventArgs e)
		{
			if (uiReady && !applyingRenderingPreset && RenderMode.SelectedIndex >= 0 &&
				RenderMode.SelectedIndex < (int)RenderingPreset.Custom)
				ApplyRenderingPreset((RenderingPreset)RenderMode.SelectedIndex);
		}

		private void ApplyRenderingPreset(RenderingPreset preset)
		{
			applyingRenderingPreset = true;
			basePreset = preset;
			RenderMode.SelectedIndex = (int)preset;
			bool xray = preset == RenderingPreset.XRay;
			bool wire = preset == RenderingPreset.Features || preset == RenderingPreset.Mesh;
			SurfaceOpacity.Value = xray ? 15 : wire ? 0 : 100;
			UniformToggle.IsChecked = preset == RenderingPreset.Solid;
			EdgesToggle.IsChecked = xray || wire || preset == RenderingPreset.Cad;
			FeaturesToggle.IsChecked = preset != RenderingPreset.Mesh;
			BackfacesToggle.IsChecked = !xray;
			GridToggle.IsChecked = true;
			ModelColour.Text = xray ? "#D9D2C5" : "#B6C2D0";
			EdgeColour.Text = "#526270";
			EdgeOpacity.Value = 100;
			EdgeThickness.Value = 1;
			FeatureAngle.Value = 12;
			ReadHex(ModelColour, out modelColour);
			ReadHex(EdgeColour, out edgeColour);
			if (darkTheme)
				darkBackground = null;
			else
				lightBackground = null;
			ApplyViewportTheme();
			ApplyLightingPreset(xray ? 6 : 0);
			presetSettings = RenderingSettings();
			applyingRenderingPreset = false;
			RefreshRendering();
		}

		private object[] RenderingSettings()
		{
			return new object[] { SurfaceOpacity.Value, UniformToggle.IsChecked, EdgesToggle.IsChecked,
				FeaturesToggle.IsChecked, BackfacesToggle.IsChecked, GridToggle.IsChecked, modelColour, edgeColour,
				EdgeOpacity.Value, EdgeThickness.Value, FeatureAngle.Value, darkTheme ? darkBackground : lightBackground,
				ambientColour, directionalColour, AmbientLevel.Value, DirectionalLevel.Value, LightAzimuth.Value,
				LightElevation.Value, FollowCamera.IsChecked };
		}

		private void UpdateRenderingPresetLabel()
		{
			if (applyingRenderingPreset || presetSettings == null)
				return;
			object[] settings = RenderingSettings();
			bool changed = false;
			for (int i = 0; i < settings.Length; i++)
				changed |= !object.Equals(settings[i], presetSettings[i]);
			applyingRenderingPreset = true;
			RenderMode.SelectedIndex = (int)(changed ? RenderingPreset.Custom : basePreset);
			applyingRenderingPreset = false;
		}

		private void ResetRendering_Click(object sender, RoutedEventArgs e)
		{
			ApplyRenderingPreset(RenderingPreset.XRay);
		}

		private void RenderingValue_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if (uiReady && !applyingRenderingPreset)
				RefreshRendering();
		}

		private void RefreshRendering()
		{
			UpdateRenderingPresetLabel();
			double opacity = SurfaceOpacity.Value / 100;
			double edgeOpacity = EdgeOpacity.Value / 100;
			bool edges = EdgesToggle.IsChecked == true && edgeOpacity > 0;
			bool featureEdges = FeaturesToggle.IsChecked == true;
			bool backfaces = BackfacesToggle.IsChecked == true;
			bool flat = UniformToggle.IsChecked == true;
			int edgeBudget = EdgeGeometry.InstanceBudget;
			omittedEdges = visibleParts = 0;
			hitParts.Clear();
			transparentModels.Clear();
			sortedCameraBack = null;

			var surfaces = new Model3DGroup();
			var outlines = new Model3DGroup();
			var pickSurfaces = new Model3DGroup();
			transparentGroup = new Model3DGroup();
			if (scene != null)
			{
				foreach (var component in scene.Components)
					component.Visible = false;
				var surfaceMaterial = SurfaceMaterial(modelColour, opacity, flat);
				var selectedMaterial = SurfaceMaterial(Highlight, opacity, flat);
				var fallbackMaterial = Shaded(modelColour, 1);
				var selectedFallback = Shaded(Highlight, 1);
				var edgeMaterial = Uniform(edgeColour, edgeOpacity);
				var selectedEdges = Uniform(Highlight, edgeOpacity);

				foreach (var part in scene.Parts)
				{
					if (!IsPartVisible(part))
						continue;

					visibleParts++;
					part.Component.Visible = true;
					PartDisplay display;
					if (!displays.TryGetValue(part, out display))
					{
						display = new PartDisplay(part);
						displays.Add(part, display);
					}

					MeshGeometry3D lineMesh = null;
					if (edges)
					{
						if (edgeBudget > 0)
							lineMesh = EdgeGeometry.Get(part.Mesh, featureEdges, FeatureAngle.Value, EdgeThickness.Value);

						if (lineMesh == null || EdgeGeometry.Count(lineMesh) > edgeBudget)
						{
							omittedEdges++;
							lineMesh = null;
						}
						else
						{
							edgeBudget -= EdgeGeometry.Count(lineMesh);
						}
					}

					bool picked = Includes(selection, part);
					bool fallback = opacity == 0 && edges && lineMesh == null;
					var material = fallback ? (picked ? selectedFallback : fallbackMaterial) :
						(picked ? selectedMaterial : surfaceMaterial);
					display.Surface.Material = material;
					display.Surface.BackMaterial = backfaces ? material : null;
					if (opacity == 1 || fallback)
						surfaces.Children.Add(display.Surface);
					else if (opacity > 0)
						AddTransparent(display.Surface, display);

					if (lineMesh != null && lineMesh.TriangleIndices.Count != 0)
					{
						display.Edges.Geometry = lineMesh;
						display.Edges.Material = picked ? selectedEdges : edgeMaterial;
						if (edgeOpacity == 1)
							outlines.Children.Add(display.Edges);
						else
							AddTransparent(display.Edges, display);
						if (opacity > 0)
							hitParts.Add(display.Edges, part);
					}

					if (opacity > 0)
						hitParts.Add(display.Surface, part);
					if (opacity == 0 || measureActive)
					{
						hitParts.Add(display.Pick, part);
						pickSurfaces.Children.Add(display.Pick);
					}
				}
			}

			CurrentModel.Content = surfaces;
			EdgeVisual.Content = outlines;
			TransparentVisual.Content = transparentGroup;
			SortTransparency(CameraBack);
			pickViewport.Children.Clear();
			if (opacity == 0 || measureActive)
				pickViewport.Children.Add(new ModelVisual3D { Content = pickSurfaces });
			FitButton.IsEnabled = visibleParts != 0;
			UpdateExplosionOverlay();
			RefreshMeasurementHover();
			UpdateMeasureReadouts();
			DrawMeasurements();
			UpdateStatus();
		}

		private void AddTransparent(GeometryModel3D model, PartDisplay display)
		{
			transparentModels.Add(new TransparentModel { Model = model, Display = display, Index = transparentModels.Count });
		}

		private void SortTransparency(Vector3D back)
		{
			if (transparentModels.Count == 0 || sortedCameraBack == back)
				return;
			sortedCameraBack = back;

			// Relative view depth works for both projections. Translation alone preserves the order.
			// WPF blends in draw order. Centre sorting leaves intersecting parts and triangles
			// within one mesh subject to view-dependent blending and depth artifacts.
			foreach (var entry in transparentModels)
				entry.Depth = Vector3D.DotProduct(entry.Display.Centre - modelCentre + entry.Display.Component.Offset, back);
			transparentModels.Sort(CompareDepth);
			var children = transparentGroup.Children;
			for (int i = 0; i < transparentModels.Count; i++)
			{
				if (i < children.Count && children[i] == transparentModels[i].Model)
					continue;
				children.Clear();
				foreach (var entry in transparentModels)
					children.Add(entry.Model);
				break;
			}
		}

		private static int CompareDepth(TransparentModel first, TransparentModel second)
		{
			int depth = first.Depth.CompareTo(second.Depth);
			return depth != 0 ? depth : first.Index.CompareTo(second.Index);
		}

		private sealed class TransparentModel
		{
			public GeometryModel3D Model;
			public PartDisplay Display;
			public int Index;
			public double Depth;
		}

		private Color WireColour()
		{
			return backgroundColour.ScR * 0.21 + backgroundColour.ScG * 0.72 + backgroundColour.ScB * 0.07 > 0.35
				? Color.FromRgb(38, 56, 74) : Color.FromRgb(169, 199, 226);
		}

		private static SolidColorBrush FrozenBrush(Color colour)
		{
			var brush = new SolidColorBrush(colour);
			brush.Freeze();
			return brush;
		}

		private static Material Shaded(Color colour, double opacity)
		{
			colour.A = (byte)Math.Round(opacity * 255);
			var material = new DiffuseMaterial(FrozenBrush(colour));
			material.Freeze();
			return material;
		}

		private static Material SurfaceMaterial(Color colour, double opacity, bool flat)
		{
			return flat ? Uniform(colour, opacity) : Shaded(colour, opacity);
		}

		private static Material Uniform(Color colour)
		{
			return Uniform(colour, 1);
		}

		private static Material Uniform(Color colour, double opacity)
		{
			colour.A = (byte)Math.Round(opacity * 255);
			var material = new MaterialGroup();
			// The black diffuse pass supplies alpha and depth. Emissive colour is independent of lights.
			material.Children.Add(new DiffuseMaterial(FrozenBrush(Color.FromArgb(colour.A, 0, 0, 0))));
			material.Children.Add(new EmissiveMaterial(FrozenBrush(colour)));
			material.Freeze();
			return material;
		}

		private void BuildGrid()
		{
			groundGrid = null;
			if (scene != null)
			{
				var bounds = scene.Bounds;
				double span = Math.Max(bounds.SizeX, bounds.SizeZ);
				span = Math.Max(span, bounds.SizeY * 0.5);
				double step = span / 8;
				double size = step * 8;
				double x = modelCentre.X;
				double z = modelCentre.Z;
				double y = bounds.Y - step * 0.02;
				var mesh = new MeshGeometry3D();
				for (int i = -8; i <= 8; i++)
				{
					double offset = step * i;
					EdgeGeometry.AddTube(mesh, new Point3D(x + offset, y, z - size),
						new Point3D(x + offset, y, z + size), step * 0.008);
					EdgeGeometry.AddTube(mesh, new Point3D(x - size, y, z + offset),
						new Point3D(x + size, y, z + offset), step * 0.008);
				}
				mesh.Freeze();
				groundGrid = mesh;
			}
			UpdateGrid();
		}

		private void UpdateGrid()
		{
			GroundVisual.Content = null;
			if (GridToggle.IsChecked == true && groundGrid != null)
			{
				Color foreground = WireColour();
				var mixed = Color.FromRgb(
					(byte)((4 * backgroundColour.R + foreground.R) / 5),
					(byte)((4 * backgroundColour.G + foreground.G) / 5),
					(byte)((4 * backgroundColour.B + foreground.B) / 5));
				var material = Uniform(mixed);
				var grid = new GeometryModel3D(groundGrid, material) { BackMaterial = material };
				grid.Freeze();
				GroundVisual.Content = grid;
			}
		}

		private void InitializeAxes()
		{
			for (int axis = 0; axis < 3; axis++)
			{
				string label = "XYZ"[axis].ToString();
				axisLines[axis] = new Line { X1 = 41, Y1 = 41, StrokeThickness = 1.6, StrokeEndLineCap = PenLineCap.Round };
				axisLabels[axis] = new TextBlock { Text = label, FontSize = 11, FontWeight = FontWeights.Bold };
				axisLines[axis].SetResourceReference(Shape.StrokeProperty, "Axis" + label);
				axisLabels[axis].SetResourceReference(TextBlock.ForegroundProperty, "Axis" + label);
				Axes.Children.Add(axisLines[axis]);
				Axes.Children.Add(axisLabels[axis]);
			}
		}

		private void UpdateAxes(Vector3D back, Vector3D up)
		{
			var right = CameraRight;
			int labelOffset = 0;
			for (int axis = 0; axis < 3; axis++)
			{
				double x = Vector3D.DotProduct(WorldAxes[axis], right);
				double y = -Vector3D.DotProduct(WorldAxes[axis], up);
				axisLines[axis].X2 = 41 + 25 * x;
				axisLines[axis].Y2 = 41 + 25 * y;
				axisLines[axis].Opacity = Vector3D.DotProduct(WorldAxes[axis], back) < -0.01 ? 0.65 : 1;
				double offset = x * x + y * y < 0.08 ? ++labelOffset * 8 : 0;
				Canvas.SetLeft(axisLabels[axis], 37 + 32 * x + offset);
				Canvas.SetTop(axisLabels[axis], 34 + 32 * y + offset);
			}
		}

		private void ViewportOption_Changed(object sender, RoutedEventArgs e)
		{
			if (!uiReady || applyingRenderingPreset)
				return;

			if (sender == GridToggle)
			{
				UpdateGrid();
				UpdateRenderingPresetLabel();
				UpdateStatus();
			}
			else if (sender == AxesToggle)
				Axes.Visibility = AxesToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
			else
				RefreshRendering();
		}

		private void ViewportColour_Changed(object sender, TextChangedEventArgs e)
		{
			if (!uiReady || updatingBackground || applyingRenderingPreset)
				return;

			Color colour;
			if (!ReadHex((TextBox)sender, out colour))
				return;

			if (sender == BackgroundColour)
			{
				var themeColour = ((SolidColorBrush)FindResource("ViewportBackground")).Color;
				Color? custom = colour == themeColour ? (Color?)null : colour;
				if (darkTheme)
					darkBackground = custom;
				else
					lightBackground = custom;

				backgroundColour = colour;
				ViewportSurface.Background = FrozenBrush(colour);
				UpdateGrid();
			}
			else if (sender == EdgeColour)
				edgeColour = colour;
			else
				modelColour = colour;
			RefreshRendering();
		}

		private void ApplyViewportTheme()
		{
			Color? custom = darkTheme ? darkBackground : lightBackground;
			var brush = custom.HasValue ? FrozenBrush(custom.Value) : (SolidColorBrush)FindResource("ViewportBackground");
			backgroundColour = brush.Color;
			ViewportSurface.Background = brush;

			updatingBackground = true;
			BackgroundColour.Text = string.Format("#{0:X2}{1:X2}{2:X2}", backgroundColour.R, backgroundColour.G, backgroundColour.B);
			BackgroundColour.SetResourceReference(Control.BorderBrushProperty, "Border");
			updatingBackground = false;
			UpdateGrid();
		}

		private static bool ReadHex(TextBox text, out Color colour)
		{
			uint rgb;
			string value = text.Text.Trim();
			if (value.Length == 7 && value[0] == '#' &&
				uint.TryParse(value.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
			{
				text.SetResourceReference(Control.BorderBrushProperty, "Border");
				colour = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
				return true;
			}
			text.BorderBrush = FrozenBrush(Color.FromRgb(185, 109, 103));
			colour = Colors.Black;
			return false;
		}

		private void UpdateStatus()
		{
			ProjectionButton.Content = useOrthographic ? "Ortho." : "Persp.";
			ViewStatus.Text = ((ComboBoxItem)RenderMode.SelectedItem).Content + "  ·  " +
				(useOrthographic ? "Orthographic" : "Perspective");
			if (scene == null)
			{
				ModelStatus.Text = "No model loaded";
				return;
			}

			ModelStatus.Text = string.Format("{0}  ·  {1:N0}/{2:N0} meshes visible  ·  {3:N0} vertices  ·  {4:N0} triangles",
				modelFile, visibleParts, scene.Parts.Count, scene.VertexCount, scene.TriangleCount);
			if (isolated.Count != 0)
				ModelStatus.Text += "  ·  Isolated";
			if (omittedEdges != 0)
				ViewStatus.Text += "  ·  Edge limit · " + omittedEdges + " omitted";
			ViewStatus.ToolTip = omittedEdges == 0 ? null :
				"Edge geometry exceeded the mesh or scene budget. Affected meshes are shown without edges.";
		}

		private void ApplyLightingPreset(int index)
		{
			applyingPreset = true;
			LightingPreset.SelectedIndex = index;
			string ambient = "#FFFFFF";
			string direction = "#FFFFFF";
			int ambientLevel = 20;
			int keyLevel = 68;
			int azimuth = 26;
			int elevation = 36;
			bool cameraRelative = false;
			switch (index)
			{
				case 1:
					ambient = "#CCDFFF"; direction = "#FFF0D9";
					ambientLevel = 25; keyLevel = 78; azimuth = -32; elevation = 38; cameraRelative = true;
					break;
				case 2:
					ambientLevel = 55; keyLevel = 80; azimuth = 15; elevation = 48;
					break;
				case 3:
					ambientLevel = 7; keyLevel = 95; azimuth = -58; elevation = 21; cameraRelative = true;
					break;
				case 4:
					ambientLevel = 100; keyLevel = 0;
					break;
				case 6:
					ambientLevel = 70; keyLevel = 30;
					break;
			}

			AmbientColour.Text = ambient;
			DirectionalColour.Text = direction;
			AmbientLevel.Value = ambientLevel;
			DirectionalLevel.Value = keyLevel;
			LightAzimuth.Value = azimuth;
			LightElevation.Value = elevation;
			FollowCamera.IsChecked = cameraRelative;
			ReadHex(AmbientColour, out ambientColour);
			ReadHex(DirectionalColour, out directionalColour);
			applyingPreset = false;
			UpdateLights();
			UpdateRenderingPresetLabel();
			if (!applyingRenderingPreset)
				UpdateStatus();
		}

		private void LightingPreset_Changed(object sender, SelectionChangedEventArgs e)
		{
			if (uiReady && !applyingPreset && LightingPreset.SelectedIndex >= 0 && LightingPreset.SelectedIndex != 5)
				ApplyLightingPreset(LightingPreset.SelectedIndex);
		}

		private void ResetLighting_Click(object sender, RoutedEventArgs e)
		{
			ApplyLightingPreset(0);
		}

		private void LightValue_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			LightingEdited();
		}

		private void FollowCamera_Changed(object sender, RoutedEventArgs e)
		{
			LightingEdited();
		}

		private void LightColour_Changed(object sender, TextChangedEventArgs e)
		{
			if (!uiReady || applyingPreset)
				return;

			Color colour;
			if (!ReadHex((TextBox)sender, out colour))
				return;

			if (sender == AmbientColour)
				ambientColour = colour;
			else
				directionalColour = colour;

			LightingEdited();
		}

		private void LightingEdited()
		{
			if (!uiReady || applyingPreset)
				return;

			LightingPreset.SelectedIndex = 5;
			UpdateLights();
			UpdateRenderingPresetLabel();
			UpdateStatus();
		}

		private void UpdateLights()
		{
			Ambient.Color = Scale(ambientColour, AmbientLevel.Value / 100);
			Primary.Color = Scale(directionalColour, DirectionalLevel.Value / 100);
			Fill.Color = Scale(Colors.White, DirectionalLevel.Value / 420);
			UpdateLightDirection();
		}

		private void UpdateLightDirection()
		{
			double azimuth = LightAzimuth.Value * Math.PI / 180;
			double elevation = LightElevation.Value * Math.PI / 180;
			var source = new Vector3D(Math.Sin(azimuth) * Math.Cos(elevation),
				Math.Sin(elevation), Math.Cos(azimuth) * Math.Cos(elevation));

			if (FollowCamera.IsChecked == true)
			{
				var back = CameraBack;
				var right = CameraRight;
				var up = Vector3D.CrossProduct(back, right);
				source = right * source.X + up * source.Y + back * source.Z;
			}

			Primary.Direction = -source;
			Fill.Direction = new Vector3D(source.X, source.Y * 0.35, source.Z);
		}

		private static Color Scale(Color colour, double intensity)
		{
			return Color.FromScRgb(1, (float)(colour.ScR * intensity), (float)(colour.ScG * intensity),
				(float)(colour.ScB * intensity));
		}

		private static readonly Material DiffusePickMaterial = Shaded(Colors.White, 1);

		private sealed class PartDisplay
		{
			public readonly GeometryModel3D Surface;
			public readonly GeometryModel3D Edges;
			public readonly GeometryModel3D Pick;
			public readonly Point3D Centre;
			public readonly ExplosionComponent Component;

			public PartDisplay(SceneItem part)
			{
				Component = part.Component;
				var original = new MatrixTransform3D(part.World);
				original.Freeze();
				// Each mesh instance already includes its entire imported node hierarchy.
				// Appending the shared world translation applies it exactly once, after any
				// imported rotation or scale, including singular scales.
				var transform = new Transform3DGroup();
				transform.Children.Add(original);
				transform.Children.Add(Component.Translation);
				Surface = new GeometryModel3D { Geometry = part.Mesh.Geometry, Transform = transform };
				Edges = new GeometryModel3D { Transform = transform };
				Pick = new GeometryModel3D(part.Mesh.Geometry, DiffusePickMaterial)
					{ Transform = transform, BackMaterial = DiffusePickMaterial };
				var bounds = part.Bounds;
				Centre = bounds.Location + new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ) * 0.5;
			}
		}
	}
}
