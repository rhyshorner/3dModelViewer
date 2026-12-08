using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ModelViewer
{
	public partial class MainWindow
	{
		private static readonly string[] SnapLabels = { "Automatic", "Vertex", "Feature edge", "Midpoint",
			"Nearest on edge", "Face centre", "Surface", "Free point" };
		private MeasurementLayer measurementLayer;
		private bool measurementLayerDrawn;
		private MeasurementPens measurementPens;
		private readonly List<Rect> occupiedMeasurementLabels = new List<Rect>();

		private void InitializeMeasurementOverlay()
		{
			measurementLayer = new MeasurementLayer();
			MeasureOverlayHost.Children.Add(measurementLayer);
		}

		private void DrawMeasurements()
		{
			if (measurementLayer == null)
				return;
			bool draw = scene != null && Viewport.ActualWidth > 0 && Viewport.ActualHeight > 0 &&
				(pinnedMeasurements.Count > 0 || (measureActive && (currentMeasurement != null || measureHover != null)));
			if (!draw && !measurementLayerDrawn)
				return;
			measurementLayerDrawn = draw;
			using (var context = measurementLayer.Drawing.RenderOpen())
			{
				if (!draw)
					return;
				if (measurementPens == null || measurementPens.Dark != darkTheme)
					measurementPens = new MeasurementPens(darkTheme);
				var projection = MeasurementProjection;
				context.PushClip(new RectangleGeometry(projection.Screen));
				occupiedMeasurementLabels.Clear();
				var drawing = new MeasurementDrawing(context, projection, measurementPens, occupiedMeasurementLabels);
				if (measureActive && currentMeasurement != null)
					DrawMeasurement(drawing, currentMeasurement);
				foreach (var pinned in pinnedMeasurements)
					if (pinned.Measurement.Visible)
						DrawMeasurement(drawing, pinned.Measurement);
				if (measureActive && measureHover != null && IsPartVisible(measureHover.Part))
				{
					drawing.Pick(measureHover, true);
					Point marker;
					if (projection.Project(measureHover.Position(true), out marker))
						drawing.Label(marker + new Vector(20, 14), SnapLabels[(int)measureHover.Snap], false);
				}
				context.Pop();
			}
		}

		private void DrawMeasurement(MeasurementDrawing drawing, Measurement measurement)
		{
			if (measurement.Mode == MeasurementMode.Bounds)
			{
				DrawMeasuredBounds(drawing, measurement);
				return;
			}
			foreach (var pick in measurement.Picks)
				if (!IsPartVisible(pick.Part))
					return;
			foreach (var pick in measurement.Picks)
				drawing.Pick(pick, false);
			if (!measurement.Complete)
				return;

			var first = measurement.Picks[0];
			bool differentPlacement = false;
			if (measurement.Picks.Count > 1 && !measurement.Displayed)
				foreach (var pick in measurement.Picks)
					differentPlacement |= pick.Part.Component.Offset != first.Part.Component.Offset;
			string suffix = measurement.Displayed ? " · Displayed" : differentPlacement ? " · Assembly" : "";
			switch (measurement.Mode)
			{
				case MeasurementMode.Distance:
					drawing.Dimension(first.Position(true), measurement.Picks[1].Position(true),
						MeasurementValue(measurement) + suffix, 0, differentPlacement);
					break;
				case MeasurementMode.Edge:
					drawing.Dimension(first.Transform(first.Edge.A, true), first.Transform(first.Edge.B, true),
						MeasurementValue(measurement) + suffix, 17, false);
					break;
				case MeasurementMode.Face:
					DrawPlaneDistance(drawing, measurement, suffix, differentPlacement);
					break;
				case MeasurementMode.Angle:
					DrawMeasuredAngle(drawing, measurement, suffix, differentPlacement);
					break;
			}
		}

		private void DrawPlaneDistance(MeasurementDrawing drawing, Measurement measurement, string suffix, bool differentPlacement)
		{
			var first = measurement.Picks[0];
			var second = measurement.Picks[1];
			var p = first.Position(measurement.Displayed);
			var q = second.Position(measurement.Displayed);
			if (double.IsNaN(measurement.Value))
			{
				drawing.LabelAtWorld(first.Position(true) + (second.Position(true) - first.Position(true)) / 2,
					"Non-parallel planes", true);
				return;
			}
			var normal = first.Normal;
			normal.Normalize();
			var foot = p + normal * Vector3D.DotProduct(q - p, normal);
			if (!measurement.Displayed)
				foot += second.Part.Component.Offset;
			drawing.Segment(second.Position(true), foot, measurementPens.Guide);
			drawing.Dimension(first.Position(true), foot, MeasurementValue(measurement) + " · Planes" + suffix, 21, differentPlacement);
		}

		private void DrawMeasuredAngle(MeasurementDrawing drawing, Measurement measurement, string suffix, bool differentPlacement)
		{
			var a = measurement.Picks[0];
			var b = measurement.Picks[1];
			var vertex = b.Position(true);
			Vector3D u, v;
			double radius;
			if (measurement.AngleMode == MeasurementAngle.Points)
			{
				var c = measurement.Picks[2];
				var origin = b.Position(measurement.Displayed);
				u = a.Position(measurement.Displayed) - origin;
				v = c.Position(measurement.Displayed) - origin;
				radius = Math.Min((a.Position(true) - vertex).Length, (c.Position(true) - vertex).Length) * 0.32;
				var pen = differentPlacement ? measurementPens.Dashed : measurementPens.Strong;
				drawing.Segment(vertex, a.Position(true), pen);
				drawing.Segment(vertex, c.Position(true), pen);
			}
			else
			{
				vertex = a.Position(true);
				u = measurement.AngleMode == MeasurementAngle.Edges ? a.EdgeDirection : a.Normal;
				v = measurement.AngleMode == MeasurementAngle.Edges ? b.EdgeDirection : b.Normal;
				if (measurement.AngleMode != MeasurementAngle.Normals && Vector3D.DotProduct(u, v) < 0)
					v = -v;
				radius = measurement.AngleMode == MeasurementAngle.Edges ?
					Math.Min(u.Length, v.Length) * 0.22 : modelRadius * 0.15;
			}
			var value = measurement.Value;
			if (double.IsNaN(value) || radius <= 0)
			{
				drawing.LabelAtWorld(vertex, "Angle undefined", true);
				return;
			}
			string convention = measurement.AngleMode == MeasurementAngle.Planes ? " · Unsigned planes" :
				measurement.AngleMode == MeasurementAngle.Normals ? " · Mesh normals" : "";
			string label = MeasurementValue(measurement) + convention + suffix;
			drawing.Angle(vertex, u, v, radius, value, label, CameraBack);
		}

		private void DrawMeasuredBounds(MeasurementDrawing drawing, Measurement measurement)
		{
			if (measurement.Bounds == null)
				return;
			bool visible;
			Vector3D anchor;
			var bounds = measurement.Bounds.GetBounds(measurement.Displayed, IsPartVisible, out visible, out anchor);
			if (bounds.IsEmpty || !visible)
				return;
			var frame = measurement.Bounds.Frame;
			var worldCentre = frame.Transform(bounds.Location + new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ) / 2) + anchor;
			Point screenCentre;
			if (!drawing.Projection.Project(worldCentre, out screenCentre))
				screenCentre = new Point(drawing.Projection.Screen.Width / 2, drawing.Projection.Screen.Height / 2);
			for (int axis = 0; axis < 3; axis++)
			{
				int step = 1 << axis;
				double best = double.NegativeInfinity;
				Point3D first = new Point3D(), second = new Point3D();
				double extension = 18;
				for (int i = 0; i < 8; i++)
				{
					if ((i & step) != 0)
						continue;
					var a = frame.Transform(MeasurementMath.Corner(bounds, i)) + anchor;
					var b = frame.Transform(MeasurementMath.Corner(bounds, i + step)) + anchor;
					drawing.Segment(a, b, measurementPens.Guide);
					Point p, q;
					if (!drawing.Projection.Project(a, out p) || !drawing.Projection.Project(b, out q))
						continue;
					Vector edge = q - p;
					Vector away = p + edge / 2 - screenCentre;
					double score = away.LengthSquared + 0.18 * edge.LengthSquared;
					if (score > best)
					{
						best = score;
						first = a; second = b;
						extension = edge.X * away.Y - edge.Y * away.X > 0 ? 18 : -18;
					}
				}
				double length = axis == 0 ? bounds.SizeX : axis == 1 ? bounds.SizeY : bounds.SizeZ;
				if (!double.IsNegativeInfinity(best))
					drawing.Dimension(first, second, "XYZ"[axis] + " " + FormatLength(length, true),
						extension, false);
			}
			drawing.LabelAtWorld(worldCentre, (measurement.Bounds.Local ? "Local" : "World") +
				" AABB · " + (measurement.Displayed ? "Displayed" : "Assembly"), true);
		}

		private sealed class MeasurementLayer : FrameworkElement
		{
			public readonly DrawingVisual Drawing = new DrawingVisual();
			public MeasurementLayer() { AddVisualChild(Drawing); }
			protected override int VisualChildrenCount { get { return 1; } }
			protected override Visual GetVisualChild(int index) { return Drawing; }
		}

		private sealed class MeasurementPens
		{
			public readonly bool Dark;
			public readonly Brush Accent, Background, FaceFill;
			public readonly Pen Strong, Guide, Hover, Dashed, Badge;

			public MeasurementPens(bool dark)
			{
				Dark = dark;
				Color blue = dark ? Color.FromRgb(135, 198, 255) : Color.FromRgb(23, 91, 150);
				Accent = FrozenBrush(blue);
				Background = FrozenBrush(dark ? Color.FromArgb(245, 29, 41, 56) : Color.FromArgb(247, 248, 252, 255));
				blue.A = 40;
				FaceFill = FrozenBrush(blue);
				blue.A = 115;
				Guide = MakePen(FrozenBrush(blue), 1, DashStyles.Dash);
				Badge = MakePen(FrozenBrush(blue), 1, null);
				Strong = MakePen(Accent, 1.5, null);
				Hover = MakePen(Accent, 2.7, null);
				Dashed = MakePen(Accent, 1.5, DashStyles.Dash);
			}

			private static Pen MakePen(Brush colour, double width, DashStyle dash)
			{
				var pen = new Pen(colour, width);
				if (dash != null)
					pen.DashStyle = dash;
				pen.Freeze();
				return pen;
			}
		}

		private sealed class MeasurementDrawing
		{
			private static readonly Typeface LabelTypeface = new Typeface("Segoe UI");
			private readonly DrawingContext context;
			private readonly MeasurementPens pens;
			private readonly List<Rect> occupiedLabels;
			public readonly ViewportProjection Projection;

			public MeasurementDrawing(DrawingContext context, ViewportProjection projection, MeasurementPens pens, List<Rect> occupied)
			{
				this.context = context; Projection = projection; this.pens = pens; occupiedLabels = occupied;
			}

			public void Pick(MeasurementPick pick, bool hover)
			{
				if (pick.Face != null)
					Face(pick, hover);
				if (pick.Edge != null)
					Segment(pick.Transform(pick.Edge.A, true), pick.Transform(pick.Edge.B, true), hover ? pens.Hover : pens.Strong);
				Point point;
				if (!Projection.Project(pick.Position(true), out point) || !Projection.Screen.Contains(point))
					return;
				var pen = pens.Strong;
				if (hover && pick.Snap == MeasurementSnap.Vertex)
					context.DrawRectangle(pens.Background, pen, new Rect(point.X - 4, point.Y - 4, 8, 8));
				else if (hover && pick.Snap == MeasurementSnap.Midpoint)
					Triangle(point + new Vector(0, -5), point + new Vector(-5, 4), point + new Vector(5, 4), pens.Background, pen);
				else
				{
					context.DrawEllipse(hover ? pens.Background : pens.Accent, hover ? pen : pens.Badge, point, 3.5, 3.5);
					if (hover && (pick.Snap == MeasurementSnap.Free || pick.Snap == MeasurementSnap.FaceCentre))
					{
						context.DrawLine(pen, point - new Vector(6, 0), point + new Vector(6, 0));
						context.DrawLine(pen, point - new Vector(0, 6), point + new Vector(0, 6));
					}
				}
			}

			private void Face(MeasurementPick pick, bool hover)
			{
				var face = pick.Face;
				var topology = face.Topology;
				// For densely tessellated faces the cached perimeter gives the full
				// region highlight without projecting thousands of internal triangles.
				if (face.Triangles.Count <= 256)
				{
					var fill = new StreamGeometry { FillRule = FillRule.Nonzero };
					using (var writer = fill.Open())
					{
						foreach (var triangle in face.Triangles)
						{
							Point a, b, c;
							if (Projection.Project(pick.Transform(topology.TrianglePoint(triangle, 0), true), out a) &&
								Projection.Project(pick.Transform(topology.TrianglePoint(triangle, 1), true), out b) &&
								Projection.Project(pick.Transform(topology.TrianglePoint(triangle, 2), true), out c))
							{
								writer.BeginFigure(a, true, true);
								writer.LineTo(b, false, false);
								writer.LineTo(c, false, false);
							}
						}
					}
					context.DrawGeometry(pens.FaceFill, null, fill);
				}
				foreach (var edge in face.Boundary)
					Segment(pick.Transform(topology.Vertex(edge.A), true), pick.Transform(topology.Vertex(edge.B), true),
						hover ? pens.Guide : pens.Strong);
			}

			public void Segment(Point3D a, Point3D b, Pen pen)
			{
				Point first, second;
				double from, to, da, db;
				if (Projection.ProjectSegment(a, b, out first, out second, out from, out to, out da, out db) &&
					Clip(ref first, ref second, Projection.Screen))
					context.DrawLine(pen, first, second);
			}

			public void Dimension(Point3D a, Point3D b, string label, double extension, bool dashed)
			{
				Point p, q;
				double from, to, da, db;
				if (!Projection.ProjectSegment(a, b, out p, out q, out from, out to, out da, out db))
					return;
				var line = q - p;
				double length = line.Length;
				if (line.Length > 0)
				{
					line.Normalize();
					var offset = new Vector(-line.Y, line.X) * extension;
					if (extension != 0)
					{
						DrawClipped(p, p + offset, pens.Guide);
						DrawClipped(q, q + offset, pens.Guide);
						p += offset; q += offset;
					}
				}
				if (!Clip(ref p, ref q, Projection.Screen))
					return;
				context.DrawLine(dashed ? pens.Dashed : pens.Strong, p, q);
				if (length > 18)
				{
					if (from == 0) Arrow(p, line);
					if (to == 1) Arrow(q, -line);
				}
				else if (length > 0.5 && from == 0 && to == 1)
				{
					DrawClipped(p - line * 10, q + line * 10, pens.Strong);
					Arrow(p, -line);
					Arrow(q, line);
				}
				Label(p + (q - p) / 2, label, true);
			}

			public void Angle(Point3D vertex, Vector3D first, Vector3D second, double radius,
				double degrees, string label, Vector3D cameraBack)
			{
				first.Normalize(); second.Normalize();
				var perpendicular = second - first * Vector3D.DotProduct(first, second);
				if (perpendicular.LengthSquared < 1e-20)
				{
					perpendicular = Vector3D.CrossProduct(first, cameraBack);
					if (perpendicular.LengthSquared < 1e-20)
						perpendicular = Vector3D.CrossProduct(first, Math.Abs(first.X) < 0.9 ? WorldAxes[0] : WorldAxes[1]);
				}
				perpendicular.Normalize();
				double radians = degrees * Math.PI / 180;
				Point3D previous = vertex + first * radius;
				Segment(vertex, vertex + first * radius * 1.3, pens.Guide);
				Segment(vertex, vertex + second * radius * 1.3, pens.Guide);
				for (int i = 1; i <= 24; i++)
				{
					double t = radians * i / 24;
					var next = vertex + (first * Math.Cos(t) + perpendicular * Math.Sin(t)) * radius;
					Segment(previous, next, pens.Strong);
					previous = next;
				}
				LabelAtWorld(vertex + (first * Math.Cos(radians / 2) + perpendicular * Math.Sin(radians / 2)) * radius * 1.15, label, true);
			}

			private void Arrow(Point tip, Vector inward)
			{
				if (!Projection.Screen.Contains(tip))
					return;
				var side = new Vector(-inward.Y, inward.X);
				Triangle(tip, tip + inward * 7 + side * 2.8, tip + inward * 7 - side * 2.8, pens.Accent, null);
			}

			private void Triangle(Point a, Point b, Point c, Brush fill, Pen outline)
			{
				var geometry = new StreamGeometry();
				using (var writer = geometry.Open())
				{
					writer.BeginFigure(a, true, true);
					writer.LineTo(b, true, false);
					writer.LineTo(c, true, false);
				}
				context.DrawGeometry(fill, outline, geometry);
			}

			private void DrawClipped(Point a, Point b, Pen pen)
			{
				if (Clip(ref a, ref b, Projection.Screen))
					context.DrawLine(pen, a, b);
			}

			private static bool Clip(ref Point a, ref Point b, Rect screen)
			{
				var d = b - a;
				double min = 0, max = 1;
				if (!ClipAxis(a.X, d.X, screen.Left, screen.Right, ref min, ref max) ||
					!ClipAxis(a.Y, d.Y, screen.Top, screen.Bottom, ref min, ref max))
					return false;
				b = a + d * max;
				a += d * min;
				return true;
			}

			private static bool ClipAxis(double start, double delta, double low, double high, ref double min, ref double max)
			{
				if (delta == 0)
					return start >= low && start <= high;
				double a = (low - start) / delta, b = (high - start) / delta;
				min = Math.Max(min, Math.Min(a, b));
				max = Math.Min(max, Math.Max(a, b));
				return min <= max;
			}

			public void LabelAtWorld(Point3D anchor, string label, bool strong)
			{
				Point screen;
				if (Projection.Project(anchor, out screen))
					Label(screen, label, strong);
			}

			public void Label(Point anchor, string label, bool strong)
			{
				Rect screen = Projection.Screen;
				if (!screen.Contains(anchor) || screen.Width < 30 || screen.Height < 25)
					return;
				var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
					LabelTypeface, strong ? 12 : 11, pens.Accent);
				text.MaxTextWidth = screen.Width - 20;
				text.Trimming = TextTrimming.CharacterEllipsis;
				double width = text.Width + 12, height = text.Height + 6;
				double x = Math.Max(3, Math.Min(screen.Width - width - 3, anchor.X - width / 2));
				for (int i = 0; i < 5; i++)
				{
					double y = i == 0 ? anchor.Y - height - 5 : i % 2 == 0 ? anchor.Y - height * (1 + i / 2) - 7 :
						anchor.Y + 5 + height * (i / 2);
					var rect = new Rect(x, y, width, height);
					if (y < 2 || rect.Bottom > screen.Height - 2 || Overlaps(rect))
						continue;
					occupiedLabels.Add(rect);
					context.DrawRoundedRectangle(pens.Background, pens.Badge, rect, 4, 4);
					context.DrawText(text, rect.TopLeft + new Vector(6, 3));
					return;
				}
			}

			private bool Overlaps(Rect rect)
			{
				rect.Inflate(2, 2);
				foreach (var other in occupiedLabels)
					if (rect.IntersectsWith(other))
						return true;
				return false;
			}
		}
	}
}
