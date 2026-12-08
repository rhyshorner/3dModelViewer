using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ModelViewer
{
	public partial class MainWindow
	{
		private const double QuarterTurn = Math.PI / 2;
		private const double OrbitPitchLimit = 89 * Math.PI / 180;

		private Point3D modelCentre;
		private double modelRadius = 1;
		private double navigationRadius = 1;
		private CameraState current = CameraState.Isometric;
		private CameraState goal = CameraState.Isometric;
		private readonly OrthographicCamera orthographic = new OrthographicCamera();
		private bool useOrthographic;
		private Rect3D fittedBounds = Rect3D.Empty;
		private MouseButton? dragButton;
		private Point pressPosition;
		private Point dragPosition;
		private bool dragged;
		private readonly Stopwatch frameClock = new Stopwatch();
		private long lastFrame;
		private bool cameraAnimating;
		private long lastDrag;
		private Vector dragVelocity;
		private Vector coastVelocity;
		private MouseButton coastButton;

		private Vector3D CameraBack { get { return current.Back; } }
		private Vector3D CameraRight { get { return current.Right; } }

		private double HorizontalHalfFovTangent
		{
			get { return Math.Tan(Camera.FieldOfView * Math.PI / 360); }
		}

		private void UpdateCamera()
		{
			var back = CameraBack;
			var up = Vector3D.CrossProduct(back, CameraRight);
			ProjectionCamera projection = Camera;
			double cameraDistance = current.Distance;
			var clipCentre = modelCentre;
			double clipRadius = modelRadius;
			if (!explodedBounds.IsEmpty)
			{
				var size = new Vector3D(explodedBounds.SizeX, explodedBounds.SizeY, explodedBounds.SizeZ);
				clipCentre = explodedBounds.Location + size / 2;
				clipRadius = size.Length / 2;
			}
			if (useOrthographic)
			{
				projection = orthographic;
				orthographic.Width = 2 * current.Distance * HorizontalHalfFovTangent;
				// Leave depth for the largest explosion. Orthographic scale depends on
				// Width, so this clearance keeps the pose fixed while parts are moving.
				double clearance = 2 * modelRadius + fullExplosionDistance * ExplosionDistance.Maximum;
				cameraDistance = Math.Max(current.Distance, Vector3D.DotProduct(modelCentre - current.Pivot, back) + clearance);
			}

			var position = current.Pivot + back * cameraDistance;
			projection.Position = position;
			projection.LookDirection = -back * cameraDistance;
			projection.UpDirection = up;

			double centreDepth = Vector3D.DotProduct(position - clipCentre, back);
			projection.NearPlaneDistance = Math.Max(Math.Min(current.Distance, navigationRadius) * 0.001,
				centreDepth - clipRadius * 1.05);
			if (Viewport.Camera != projection)
				Viewport.Camera = projection;

			UpdateLightDirection();
			UpdateAxes(back, up);
			SortTransparency(back);
			UpdateExplosionOverlay();
			RefreshMeasurementHover();
			if (measureActive || pinnedMeasurements.Count > 0)
				DrawMeasurements();
		}

		private void FitBounds(Rect3D bounds)
		{
			FitBounds(bounds, current, false);
		}

		private void FitBounds(Rect3D bounds, CameraState view, bool animate)
		{
			if (bounds.IsEmpty)
				return;

			fittedBounds = bounds;
			var size = new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ);
			view.Pivot = bounds.Location + size * 0.5;
			navigationRadius = size.Length * 0.5;
			double width = Viewport.ActualWidth;
			double height = Viewport.ActualHeight;
			double aspect = width > 0 && height > 0 ? width / height : 1;
			double horizontal = HorizontalHalfFovTangent;
			double vertical = horizontal / aspect;
			var back = view.Back;
			var right = view.Right;
			var up = Vector3D.CrossProduct(back, right);

			// WPF's field of view and orthographic width are horizontal.
			view.Distance = 0;
			for (int corner = 0; corner < 8; corner++)
			{
				var offset = new Vector3D(
					bounds.SizeX * ((corner & 1) == 0 ? -0.5 : 0.5),
					bounds.SizeY * ((corner & 2) == 0 ? -0.5 : 0.5),
					bounds.SizeZ * ((corner & 4) == 0 ? -0.5 : 0.5));
				double depthOffset = useOrthographic ? 0 : Vector3D.DotProduct(offset, back);
				double required = Math.Max(Math.Abs(Vector3D.DotProduct(offset, right)) / horizontal,
					Math.Abs(Vector3D.DotProduct(offset, up)) / vertical);
				view.Distance = Math.Max(view.Distance, depthOffset + required * 1.1);
			}

			view.Distance += navigationRadius * 0.01;
			SetCameraView(view, animate);
		}

		private void FitToView()
		{
			FitBounds(VisibleBounds());
		}

		private void ResetView()
		{
			ShowStandardView(CameraState.Isometric, false);
		}

		private void ShowStandardView(CameraState view, bool animate)
		{
			Rect3D bounds = VisibleBounds();
			if (bounds.IsEmpty && scene != null)
				bounds = scene.Bounds;
			if (bounds.IsEmpty)
				SetCameraView(view, animate);
			else
				FitBounds(bounds, view, animate);
		}

		private void SetCameraView(CameraState view, bool animate)
		{
			coastVelocity = new Vector();
			dragVelocity = new Vector();
			goal = view;
			CommitCameraInput(animate);
		}

		private void FitToView_Click(object sender, RoutedEventArgs e)
		{
			FitToView();
		}

		private void FitSelected_Click(object sender, RoutedEventArgs e)
		{
			FitBounds(SelectedBounds(true));
		}

		private void ResetView_Click(object sender, RoutedEventArgs e)
		{
			ResetView();
		}

		private void StandardView_Click(object sender, RoutedEventArgs e)
		{
			if (scene == null)
				return;

			var view = CameraState.Isometric;
			var menu = sender as MenuItem;
			string name = menu == null ? (string)((Button)sender).Content : (string)menu.Tag;
			if (name != "Iso")
			{
				view.Yaw = view.Pitch = 0;
				switch (name)
				{
					case "Back": view.Yaw = Math.PI; break;
					case "Left": view.Yaw = -QuarterTurn; break;
					case "Right": view.Yaw = QuarterTurn; break;
					case "Top": view.Pitch = QuarterTurn; break;
				}
			}
			ShowStandardView(view, SmoothPresetViews.IsChecked == true);
		}

		private void Projection_Click(object sender, RoutedEventArgs e)
		{
			// Both cameras use the same pivot and horizontal scale at its depth.
			useOrthographic = !useOrthographic;
			UpdateCamera();
			UpdateStatus();
		}

		private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (!fittedBounds.IsEmpty)
				FitBounds(fittedBounds, goal, cameraAnimating);
			else if (uiReady)
			{
				UpdateExplosionOverlay();
				RefreshMeasurementHover();
				DrawMeasurements();
			}
		}

		private void Viewport_MouseDown(object sender, MouseButtonEventArgs e)
		{
			if (scene == null || dragButton.HasValue ||
				(e.ChangedButton != MouseButton.Left && e.ChangedButton != MouseButton.Right))
				return;

			if (ViewportSurface.CaptureMouse())
			{
				ViewportSurface.Focus();
				dragButton = e.ChangedButton;
				pressPosition = dragPosition = e.GetPosition(ViewportSurface);
				dragged = false;
				coastVelocity = dragVelocity = new Vector();
				lastDrag = Stopwatch.GetTimestamp();
				e.Handled = true;
			}
		}

		private void Viewport_MouseUp(object sender, MouseButtonEventArgs e)
		{
			if (dragButton != e.ChangedButton)
				return;

			bool pick = !dragged && dragButton == MouseButton.Left &&
				IsClick(e.GetPosition(ViewportSurface));
			if (dragged && SmoothNavigation.IsChecked == true && NavigationInertia.IsChecked == true &&
				(Stopwatch.GetTimestamp() - lastDrag) / (double)Stopwatch.Frequency < 0.075)
			{
				coastButton = dragButton.Value;
				coastVelocity = dragVelocity;
				CommitCameraInput(true);
			}
			ViewportSurface.ReleaseMouseCapture();
			if (pick)
			{
				Point point = e.GetPosition(Viewport);
				if (measureActive && MeasureMode.SelectedIndex != (int)MeasurementMode.Bounds &&
					(Keyboard.Modifiers & ModifierKeys.Control) == 0)
					MeasureAt(point);
				else
					SelectAt(point);
			}
			RefreshMeasurementHover();

			e.Handled = true;
		}

		private void Viewport_LostMouseCapture(object sender, MouseEventArgs e)
		{
			dragButton = null;
		}

		private bool IsClick(Point position)
		{
			var delta = position - pressPosition;
			return Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
				Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance;
		}

		private void Viewport_MouseMove(object sender, MouseEventArgs e)
		{
			if (!dragButton.HasValue && measureActive)
				QueueMeasurementHover(e.GetPosition(Viewport));
			if (!dragButton.HasValue || Viewport.ActualWidth <= 0)
				return;

			Point position = e.GetPosition(ViewportSurface);
			if (!dragged && IsClick(position))
				return;

			dragged = true;
			Vector delta = position - dragPosition;
			dragPosition = position;
			if (delta.LengthSquared == 0)
				return;

			long now = Stopwatch.GetTimestamp();
			double elapsed = Math.Max(0.012, (now - lastDrag) / (double)Stopwatch.Frequency);
			lastDrag = now;
			dragVelocity = delta / elapsed;
			if (dragVelocity.Length > 1000)
				dragVelocity *= 1000 / dragVelocity.Length;

			fittedBounds = Rect3D.Empty;
			ApplyDrag(dragButton.Value, delta);
			CommitCameraInput(true);
		}

		private void ApplyDrag(MouseButton button, Vector delta)
		{
			if (button == MouseButton.Left)
			{
				double radiansPerPixel = Math.PI / 360 * OrbitSensitivity.Value;
				goal.Yaw = Math.IEEERemainder(goal.Yaw - delta.X * radiansPerPixel, 2 * Math.PI);
				goal.Pitch = Math.Max(-OrbitPitchLimit,
					Math.Min(OrbitPitchLimit, goal.Pitch + delta.Y * radiansPerPixel));
			}
			else if (Viewport.ActualWidth > 0)
			{
				double unitsPerPixel = 2 * goal.Distance * HorizontalHalfFovTangent /
					Viewport.ActualWidth * PanSensitivity.Value;
				var right = goal.Right;
				var up = Vector3D.CrossProduct(goal.Back, right);
				goal.Pivot += (up * delta.Y - right * delta.X) * unitsPerPixel;
			}
		}

		private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
		{
			if (scene == null || e.Delta == 0)
				return;

			fittedBounds = Rect3D.Empty;
			double nearLimit = Math.Min(navigationRadius * 0.02, goal.Distance);
			double farLimit = Math.Max(navigationRadius * 1000, goal.Distance);
			goal.Distance = Math.Max(nearLimit, Math.Min(farLimit,
				goal.Distance * Math.Pow(0.85, e.Delta / 120.0 * ZoomSensitivity.Value)));
			CommitCameraInput(true);
			e.Handled = true;
		}

		private void CommitCameraInput(bool animate)
		{
			if (!animate || SmoothNavigation.IsChecked != true)
			{
				StopCameraAnimation();
				current = goal;
				UpdateCamera();
				return;
			}

			if (cameraAnimating)
				return;
			cameraAnimating = true;
			UpdateFrameSubscription();
		}

		private void UpdateFrameSubscription()
		{
			bool needed = cameraAnimating || explosionAnimating;
			if (needed == frameClock.IsRunning)
				return;
			if (needed)
			{
				lastFrame = 0;
				frameClock.Reset();
				frameClock.Start();
				CompositionTarget.Rendering += AnimationFrame;
			}
			else
			{
				CompositionTarget.Rendering -= AnimationFrame;
				frameClock.Stop();
			}
		}

		private void AnimationFrame(object sender, EventArgs e)
		{
			long now = frameClock.ElapsedTicks;
			double seconds = (now - lastFrame) / (double)Stopwatch.Frequency;
			lastFrame = now;
			if (seconds <= 0)
				return;
			bool explosionUpdated = explosionAnimating;
			AdvanceExplosion(seconds);
			if (cameraAnimating)
				AdvanceCamera(seconds);
			else if (explosionUpdated)
				UpdateCamera();
		}

		private void AdvanceCamera(double seconds)
		{
			if (seconds <= 0)
				return;

			// Disregard long gaps, such as when the dispatcher is blocked or the window is minimized.
			seconds = Math.Min(seconds, 0.1);
			if (coastVelocity.LengthSquared > 0)
			{
				const double decayTime = 0.06;
				double decay = Math.Exp(-seconds / decayTime);
				ApplyDrag(coastButton, coastVelocity * (decayTime * (1 - decay)));
				coastVelocity *= decay;
				if (coastVelocity.LengthSquared < 4)
					coastVelocity = new Vector();
			}

			double yawDelta = Math.IEEERemainder(goal.Yaw - current.Yaw, 2 * Math.PI);
			double pitchDelta = goal.Pitch - current.Pitch;
			var panDelta = goal.Pivot - current.Pivot;
			double zoomDelta = Math.Log(goal.Distance / current.Distance);
			if (Math.Abs(yawDelta) < 0.0001 && Math.Abs(pitchDelta) < 0.0001 &&
				panDelta.Length < current.Distance * 0.0001 && Math.Abs(zoomDelta) < 0.0001 &&
				coastVelocity.LengthSquared == 0)
			{
				current = goal;
				StopCameraAnimation();
			}
			else
			{
				double blend = 1 - Math.Exp(-seconds * 1000 / SmoothingStrength.Value);
				current.Yaw += yawDelta * blend;
				current.Pitch += pitchDelta * blend;
				current.Pivot += panDelta * blend;
				current.Distance *= Math.Exp(zoomDelta * blend);
			}
			UpdateCamera();
		}

		private void StopCameraAnimation()
		{
			coastVelocity = new Vector();
			if (!cameraAnimating)
				return;

			cameraAnimating = false;
			UpdateFrameSubscription();
		}

		private void NavigationOption_Changed(object sender, RoutedEventArgs e)
		{
			if (!uiReady)
				return;
			if (sender == SmoothNavigation && SmoothNavigation.IsChecked != true)
				CommitCameraInput(false);
			if (sender == NavigationInertia && NavigationInertia.IsChecked != true)
				coastVelocity = new Vector();
		}

		private void ResetNavigation_Click(object sender, RoutedEventArgs e)
		{
			SmoothNavigation.IsChecked = true;
			SmoothingStrength.Value = 50;
			OrbitSensitivity.Value = PanSensitivity.Value = ZoomSensitivity.Value = 1;
			NavigationInertia.IsChecked = SmoothPresetViews.IsChecked = false;
		}

		private struct CameraState
		{
			public Point3D Pivot;
			public double Distance;
			public double Yaw;
			public double Pitch;

			public static CameraState Isometric
			{
				get
				{
					return new CameraState
					{
						Distance = 3, Yaw = Math.PI / 4, Pitch = Math.Atan(1 / Math.Sqrt(2))
					};
				}
			}

			public Vector3D Back
			{
				get
				{
					double horizontal = Math.Cos(Pitch);
					return new Vector3D(Math.Sin(Yaw) * horizontal, Math.Sin(Pitch), Math.Cos(Yaw) * horizontal);
				}
			}

			public Vector3D Right
			{
				get { return new Vector3D(Math.Cos(Yaw), 0, -Math.Sin(Yaw)); }
			}
		}
	}
}
