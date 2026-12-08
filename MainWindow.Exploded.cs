using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace ModelViewer
{
	public partial class MainWindow
	{
		private const double ExplosionDuration = 0.28;
		private bool resettingExplosion;
		private bool explosionAnimating;
		private double explosionElapsed;
		private double fullExplosionDistance;
		private Rect3D explodedBounds = Rect3D.Empty;
		private readonly Dictionary<ExplosionComponent, Line> explosionGuides = new Dictionary<ExplosionComponent, Line>();
		private readonly Dictionary<ExplosionComponent, Border> explosionLabels = new Dictionary<ExplosionComponent, Border>();
		private readonly List<Rect> labelLocations = new List<Rect>();

		private void ExplosionSettings_Click(object sender, RoutedEventArgs e)
		{
			LightingPopup.IsOpen = SettingsPopup.IsOpen = false;
			ExplosionPopup.IsOpen = !ExplosionPopup.IsOpen;
		}

		private void ExplosionPopup_Opened(object sender, EventArgs e)
		{
			if (ExplosionOptions.IsEnabled)
				ExplosionEnabled.Focus();
			else
				ExplosionAvailability.Focus();
		}

		private void ExplosionPopup_Closed(object sender, EventArgs e)
		{
			if (ExplosionEnabled.IsKeyboardFocusWithin || ExplosionOptions.IsKeyboardFocusWithin ||
				ExplosionAvailability.IsKeyboardFocused)
				ExplosionButton.Focus();
		}

		private void ResetExplosionForModel()
		{
			StopExplosionAnimation();
			explodedBounds = Rect3D.Empty;
			ExplosionGuideOverlay.Children.Clear();
			ExplosionLabelOverlay.Children.Clear();
			explosionGuides.Clear();
			explosionLabels.Clear();
			resettingExplosion = true;
			ExplosionEnabled.IsChecked = false;
			ExplosionAmount.Value = 50;
			ExplosionDistance.Value = 1;
			ExplosionDirection.SelectedIndex = ExplosionScope.SelectedIndex = 0;
			ExplosionGuides.IsChecked = ExplosionLabels.IsChecked = false;
			ExplosionAnimation.IsChecked = true;
			resettingExplosion = false;
			ExplosionOptions.IsEnabled = scene.Components.Count > 1;
			fullExplosionDistance = ExplosionOptions.IsEnabled ?
				0.55 * Math.Max(scene.Bounds.SizeX, Math.Max(scene.Bounds.SizeY, scene.Bounds.SizeZ)) : 0;
			ExplosionAvailability.Text = "This model has no separable components.";
			ExplosionAvailability.Visibility = ExplosionOptions.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
			UpdateExplosionReadouts();
			UpdateExplosionDirections();
		}

		private void UpdateExplosionDirections()
		{
			int index = ExplosionDirection.SelectedIndex;
			ExplosionComponent.SetDirections(scene.Components, scene.Bounds,
				index > 0 ? WorldAxes[index - 1] : new Vector3D());
		}

		private void UpdateExplosionReadouts()
		{
			ExplosionAmountText.Text = string.Format("{0:0}%", ExplosionAmount.Value);
			ExplosionDistanceText.Text = string.Format("{0:0.00}×", ExplosionDistance.Value);
		}

		private void ExplosionOption_Changed(object sender, RoutedEventArgs e)
		{
			if (!uiReady || resettingExplosion)
				return;
			UpdateExplosionReadouts();
			if (scene == null)
				return;
			if (sender == ExplosionDirection)
				UpdateExplosionDirections();
			RetargetExplosion();
			if (sender == ExplosionEnabled)
				UpdateExplosionOverlay();
		}

		private void ExplosionOverlay_Changed(object sender, RoutedEventArgs e)
		{
			if (uiReady && !resettingExplosion)
				UpdateExplosionOverlay();
		}

		private void ResetExplosion_Click(object sender, RoutedEventArgs e)
		{
			ExplosionAmount.Value = 0;
		}

		private void RetargetExplosion()
		{
			if (scene == null || scene.Components.Count < 2)
				return;

			double distance = ExplosionEnabled.IsChecked == true ?
				fullExplosionDistance * ExplosionDistance.Value * ExplosionAmount.Value / 100 : 0;
			bool selectedOnly = ExplosionScope.SelectedIndex == 1;
			bool targetChanged = false;
			foreach (var component in scene.Components)
			{
				var target = distance > 0 && (!selectedOnly || component.Selected) ?
					component.Direction * distance : new Vector3D();
				targetChanged |= component.Target != target;
				component.Target = target;
			}

			if (ExplosionAnimation.IsChecked != true)
			{
				if (targetChanged || explosionAnimating)
				{
					StopExplosionAnimation();
					ApplyExplosionFrame(1);
					UpdateCamera();
				}
			}
			else if (targetChanged)
			{
				foreach (var component in scene.Components)
					component.Start = component.Offset;
				explosionElapsed = 0;
				explosionAnimating = true;
				UpdateFrameSubscription();
			}
		}

		private void AdvanceExplosion(double seconds)
		{
			if (!explosionAnimating)
				return;
			explosionElapsed += seconds;
			double progress = Math.Min(1, explosionElapsed / ExplosionDuration);
			double remaining = 1 - progress;
			// Ease out so the assembly starts tracking a dragged slider immediately.
			ApplyExplosionFrame(1 - remaining * remaining * remaining);
			if (progress == 1)
				StopExplosionAnimation();
		}

		private void StopExplosionAnimation()
		{
			explosionAnimating = false;
			UpdateFrameSubscription();
		}

		private void ApplyExplosionFrame(double progress)
		{
			var bounds = Rect3D.Empty;
			bool displaced = false;
			foreach (var component in scene.Components)
			{
				var offset = progress == 1 ? component.Target :
					component.Start + (component.Target - component.Start) * progress;
				component.Offset = offset;
				displaced |= offset.LengthSquared > 0;
				var componentBounds = component.Bounds;
				componentBounds.Offset(offset);
				bounds.Union(componentBounds);
			}
			explodedBounds = displaced ? bounds : Rect3D.Empty;
			sortedCameraBack = null;
			fittedBounds = Rect3D.Empty;
			UpdateMeasureReadouts();
		}

		private void UpdateExplosionOverlay()
		{
			bool active = scene != null && (ExplosionEnabled.IsChecked == true || explosionAnimating);
			bool guides = active && ExplosionGuides.IsChecked == true;
			bool labels = active && ExplosionLabels.IsChecked == true;
			ExplosionGuideOverlay.Visibility = guides ? Visibility.Visible : Visibility.Collapsed;
			ExplosionLabelOverlay.Visibility = labels ? Visibility.Visible : Visibility.Collapsed;
			if ((!guides && !labels) || Viewport.ActualWidth <= 0 || Viewport.ActualHeight <= 0)
				return;

			var projection = (ProjectionCamera)Viewport.Camera;
			var right = CameraRight;
			var back = CameraBack;
			var up = Vector3D.CrossProduct(back, right);
			double width = Viewport.ActualWidth;
			double height = Viewport.ActualHeight;
			labelLocations.Clear();

			// Prefer labels for selected components when neighbouring labels would overlap.
			if (guides)
			{
				foreach (var component in scene.Components)
					UpdateExplosionGuide(component, projection, right, up, back, width, height);
			}
			if (!labels)
				return;
			foreach (var component in scene.Components)
				if (component.Selected)
					UpdateExplosionLabel(component, projection, right, up, back, width, height);
			foreach (var component in scene.Components)
				if (!component.Selected)
					UpdateExplosionLabel(component, projection, right, up, back, width, height);
		}

		private Point ProjectExplosionPoint(Point3D point, ProjectionCamera camera, Vector3D right,
			Vector3D up, Vector3D back, double width, double height)
		{
			var relative = point - camera.Position;
			double depth = -Vector3D.DotProduct(relative, back);
			if (depth < camera.NearPlaneDistance)
				return new Point(double.NaN, double.NaN);
			double scale = useOrthographic ? width / orthographic.Width : width / (2 * depth * HorizontalHalfFovTangent);
			return new Point(width / 2 + Vector3D.DotProduct(relative, right) * scale,
				height / 2 - Vector3D.DotProduct(relative, up) * scale);
		}

		private void UpdateExplosionGuide(ExplosionComponent component, ProjectionCamera camera, Vector3D right,
			Vector3D up, Vector3D back, double width, double height)
		{
			Line line;
			explosionGuides.TryGetValue(component, out line);
			var offset = component.Offset;
			if (component.Visible && offset.LengthSquared > 0)
			{
				var from = ProjectExplosionPoint(component.Centre, camera, right, up, back, width, height);
				var to = ProjectExplosionPoint(component.Centre + offset, camera, right, up, back, width, height);
				if (!double.IsNaN(from.X) && !double.IsNaN(to.X))
				{
					if (line == null)
					{
						line = new Line { StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 }, Opacity = 0.65 };
						line.SetResourceReference(Shape.StrokeProperty, "Muted");
						explosionGuides.Add(component, line);
						ExplosionGuideOverlay.Children.Add(line);
					}
					line.X1 = from.X; line.Y1 = from.Y;
					line.X2 = to.X; line.Y2 = to.Y;
					line.Visibility = Visibility.Visible;
					return;
				}
			}
			if (line != null)
				line.Visibility = Visibility.Collapsed;
		}

		private void UpdateExplosionLabel(ExplosionComponent component, ProjectionCamera camera, Vector3D right,
			Vector3D up, Vector3D back, double width, double height)
		{
			Border label;
			explosionLabels.TryGetValue(component, out label);
			if (component.Visible && component.Node.HasOriginalName && labelLocations.Count < 80)
			{
				var point = ProjectExplosionPoint(component.Centre + component.Offset, camera, right, up, back, width, height);
				if (new Rect(0, 0, width, height).Contains(point))
				{
					if (label == null)
					{
						var text = new TextBlock { Text = component.Node.Name, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
						text.SetResourceReference(TextBlock.ForegroundProperty, "Text");
						label = new Border { Child = text, Padding = new Thickness(5, 2, 5, 2), CornerRadius = new CornerRadius(3),
							MaxWidth = 210, BorderThickness = new Thickness(1) };
						label.SetResourceReference(Border.BackgroundProperty, "ViewportHint");
						label.SetResourceReference(Border.BorderBrushProperty, "Border");
						explosionLabels.Add(component, label);
						ExplosionLabelOverlay.Children.Add(label);
					}
					label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
					Size size = label.DesiredSize;
					if (size.Width <= width)
					{
						double x = Math.Max(0, Math.Min(width - size.Width, point.X - size.Width / 2));
						for (int slot = 0; slot < 3; slot++)
						{
							double y = slot == 0 ? point.Y - size.Height - 5 :
								slot == 1 ? point.Y + 5 : point.Y - 2 * size.Height - 8;
							var location = new Rect(new Point(x, y), size);
							if (y >= 0 && location.Bottom <= height && !OverlapsLabel(location))
							{
								Canvas.SetLeft(label, x);
								Canvas.SetTop(label, y);
								label.Visibility = Visibility.Visible;
								labelLocations.Add(location);
								return;
							}
						}
					}
				}
			}
			if (label != null)
				label.Visibility = Visibility.Hidden;
		}

		private bool OverlapsLabel(Rect location)
		{
			location.Inflate(2, 2);
			foreach (var other in labelLocations)
				if (other.IntersectsWith(location))
					return true;
			return false;
		}
	}
}
