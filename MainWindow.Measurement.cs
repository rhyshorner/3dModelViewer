using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace ModelViewer
{
	public partial class MainWindow
	{
		private static readonly string[] MeasureNames = { "Point-to-point", "Edge length", "Face-to-face", "Angle", "Bounding dimensions" };
		private readonly List<PinnedMeasurement> pinnedMeasurements = new List<PinnedMeasurement>();
		private readonly List<MeasurementTopology.TopologyEdge> nearbyFeatures = new List<MeasurementTopology.TopologyEdge>();
		private bool measureActive, updatingMeasureControls;
		private Measurement currentMeasurement;
		private MeasurementPick measureHover;
		private DispatcherOperation pendingMeasureHover;
		private Point pendingMeasurePoint;
		private double measureSourceScale;
		private MeasurementFeatureRequest featureRequest;

		private MeasurementMode ActiveMeasureMode { get { return (MeasurementMode)MeasureMode.SelectedIndex; } }
		private MeasurementAngle ActiveMeasureAngle { get { return (MeasurementAngle)MeasureAngle.SelectedIndex; } }
		private bool MeasureEdges { get { return ActiveMeasureMode == MeasurementMode.Edge ||
			(ActiveMeasureMode == MeasurementMode.Angle && ActiveMeasureAngle == MeasurementAngle.Edges); } }
		private bool MeasureFaces { get { return ActiveMeasureMode == MeasurementMode.Face ||
			(ActiveMeasureMode == MeasurementMode.Angle && (ActiveMeasureAngle == MeasurementAngle.Planes ||
				ActiveMeasureAngle == MeasurementAngle.Normals)); } }
		private ViewportProjection MeasurementProjection
		{
			get { return new ViewportProjection((ProjectionCamera)Viewport.Camera, Viewport.ActualWidth, Viewport.ActualHeight); }
		}

		private void ResetMeasureForModel()
		{
			CancelQueuedMeasurementHover();
			CancelMeasurementFeatures();
			measureHover = null;
			currentMeasurement = null;
			pinnedMeasurements.Clear();
			MeasurePinnedList.Children.Clear();
			MeasureButton.IsEnabled = true;
			updatingMeasureControls = true;
			MeasureSourceUnits.SelectedIndex = MeasureSpace.SelectedIndex = 0;
			MeasureCustomScale.Text = "";
			MeasureUnits.SelectedIndex = scene.MetresPerModelUnit > 0 ? 1 : 0;
			updatingMeasureControls = false;
			UpdateMeasureSource();
		}

		private void Measure_Click(object sender, RoutedEventArgs e)
		{
			if (scene == null)
				return;
			measureActive = !measureActive;
			MeasurePane.Visibility = measureActive ? Visibility.Visible : Visibility.Collapsed;
			MeasureButton.ToolTip = measureActive ? "Exit measurement mode" : "Open mesh measurement tools";
			currentMeasurement = null;
			measureHover = null;
			CancelQueuedMeasurementHover();
			LightingPopup.IsOpen = SettingsPopup.IsOpen = ExplosionPopup.IsOpen = false;
			RefreshRendering();
			if (measureActive)
				MeasureMode.Focus();
			else
				MeasureButton.Focus();
		}

		private void MeasureMode_Changed(object sender, RoutedEventArgs e)
		{
			if (!uiReady)
				return;
			MeasureAngle.Visibility = ActiveMeasureMode == MeasurementMode.Angle ? Visibility.Visible : Visibility.Collapsed;
			MeasureBoundsOptions.Visibility = ActiveMeasureMode == MeasurementMode.Bounds ? Visibility.Visible : Visibility.Collapsed;
			MeasureTolerance.IsEnabled = !MeasureFaces && ActiveMeasureMode != MeasurementMode.Bounds;
			MeasureSnap.IsEnabled = MeasureTolerance.IsEnabled && !MeasureEdges;
			MeasureSnapSettings.Visibility = MeasureTolerance.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
			MeasureSnapSettingRow.Height = MeasureSnap.IsEnabled ? new GridLength(30) : new GridLength(0);
			MeasureClear_Click(sender, e);
		}

		private void MeasureDisplay_Changed(object sender, RoutedEventArgs e)
		{
			if (!uiReady || updatingMeasureControls)
				return;
			if (currentMeasurement != null)
				currentMeasurement.Displayed = MeasureSpace.SelectedIndex == 1;
			UpdateMeasureReadouts();
			RefreshMeasurementHover();
			DrawMeasurements();
		}

		private void MeasureSource_Changed(object sender, RoutedEventArgs e)
		{
			if (!uiReady || updatingMeasureControls || scene == null)
				return;
			bool known = measureSourceScale > 0;
			UpdateMeasureSource();
			if (measureSourceScale <= 0 || !known)
				MeasureUnits.SelectedIndex = measureSourceScale > 0 ? 1 : 0;
			UpdateMeasureReadouts();
			DrawMeasurements();
		}

		private void UpdateMeasureSource()
		{
			int index = MeasureSourceUnits.SelectedIndex;
			MeasureCalibration.Visibility = index == 6 ? Visibility.Visible : Visibility.Collapsed;
			measureSourceScale = 0;
			string assumption;
			if (index == 6)
			{
				double scale;
				if (double.TryParse(MeasureCustomScale.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out scale) &&
					scale > 0 && !double.IsInfinity(scale))
					measureSourceScale = scale;
				assumption = measureSourceScale > 0 ? "Custom calibration" : "Enter a positive scale in metres per model unit.";
			}
			else if (index > 0)
			{
				measureSourceScale = MeasurementMath.Metres[index];
				assumption = "Configured source units";
			}
			else
			{
				measureSourceScale = scene.MetresPerModelUnit;
				assumption = scene.MeasurementUnitSource ?? "Source units unknown. Set a source unit or custom scale for physical units.";
			}
			if (measureSourceScale > 0)
				assumption += string.Format(" · 1 model unit = {0:G6} m", measureSourceScale);
			MeasureUnitAssumption.Text = assumption;
			MeasureUnits.IsEnabled = measureSourceScale > 0;
		}

		private void MeasureClear_Click(object sender, RoutedEventArgs e)
		{
			currentMeasurement = null;
			measureHover = null;
			CancelQueuedMeasurementHover();
			UpdateMeasureReadouts();
			DrawMeasurements();
		}

		private void MeasureClearAll_Click(object sender, RoutedEventArgs e)
		{
			pinnedMeasurements.Clear();
			MeasurePinnedList.Children.Clear();
			MeasureClear_Click(sender, e);
		}

		private void MeasureBounds_Click(object sender, RoutedEventArgs e)
		{
			if (scene == null)
				return;
			currentMeasurement = null;
			var parts = new List<SceneItem>();
			int scope = MeasureBoundsScope.SelectedIndex;
			var pickedComponents = new HashSet<ExplosionComponent>();
			if (scope == 1)
				foreach (var item in selection)
					if (item.Mesh != null)
						pickedComponents.Add(item.Component);
			foreach (var part in scene.Parts)
				if (scope != 1 || Includes(selection, part) || pickedComponents.Contains(part.Component))
					parts.Add(part);
			if (parts.Count == 0 || (scope == 2 && !parts.Exists(IsPartVisible)))
			{
				UpdateMeasureReadouts();
				DrawMeasurements();
				MeasureInstruction.Text = scope == 1 ? "Select a part or group in the scene explorer." : "Show a component to measure visible bounds.";
				return;
			}
			bool local = MeasureBoundsAxes.SelectedIndex == 1;
			var frame = Matrix3D.Identity;
			var node = scope == 1 ? SelectionFrame(parts) : null;
			if (local && !MeasurementMath.TryLocalFrame(node, out frame))
			{
				UpdateMeasureReadouts();
				DrawMeasurements();
				MeasureInstruction.Text = "Local axes require a selected component or group with orthogonal axes.";
				return;
			}
			string description = scope == 0 ? "Entire model" : scope == 2 ? "Visible components" :
				selection.Count == 1 ? node.Name : "Selected group";
			currentMeasurement = new Measurement(MeasurementMode.Bounds, ActiveMeasureAngle, MeasureSpace.SelectedIndex == 1);
			currentMeasurement.Bounds = new MeasurementBounds(parts, frame, local, scope == 2, description);
			UpdateMeasureReadouts();
			DrawMeasurements();
		}

		private SceneItem SelectionFrame(List<SceneItem> parts)
		{
			if (selection.Count == 1)
				foreach (var item in selection)
					return item.Mesh == null ? item : item.Parent;
			SceneItem node = parts[0].Parent;
			for (int i = 1; i < parts.Count; i++)
				while (!IsAncestor(node, parts[i]))
					node = node.Parent;
			return node;
		}

		private static bool IsAncestor(SceneItem ancestor, SceneItem item)
		{
			for (var node = item; node != null; node = node.Parent)
				if (node == ancestor)
					return true;
			return false;
		}

		private void Measurement_MouseLeave(object sender, MouseEventArgs e)
		{
			CancelQueuedMeasurementHover();
			if (measureHover != null)
			{
				measureHover = null;
				DrawMeasurements();
			}
		}

		private void CancelQueuedMeasurementHover()
		{
			if (pendingMeasureHover != null)
			{
				pendingMeasureHover.Abort();
				pendingMeasureHover = null;
			}
		}

		private void RefreshMeasurementHover()
		{
			if (!measureActive)
				return;
			measureHover = null;
			if (ViewportSurface.IsMouseOver)
				QueueMeasurementHover(Mouse.GetPosition(Viewport));
		}

		private void QueueMeasurementHover(Point point)
		{
			if (ActiveMeasureMode == MeasurementMode.Bounds || dragButton.HasValue || cameraAnimating || explosionAnimating)
				return;
			pendingMeasurePoint = point;
			if (pendingMeasureHover != null)
				return;
			pendingMeasureHover = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
			{
				pendingMeasureHover = null;
				if (measureActive && ActiveMeasureMode != MeasurementMode.Bounds && !dragButton.HasValue &&
					!cameraAnimating && !explosionAnimating)
					UpdateMeasureHover(pendingMeasurePoint);
			}));
		}

		private void UpdateMeasureHover(Point point)
		{
			measureHover = FindMeasurePick(point);
			DrawMeasurements();
		}

		private void MeasureAt(Point point)
		{
			var pick = FindMeasurePick(point);
			if (pick == null)
			{
				if (featureRequest != null)
					MeasureInstruction.Text = "Preparing mesh features. Select again when the snap indicator appears.";
				else if (MeasureEdges || MeasureSnap.SelectedIndex == (int)MeasurementSnap.Vertex ||
					MeasureSnap.SelectedIndex == (int)MeasurementSnap.Midpoint ||
					MeasureSnap.SelectedIndex == (int)MeasurementSnap.NearestEdge)
					MeasureInstruction.Text = "Move closer to a matching feature and look for the snap indicator.";
				return;
			}
			if (currentMeasurement == null || currentMeasurement.Complete)
				currentMeasurement = new Measurement(ActiveMeasureMode, ActiveMeasureAngle, MeasureSpace.SelectedIndex == 1);
			if (MeasureFaces && currentMeasurement.Picks.Count == 1 && currentMeasurement.Picks[0].Part == pick.Part &&
				currentMeasurement.Picks[0].Face == pick.Face)
			{
				MeasureInstruction.Text = "Select a different planar region.";
				return;
			}
			currentMeasurement.Picks.Add(pick);
			UpdateMeasureReadouts();
			DrawMeasurements();
		}

		private MeasurementPick FindMeasurePick(Point cursor)
		{
			SceneItem part;
			var hit = FindSurfaceHit(cursor, true, out part);
			if (hit == null)
				return null;
			var positions = part.Mesh.Geometry.Positions;
			var a = positions[hit.VertexIndex1];
			var b = positions[hit.VertexIndex2];
			var c = positions[hit.VertexIndex3];
			var local = a + (b - a) * hit.VertexWeight2 + (c - a) * hit.VertexWeight3;
			var snap = MeasureEdges ? MeasurementSnap.FeatureEdge : (MeasurementSnap)MeasureSnap.SelectedIndex;
			if (snap == MeasurementSnap.Free && !MeasureFaces)
				return new MeasurementPick(part, local, snap);
			bool waiting;
			var region = MeasurementFace(part.Mesh, hit, out waiting);
			if (waiting)
				return null;
			if (region == null)
				return snap == MeasurementSnap.Automatic || snap == MeasurementSnap.Surface ?
					new MeasurementPick(part, local, MeasurementSnap.Surface) : null;
			if (MeasureFaces)
			{
				var picked = new MeasurementPick(part, local, MeasurementSnap.Surface) { Face = region };
				return picked.Normal.LengthSquared > 0 ? picked : null;
			}
			if (snap == MeasurementSnap.Surface || snap == MeasurementSnap.FaceCentre)
				return new MeasurementPick(part, snap == MeasurementSnap.FaceCentre ? region.Centre : local, snap) { Face = region };

			var world = part.World;
			world.Translate(part.Component.Offset);
			var projection = MeasurementProjection;
			double tolerance = MeasureTolerance.Value;
			var area = new Rect(cursor.X - tolerance, cursor.Y - tolerance, 2 * tolerance, 2 * tolerance);
			nearbyFeatures.Clear();
			if (region.Features != null)
				region.Features.Collect(projection, world, area, nearbyFeatures);

			var anchor = new SnapCandidate(tolerance * tolerance);
			var line = new SnapCandidate(tolerance * tolerance);
			bool automatic = snap == MeasurementSnap.Automatic;
			if (snap == MeasurementSnap.Vertex)
			{
				TryPoint(projection, world, cursor, a, MeasurementSnap.Vertex, null, ref anchor);
				TryPoint(projection, world, cursor, b, MeasurementSnap.Vertex, null, ref anchor);
				TryPoint(projection, world, cursor, c, MeasurementSnap.Vertex, null, ref anchor);
			}
			if (automatic)
				TryPoint(projection, world, cursor, region.Centre, MeasurementSnap.FaceCentre, null, ref anchor);
			foreach (var feature in nearbyFeatures)
			{
				Point3D start = region.Topology.Vertex(feature.A), end = region.Topology.Vertex(feature.B);
				if (snap == MeasurementSnap.Vertex)
				{
					TryPoint(projection, world, cursor, start, MeasurementSnap.Vertex, null, ref anchor);
					TryPoint(projection, world, cursor, end, MeasurementSnap.Vertex, null, ref anchor);
					continue;
				}
				double t;
				double distance = projection.NearestOnSegment(cursor, world.Transform(start), world.Transform(end), out t);
				if (distance > tolerance * tolerance)
					continue;
				var edge = region.Topology.GetStraightEdge(feature);
				if (world.Transform(edge.B - edge.A).LengthSquared == 0)
					continue;
				if (automatic)
				{
					TryPoint(projection, world, cursor, edge.A, MeasurementSnap.Vertex, null, ref anchor);
					TryPoint(projection, world, cursor, edge.B, MeasurementSnap.Vertex, null, ref anchor);
				}
				if (automatic || snap == MeasurementSnap.Midpoint)
					TryPoint(projection, world, cursor, edge.A + (edge.B - edge.A) / 2,
						MeasurementSnap.Midpoint, edge, ref anchor);
				if (snap != MeasurementSnap.Midpoint)
				{
					distance = projection.NearestOnSegment(cursor, world.Transform(edge.A), world.Transform(edge.B), out t);
					if (distance < line.Distance)
						line = new SnapCandidate(distance, edge.A + (edge.B - edge.A) * t,
							snap == MeasurementSnap.FeatureEdge ? snap : MeasurementSnap.NearestEdge, edge);
				}
			}
			SnapCandidate best = anchor.Found ? anchor : line;
			if (best.Found)
				return new MeasurementPick(part, best.Position, best.Snap) { Edge = best.Edge,
					Face = best.Snap == MeasurementSnap.FaceCentre ? region : null };
			return automatic ? new MeasurementPick(part, local, MeasurementSnap.Surface) : null;
		}

		private MeasurementTopology.PlanarRegion MeasurementFace(SceneMesh mesh, RayMeshGeometry3DHitTestResult hit, out bool waiting)
		{
			const int BackgroundTriangleCount = 12000;
			int a = hit.VertexIndex1, b = hit.VertexIndex2, c = hit.VertexIndex3;
			waiting = false;
			if (mesh.Geometry.TriangleIndices.Count <= 3 * BackgroundTriangleCount)
			{
				if (mesh.MeasurementTopology == null)
					mesh.MeasurementTopology = new MeasurementTopology(mesh, EdgeGeometry.GetWeldedVertices(mesh), null);
				return mesh.MeasurementTopology.FindFace(a, b, c, true, null);
			}

			if (featureRequest != null && featureRequest.Mesh == mesh)
			{
				waiting = true;
				return null;
			}
			var topology = mesh.MeasurementTopology;
			var face = topology != null ? topology.FindFace(a, b, c, false, null) : null;
			if (face != null)
				return face;

			waiting = true;
			if (featureRequest == null)
				PrepareMeasurementFace(mesh, topology, a, b, c);
			return null;
		}

		private void PrepareMeasurementFace(SceneMesh mesh, MeasurementTopology topology, int a, int b, int c)
		{
			var request = new MeasurementFeatureRequest(mesh);
			featureRequest = request;
			var welded = mesh.WeldedVertices;
			MeasureInstruction.Text = "Preparing mesh features…";
			ThreadPool.QueueUserWorkItem(delegate
			{
				Func<bool> cancelled = delegate { return request.Cancelled; };
				try
				{
					if (welded == null)
						welded = new EdgeGeometry.WeldedVertices(mesh.Geometry, true, cancelled);
					if (topology == null)
						topology = new MeasurementTopology(mesh, welded, cancelled);
					topology.FindFace(a, b, c, true, cancelled);
				}
				catch (OperationCanceledException)
				{
					return;
				}
				if (request.Cancelled)
					return;
				Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
				{
					if (featureRequest != request)
						return;
					featureRequest = null;
					if (mesh.WeldedVertices == null)
						mesh.WeldedVertices = welded;
					mesh.MeasurementTopology = topology;
					UpdateMeasureReadouts();
					RefreshMeasurementHover();
				}));
			});
		}

		private void CancelMeasurementFeatures()
		{
			if (featureRequest != null)
			{
				featureRequest.Cancelled = true;
				featureRequest = null;
			}
		}

		private sealed class MeasurementFeatureRequest
		{
			public readonly SceneMesh Mesh;
			public volatile bool Cancelled;
			public MeasurementFeatureRequest(SceneMesh mesh) { Mesh = mesh; }
		}

		private static void TryPoint(ViewportProjection projection, Matrix3D world, Point cursor, Point3D local,
			MeasurementSnap snap, MeasurementTopology.StraightEdge edge, ref SnapCandidate candidate)
		{
			Point point;
			if (projection.Project(world.Transform(local), out point))
			{
				double distance = (point - cursor).LengthSquared;
				if (distance < candidate.Distance)
					candidate = new SnapCandidate(distance, local, snap, edge);
			}
		}

		private struct SnapCandidate
		{
			public readonly bool Found;
			public readonly double Distance;
			public readonly Point3D Position;
			public readonly MeasurementSnap Snap;
			public readonly MeasurementTopology.StraightEdge Edge;
			public SnapCandidate(double limit) : this() { Distance = limit; }
			public SnapCandidate(double distance, Point3D position, MeasurementSnap snap, MeasurementTopology.StraightEdge edge)
			{
				Found = true; Distance = distance; Position = position; Snap = snap; Edge = edge;
			}
		}

		private void MeasurePin_Click(object sender, RoutedEventArgs e)
		{
			if (currentMeasurement == null || !currentMeasurement.Complete)
				return;
			var measurement = currentMeasurement;
			var row = new PinnedMeasurement(measurement);
			var box = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
				Padding = new Thickness(7), Margin = new Thickness(0, 0, 0, 5) };
			box.SetResourceReference(Border.BackgroundProperty, "Raised");
			box.SetResourceReference(Border.BorderBrushProperty, "Border");
			var content = new StackPanel();
			box.Child = content;
			content.Children.Add(new TextBlock { Text = MeasureNames[(int)measurement.Mode], FontWeight = FontWeights.SemiBold });
			content.Children.Add(row.Value);
			var components = new TextBlock { Text = measurement.AssociatedComponents, TextWrapping = TextWrapping.Wrap };
			components.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
			content.Children.Add(components);
			var controls = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
			var visible = new CheckBox { IsChecked = true, Content = "Show", VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0, 0, 6, 0) };
			visible.Click += delegate { measurement.Visible = visible.IsChecked == true; DrawMeasurements(); };
			controls.Children.Add(visible);
			var copy = new Button { Content = "Copy", Style = (Style)FindResource("TextButton"), Margin = new Thickness(0, 0, 4, 0) };
			copy.Click += delegate { CopyMeasurement(measurement); };
			controls.Children.Add(copy);
			var remove = new Button { Content = "Delete", Style = (Style)FindResource("TextButton") };
			remove.Click += delegate
			{
				pinnedMeasurements.Remove(row);
				MeasurePinnedList.Children.Remove(box);
				UpdateMeasureReadouts();
				DrawMeasurements();
			};
			controls.Children.Add(remove);
			content.Children.Add(controls);
			pinnedMeasurements.Add(row);
			MeasurePinnedList.Children.Add(box);
			currentMeasurement = null;
			UpdateMeasureReadouts();
			DrawMeasurements();
		}

		private void MeasureCopy_Click(object sender, RoutedEventArgs e)
		{
			if (currentMeasurement != null && currentMeasurement.Complete)
				CopyMeasurement(currentMeasurement);
		}

		private void CopyMeasurement(Measurement measurement)
		{
			try
			{
				Clipboard.SetText(MeasureNames[(int)measurement.Mode] + " · " + measurement.Space + "\n" + MeasurementDetails(measurement));
				MeasureInstruction.Text = "Measurement copied.";
			}
			catch (ExternalException)
			{
				MeasureInstruction.Text = "Clipboard is busy. Try copying again.";
			}
		}

		private void UpdateMeasureReadouts()
		{
			if (!uiReady || !measureActive)
				return;
			bool complete = currentMeasurement != null && currentMeasurement.Complete;
			MeasurePinButton.IsEnabled = MeasureCopyButton.IsEnabled = complete;
			MeasureClearButton.IsEnabled = currentMeasurement != null;
			MeasureClearAllButton.IsEnabled = currentMeasurement != null || pinnedMeasurements.Count > 0;
			string details = currentMeasurement == null ? "" : MeasurementDetails(currentMeasurement);
			if (MeasureResult.Text != details)
				MeasureResult.Text = details;
			MeasureResult.Visibility = details.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
			MeasureInstruction.Text = MeasurementInstruction(complete);
			foreach (var row in pinnedMeasurements)
				row.Value.Text = MeasurementValue(row.Measurement) + "\n" + row.Measurement.Space;
		}

		private string MeasurementInstruction(bool complete)
		{
			if (ActiveMeasureMode == MeasurementMode.Bounds)
				return complete ? "Mesh bounding box" : "Choose the scope and axes, then measure bounds.";
			if (complete)
				return "Pin this measurement or click to start another.";
			int count = currentMeasurement == null ? 0 : currentMeasurement.Picks.Count;
			if (MeasureEdges)
				return count == 0 ? "Hover near a feature edge and click to select it." : "Select the second straight edge.";
			if (MeasureFaces)
				return count == 0 ? "Select the first planar surface." : "Select the second planar surface.";
			if (ActiveMeasureMode == MeasurementMode.Angle)
				return count == 0 ? "Select the first point." : count == 1 ? "Select the angle vertex." : "Select the final point.";
			return count == 0 ? "Select the first measurement point." : "Select the second measurement point.";
		}

		private MeasurementUnit SelectedMeasurementUnit
		{
			get { return measureSourceScale > 0 && MeasureUnits.SelectedIndex > 0 ?
				(MeasurementUnit)MeasureUnits.SelectedIndex : MeasurementUnit.Model; }
		}

		private string FormatMeasureNumber(double value)
		{
			return value.ToString("F" + Math.Max(0, MeasurePrecision.SelectedIndex), CultureInfo.CurrentCulture);
		}

		private string FormatLength(double length, bool suffix)
		{
			var unit = SelectedMeasurementUnit;
			return FormatMeasureNumber(MeasurementMath.ConvertLength(length, measureSourceScale, unit)) +
				(suffix ? " " + MeasurementMath.UnitSuffix[(int)unit] : "");
		}

		private string FormatCoordinates(Point3D p)
		{
			return "(" + FormatLength(p.X, false) + ", " + FormatLength(p.Y, false) + ", " + FormatLength(p.Z, false) + ") " +
				MeasurementMath.UnitSuffix[(int)SelectedMeasurementUnit];
		}

		private string MeasurementValue(Measurement measurement)
		{
			if (measurement.Mode == MeasurementMode.Bounds)
			{
				bool visible;
				Vector3D anchor;
				var bounds = measurement.Bounds.GetBounds(measurement.Displayed, IsPartVisible, out visible, out anchor);
				if (bounds.IsEmpty)
					return "No visible components";
				return (measurement.Bounds.Local ? "Local" : "World") + " AABB · X " + FormatLength(bounds.SizeX, false) +
					" × Y " + FormatLength(bounds.SizeY, false) + " × Z " + FormatLength(bounds.SizeZ, true);
			}
			double value = measurement.Value;
			if (measurement.Mode == MeasurementMode.Angle)
				return double.IsNaN(value) ? "Angle undefined for coincident points or degenerate geometry" : FormatMeasureNumber(value) + "°";
			if (measurement.Mode == MeasurementMode.Face && double.IsNaN(value))
				return "Non-parallel surfaces · no constant perpendicular separation";
			return FormatLength(value, true);
		}

		private string MeasurementDetails(Measurement measurement)
		{
			string result = measurement.Space;
			if (measurement.Complete)
				result = MeasurementValue(measurement) + "\n" + result;
			if (measurement.Mode == MeasurementMode.Bounds)
				return result + "\n" + measurement.AssociatedComponents;
			if (measurement.Mode == MeasurementMode.Face && measurement.Complete && !double.IsNaN(measurement.Value))
				result += "\nPerpendicular distance between infinite planes";
			if (measurement.Mode == MeasurementMode.Angle && measurement.AngleMode == MeasurementAngle.Planes)
				result += "\nUnsigned angle between planes (0–90°)";
			if (measurement.Mode == MeasurementMode.Angle && measurement.AngleMode == MeasurementAngle.Normals)
				result += "\nMesh normal angle (0–180°, follows triangle winding)";
			if (measurement.Mode == MeasurementMode.Angle && measurement.AngleMode == MeasurementAngle.Edges)
				result += "\nUnsigned angle between straight edges (0–90°)";
			if (measurement.Mode == MeasurementMode.Distance && measurement.Complete)
			{
				var delta = measurement.AxisDelta;
				result += "\nAxis distances · X " + FormatLength(Math.Abs(delta.X), false) + " · Y " +
					FormatLength(Math.Abs(delta.Y), false) + " · Z " + FormatLength(Math.Abs(delta.Z), true);
			}
			for (int i = 0; i < measurement.Picks.Count; i++)
			{
				var pick = measurement.Picks[i];
				result += "\n" + (char)('A' + i) + " · " + pick.ComponentName;
				if (pick.Edge != null && measurement.Mode == MeasurementMode.Edge)
					result += "\n" + FormatCoordinates(pick.Transform(pick.Edge.A, measurement.Displayed)) + "\n" +
						FormatCoordinates(pick.Transform(pick.Edge.B, measurement.Displayed));
				else if (measurement.Mode == MeasurementMode.Distance ||
					(measurement.Mode == MeasurementMode.Angle && measurement.AngleMode == MeasurementAngle.Points))
					result += "\n" + FormatCoordinates(pick.Position(measurement.Displayed));
			}
			return result;
		}

		private sealed class PinnedMeasurement
		{
			public readonly Measurement Measurement;
			public readonly TextBlock Value = new TextBlock { TextWrapping = TextWrapping.Wrap };
			public PinnedMeasurement(Measurement measurement) { Measurement = measurement; }
		}
	}
}
