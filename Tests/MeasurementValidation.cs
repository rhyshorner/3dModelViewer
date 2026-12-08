using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using ModelViewer;

partial class ViewerValidation
{
    static void CheckMeasurements(MainWindow window, Viewport3D view, Border surface)
    {
        Call(window, "LoadModel", "measurement-panel.glb");
        Find<ComboBox>(window, "RenderMode").SelectedIndex = 1;
        Call(window, "Measure_Click", window, new RoutedEventArgs());
        window.UpdateLayout();
        var modes = Find<ComboBox>(window, "MeasureMode");
        var angle = Find<ComboBox>(window, "MeasureAngle");
        var snap = Find<ComboBox>(window, "MeasureSnap");
        var units = Find<ComboBox>(window, "MeasureUnits");
        var space = Find<ComboBox>(window, "MeasureSpace");
        var source = Find<ComboBox>(window, "MeasureSourceUnits");
        var result = Find<TextBlock>(window, "MeasureResult");
        Check(units.IsEnabled && units.SelectedIndex == 1 && space.SelectedIndex == 0 &&
            Field<double>(window, "measureSourceScale") == 1, "glTF defaults to mm in original assembly coordinates");
        SetView(window, "Front");
        var plane = new Point3D(0, 0, .009);
        var p = new Point3D(-.299, -.199, .009);
        var q = new Point3D(.299, .199, .009);
        snap.SelectedIndex = 1;
        var cursor = ProjectWorld(view, p);
        Call(window, "UpdateMeasureHover", cursor);
        Check((Point3D)Member(Field<object>(window, "measureHover"), "Local") ==
            MemberPoint(-.3, -.2, .009), "vertex snap preview from native WPF hit");
        MeasureWorld(window, view, p);
        MeasureWorld(window, view, q);
        object current = Field<object>(window, "currentMeasurement");
        CheckNear((double)Member(current, "Value"), Math.Sqrt(.36 + .16), 1e-6, "point-to-point Euclidean distance");
        var delta = (Vector3D)Member(current, "AxisDelta");
        CheckNear(delta.X, .6, 1e-6, "X distance");
        CheckNear(delta.Y, .4, 1e-6, "Y distance");
        CheckNear(delta.Z, 0, 1e-10, "Z distance");
        Check(result.Text.Contains("721") && result.Text.Contains("Test panel") && result.Text.Contains("Axis distances"),
            "point readout includes formatted value, axes and object");
        Call(window, "MeasurePin_Click", window, new RoutedEventArgs());
        var pins = Field<IList>(window, "pinnedMeasurements");
        Check(pins.Count == 1, "pin retains measurement");
        string[] suffixes = { " model units", " mm", " cm", " m", " in", " ft" };
        double[] scales = { 1, 1000, 100, 1, 1 / .0254, 1 / .3048 };
        for (int unit = 0; unit < suffixes.Length; unit++)
        {
            units.SelectedIndex = unit;
            string expected = (Math.Sqrt(.52) * scales[unit]).ToString("F2") + suffixes[unit];
            Check(((TextBlock)Member(pins[0], "Value")).Text.StartsWith(expected, StringComparison.Ordinal),
                "pinned unit conversion updates for" + suffixes[unit]);
        }
        units.SelectedIndex = 1;
        Call(window, "Theme_Click", window, new RoutedEventArgs());
        Check((bool)Member(Field<object>(window, "measurementPens"), "Dark"), "pinned annotations adapt to dark theme");
        Call(window, "Theme_Click", window, new RoutedEventArgs());
        MeasureWorld(window, view, p);
        var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Escape)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        Call(window, "Window_KeyDown", window, escape);
        Check(escape.Handled && Field<object>(window, "currentMeasurement") == null && pins.Count == 1, "Escape clears current picks and keeps pins");

        snap.SelectedIndex = 3;
        var midpoint = Call(window, "FindMeasurePick", ProjectWorld(view, new Point3D(0, .199, .009)));
        Check((Point3D)Member(midpoint, "Local") == MemberPoint(0, .2, .009), "welded collinear segments snap to full edge midpoint");
        snap.SelectedIndex = 2;
        Check(Call(window, "FindMeasurePick", ProjectWorld(view, plane)) == null,
            "internal coplanar triangle edges are excluded");
        modes.SelectedIndex = 1;
        MeasureWorld(window, view, new Point3D(-.08, .199, .009));
        current = Field<object>(window, "currentMeasurement");
        CheckNear((double)Member(current, "Value"), .6, 1e-6, "merged straight edge length");

        modes.SelectedIndex = 2;
        MeasureWorld(window, view, plane);
        var front = ((IList)Member(Field<object>(window, "currentMeasurement"), "Picks"))[0];
        Check(((IList)Member(Member(front, "Face"), "Triangles")).Count == 3, "welded coplanar front selects all triangles");
        SetView(window, "Back");
        MeasureWorld(window, view, new Point3D(.05, .03, -.009));
        current = Field<object>(window, "currentMeasurement");
        CheckNear((double)Member(current, "Value"), .018, 1e-6, "opposite planes measure panel thickness");
        Check(result.Text.Contains("18") && result.Text.Contains("infinite planes"), "plane distance is identified as infinite-plane separation");
        Call(window, "MeasureClear_Click", window, new RoutedEventArgs());
        MeasureWorld(window, view, new Point3D(0, 0, -.009));
        SetView(window, "Right");
        MeasureWorld(window, view, new Point3D(.3, 0, 0));
        Check(result.Text.Contains("Non-parallel") &&
            double.IsNaN((double)Member(Field<object>(window, "currentMeasurement"), "Value")), "non-parallel planes have no constant spacing");

        modes.SelectedIndex = 3;
        snap.SelectedIndex = 7;
        SetView(window, "Front");
        MeasureWorld(window, view, new Point3D(.15, 0, .009));
        MeasureWorld(window, view, plane);
        MeasureWorld(window, view, new Point3D(.15, .15, .009));
        CheckNear((double)Member(Field<object>(window, "currentMeasurement"), "Value"), 45, 0.001, "45 degree point angle");
        Call(window, "MeasureClear_Click", window, new RoutedEventArgs());
        MeasureWorld(window, view, plane);
        MeasureWorld(window, view, plane);
        MeasureWorld(window, view, plane);
        Check(result.Text.Contains("undefined"), "coincident points give an undefined angle");
        angle.SelectedIndex = 1;
        MeasureWorld(window, view, new Point3D(0, .199, .009));
        MeasureWorld(window, view, new Point3D(.299, 0, .009));
        CheckNear((double)Member(Field<object>(window, "currentMeasurement"), "Value"), 90, 1e-8, "90 degree straight edge angle");
        angle.SelectedIndex = 2;
        MeasureWorld(window, view, plane);
        SetView(window, "Right");
        MeasureWorld(window, view, new Point3D(.3, 0, 0));
        CheckNear((double)Member(Field<object>(window, "currentMeasurement"), "Value"), 90, 1e-8, "90 degree plane angle");
        Check(result.Text.Contains("Unsigned"), "plane angle convention is explicit");
        angle.SelectedIndex = 3;
        SetView(window, "Front");
        MeasureWorld(window, view, plane);
        SetView(window, "Back");
        MeasureWorld(window, view, new Point3D(0, 0, -.009));
        CheckNear((double)Member(Field<object>(window, "currentMeasurement"), "Value"), 180, 1e-8,
            "opposing surface normals give a directed-vector angle");

        modes.SelectedIndex = 4;
        Call(window, "MeasureBounds_Click", window, new RoutedEventArgs());
        Check(result.Text.Contains("World AABB") && result.Text.Contains("600") && result.Text.Contains("400"),
            "world bounding dimensions");
        Call(window, "LoadModel", "explosion-nested.glb");
        Check(pins.Count == 0 && Field<object>(window, "currentMeasurement") == null, "replacement clears pinned and active measurements");
        var root = (TreeViewItem)Find<TreeView>(window, "SceneTree").Items[0];
        var leaf = (TreeViewItem)((TreeViewItem)root.Items[0]).Items[0];
        leaf.IsSelected = true;
        Find<ComboBox>(window, "MeasureBoundsScope").SelectedIndex = 1;
        Find<ComboBox>(window, "MeasureBoundsAxes").SelectedIndex = 1;
        Call(window, "MeasureBounds_Click", window, new RoutedEventArgs());
        string text = result.Text;
        Check(text.Contains("Local AABB") && text.Contains("X 8000") && text.Contains("Y 2000") && text.Contains("Z 500"),
            "component-local bounds retain parent scale and all primitives of the picked component");
        Find<ComboBox>(window, "MeasureBoundsAxes").SelectedIndex = 0;
        Call(window, "MeasureBounds_Click", window, new RoutedEventArgs());
        Check(result.Text.Contains("X 2000") && result.Text.Contains("Y 8000"), "world bounds reflect the nested rotation");

        Call(window, "LoadModel", "instance.glb");
        modes.SelectedIndex = 0;
        snap.SelectedIndex = 7;
        SetView(window, "Front");
        MeasureWorld(window, view, new Point3D(0, 0, 0));
        MeasureWorld(window, view, new Point3D(6, 0, 0));
        current = Field<object>(window, "currentMeasurement");
        var picks = (IList)Member(current, "Picks");
        var firstPart = Member(picks[0], "Part");
        var secondPart = Member(picks[1], "Part");
        Check(firstPart != secondPart && Member(firstPart, "Mesh") == Member(secondPart, "Mesh"), "shared mesh picks preserve instance identity");
        CheckNear((double)Member(current, "Value"), 6, 1e-5, "original shared instance distance");
        var firstComponent = Member(firstPart, "Component");
        Find<ComboBox>(window, "ExplosionDirection").SelectedIndex = 1;
        Find<Slider>(window, "ExplosionAmount").Value = 100;
        Find<CheckBox>(window, "ExplosionEnabled").IsChecked = true;
        Call(window, "AdvanceExplosion", 0.09);
        var moving = (Vector3D)Member(firstComponent, "Offset");
        Check(moving.X < 0 && (Point3D)MemberCall(picks[0], "Position", true) ==
            (Point3D)MemberCall(picks[0], "Position", false) + moving, "markers follow the instance during explosion animation");
        CheckNear((double)Member(current, "Value"), 6, 1e-5, "assembly measurement excludes explosion");
        space.SelectedIndex = 1;
        Check((double)Member(current, "Value") > 6, "displayed measurement includes explosion");
        Find<CheckBox>(window, "ExplosionAnimation").IsChecked = false;
        space.SelectedIndex = 0;
        Call(window, "MeasurePin_Click", window, new RoutedEventArgs());
        leaf = (TreeViewItem)((TreeViewItem)Find<TreeView>(window, "SceneTree").Items[0]).Items[0];
        leaf.IsSelected = true;
        var visual = (DrawingVisual)Member(Field<object>(window, "measurementLayer"), "Drawing");
        Check(!visual.Drawing.Bounds.IsEmpty, "pinned overlay is drawn");
        Call(window, "IsolateSelected_Click", window, new RoutedEventArgs());
        Check(visual.Drawing.Bounds.IsEmpty, "annotation with hidden component disappears during isolation");
        Call(window, "RestoreVisibility_Click", window, new RoutedEventArgs());
        Check(!visual.Drawing.Bounds.IsEmpty && pins.Count == 1, "restoring visibility restores pin placement");
        modes.SelectedIndex = 4;
        Find<ComboBox>(window, "MeasureBoundsScope").SelectedIndex = 2;
        Call(window, "MeasureBounds_Click", window, new RoutedEventArgs());
        Check(result.Text.Contains("X 10000"), "visible scope covers both original components");
        Call(window, "IsolateSelected_Click", window, new RoutedEventArgs());
        Check(result.Text.Contains("X 4000"), "visible scope updates after isolation");
        Call(window, "RestoreVisibility_Click", window, new RoutedEventArgs());
        modes.SelectedIndex = 0;
        var pinnedRow = (StackPanel)((Border)Find<StackPanel>(window, "MeasurePinnedList").Children[0]).Child;
        var toggle = (CheckBox)((WrapPanel)pinnedRow.Children[3]).Children[0];
        toggle.IsChecked = false;
        toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        Check(visual.Drawing.Bounds.IsEmpty, "pinned annotation visibility toggle");
        toggle.IsChecked = true;
        toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        Call(window, "FitToView");
        var camera = (ProjectionCamera)view.Camera;
        var look = camera.LookDirection;
        Find<CheckBox>(window, "SmoothNavigation").IsChecked = false;
        Drag(window, surface, MouseButton.Left, 38, 20);
        Check(camera.LookDirection != look && Field<object>(window, "currentMeasurement") == null, "drag orbits without a measurement pick");

        SetView(window, "Front");
        Call(window, "Projection_Click", window, new RoutedEventArgs());
        Call(window, "FitToView");
        var shownPoint = (Point3D)MemberCall(picks[0], "Position", true);
        foreach (int mode in new int[] { 0, 1, 2, 3, 4, 5 })
        {
            Find<ComboBox>(window, "RenderMode").SelectedIndex = mode;
            var picked = Call(window, "FindMeasurePick", ProjectWorld(view, shownPoint));
            Check(picked != null && Member(picked, "Part") == firstPart, "orthographic surface pick while exploded in render mode " + mode);
        }
        Call(window, "Projection_Click", window, new RoutedEventArgs());

        Call(window, "LoadModel", "folded-ascii.stl");
        Check(!units.IsEnabled && units.SelectedIndex == 0 && Field<double>(window, "measureSourceScale") == 0, "unknown STL source stays in model units");
        source.SelectedIndex = 4;
        Check(units.IsEnabled && units.SelectedIndex == 1, "explicit inch source defaults to millimetres");
        CheckNear(Field<double>(window, "measureSourceScale"), .0254, 1e-12, "exact inch scale");
        source.SelectedIndex = 6;
        Find<TextBox>(window, "MeasureCustomScale").Text = .1.ToString(CultureInfo.CurrentCulture);
        CheckNear(Field<double>(window, "measureSourceScale"), .1, 1e-12, "custom scale calibration");
        Find<TextBox>(window, "MeasureCustomScale").Text = "-1";
        Check(!units.IsEnabled && units.SelectedIndex == 0, "invalid calibration falls back to model units");
        Call(window, "LoadModel", "centimetres-z-up.dae");
        CheckNear(Field<double>(window, "measureSourceScale"), 1, 1e-12, "Assimp COLLADA conversion is not applied twice");
        Call(window, "LoadModel", "panel.fbx");
        CheckNear(Field<double>(window, "measureSourceScale"), .01, 1e-12, "Assimp FBX metadata maps world units to metres");
        CheckDenseMeshMeasurement(window, view);
        Call(window, "Measure_Click", window, new RoutedEventArgs());
        Find<CheckBox>(window, "SmoothNavigation").IsChecked = true;
        window.UpdateLayout();
        Console.WriteLine("PASS mesh measurement picks, snapping, planar regions, 45/90 degree angles, bounds, units, pins, visibility, exploded references and navigation.");
    }

    static void CheckDenseMeshMeasurement(MainWindow window, Viewport3D view)
    {
        Find<ComboBox>(window, "RenderMode").SelectedIndex = 2;
        Call(window, "LoadModel", "dense-planar.stl");
        Find<ComboBox>(window, "MeasureMode").SelectedIndex = 2;
        SetView(window, "Front");
        var point = ProjectWorld(view, new Point3D(44.4, 45.2, 0));
        var stopwatch = Stopwatch.StartNew();
        Check(Call(window, "FindMeasurePick", point) == null && Field<object>(window, "featureRequest") != null,
            "dense mesh topology is prepared off the input path");
        double dispatch = stopwatch.Elapsed.TotalMilliseconds;
        while (Field<object>(window, "featureRequest") != null && stopwatch.Elapsed.TotalSeconds < 6)
            Pump(10);
        double cold = stopwatch.Elapsed.TotalMilliseconds;
        var facePick = Call(window, "FindMeasurePick", point);
        Check(facePick != null && ((IList)Member(Member(facePick, "Face"), "Triangles")).Count == 16200,
            "dense coplanar mesh uses the complete cached region");
        stopwatch.Reset(); stopwatch.Start();
        for (int i = 0; i < 40; i++)
            Call(window, "UpdateMeasureHover", point);
        stopwatch.Stop();
        Console.WriteLine("Dense STL (16,200 triangles): {0:F2} ms cold input, {1:F0} ms background preparation, {2:F2} ms mean warm hover",
            dispatch, cold, stopwatch.Elapsed.TotalMilliseconds / 40);

        Call(window, "LoadModel", "dense-planar.stl");
        SetView(window, "Front");
        Call(window, "FindMeasurePick", ProjectWorld(view, new Point3D(44.4, 45.2, 0)));
        Check(Field<object>(window, "featureRequest") != null, "large mesh request is pending before replacement");
        Call(window, "LoadModel", "measurement-panel.glb");
        Pump(40);
        Check(Field<object>(window, "featureRequest") == null && Field<object>(window, "currentMeasurement") == null,
            "replacement cancels pending preparation and leaves no stale measurement");
    }

    static Point3D MemberPoint(double x, double y, double z)
    {
        return new Point3D((float)x, (float)y, (float)z);
    }

    static object Member(object value, string name)
    {
        Check(value != null, "expected an instance when reading " + name);
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var property = value.GetType().GetProperty(name, flags);
        return property != null ? property.GetValue(value, null) : value.GetType().GetField(name, flags).GetValue(value);
    }

    static object MemberCall(object value, string method, params object[] args)
    {
        return value.GetType().GetMethod(method).Invoke(value, args);
    }

    static void CheckNear(double actual, double expected, double tolerance, string message)
    {
        Check(Math.Abs(actual - expected) <= tolerance, message + " (expected " + expected + ", got " + actual + ")");
    }

    static void SetView(MainWindow window, string name)
    {
        Call(window, "StandardView_Click", new MenuItem { Tag = name }, new RoutedEventArgs());
    }

    static Point ProjectWorld(Viewport3D view, Point3D point)
    {
        var camera = (ProjectionCamera)view.Camera;
        var forward = camera.LookDirection;
        forward.Normalize();
        var right = Vector3D.CrossProduct(forward, camera.UpDirection);
        right.Normalize();
        var relative = point - camera.Position;
        var ortho = camera as OrthographicCamera;
        double scale = ortho != null ? view.ActualWidth / ortho.Width : view.ActualWidth /
            (2 * Vector3D.DotProduct(relative, forward) * Math.Tan(((PerspectiveCamera)camera).FieldOfView * Math.PI / 360));
        return new Point(view.ActualWidth / 2 + scale * Vector3D.DotProduct(relative, right),
            view.ActualHeight / 2 - scale * Vector3D.DotProduct(relative, camera.UpDirection));
    }

    static void MeasureWorld(MainWindow window, Viewport3D view, Point3D point)
    {
        Call(window, "MeasureAt", ProjectWorld(view, point));
    }

    static void CaptureCabinetMeasurements(MainWindow window, string folder, string cabinet)
    {
        Call(window, "LoadModel", cabinet);
        Find<ComboBox>(window, "RenderMode").SelectedIndex = 1;
        Call(window, "Measure_Click", window, new RoutedEventArgs());
        var view = Find<Viewport3D>(window, "Viewport");
        var modes = Find<ComboBox>(window, "MeasureMode");
        var snap = Find<ComboBox>(window, "MeasureSnap");
        var angle = Find<ComboBox>(window, "MeasureAngle");
        var parts = (IList)Member(Field<object>(window, "scene"), "Parts");
        var front = FindCabinetPart(parts, "[RDR]", parts[parts.Count - 1]);
        var panel = FindCabinetPart(parts, "[TLE]", parts[0]);
        var door = (Rect3D)Member(front, "Bounds");
        var side = (Rect3D)Member(panel, "Bounds");
        window.Width = 1370; window.Height = 940;
        window.UpdateLayout();
        SetView(window, "Front");
        modes.SelectedIndex = 0;
        snap.SelectedIndex = 1;
        double inset = Math.Min(door.SizeX, door.SizeY) * 0.004;
        var leftBottom = new Point3D(door.X + inset, door.Y + inset, door.Z + door.SizeZ);
        var rightBottom = new Point3D(door.X + door.SizeX - inset, door.Y + inset, leftBottom.Z);
        var rightTop = new Point3D(rightBottom.X, door.Y + door.SizeY - inset, leftBottom.Z);
        var leftTop = new Point3D(leftBottom.X, rightTop.Y, leftBottom.Z);
        MeasureWorld(window, view, leftBottom);
        MeasureWorld(window, view, rightTop);
        CheckMeasurementComplete(window, "cabinet point-to-point capture");
        SetView(window, "Iso");
        Capture(window, folder, "Measurement-01-Point-to-Point", null);
        Call(window, "MeasurePin_Click", window, new RoutedEventArgs());

        modes.SelectedIndex = 1;
        SetView(window, "Front");
        var topMiddle = leftTop + (rightTop - leftTop) / 2;
        MeasureWorld(window, view, topMiddle);
        CheckMeasurementComplete(window, "cabinet feature edge capture");
        SetPinnedShown(window, 0, false);
        SetView(window, "Iso");
        Capture(window, folder, "Measurement-03-Edge-Length", null);
        Call(window, "MeasurePin_Click", window, new RoutedEventArgs());

        modes.SelectedIndex = 3;
        angle.SelectedIndex = 0;
        SetView(window, "Front");
        MeasureWorld(window, view, leftBottom);
        MeasureWorld(window, view, rightBottom);
        MeasureWorld(window, view, rightTop);
        CheckMeasurementComplete(window, "cabinet angle capture");
        SetView(window, "Iso");
        SetPinnedShown(window, 1, false);
        Call(window, "DrawMeasurements");
        Capture(window, folder, "Measurement-04-Angle", null);
        Call(window, "MeasurePin_Click", window, new RoutedEventArgs());
        SetPinnedShown(window, 0, true);
        SetPinnedShown(window, 1, true);
        Call(window, "DrawMeasurements");
        Capture(window, folder, "Measurement-07-Pinned", null);
        Call(window, "MeasureClearAll_Click", window, new RoutedEventArgs());

        modes.SelectedIndex = 4;
        Find<ComboBox>(window, "MeasureBoundsScope").SelectedIndex = 0;
        Find<ComboBox>(window, "MeasureBoundsAxes").SelectedIndex = 0;
        Call(window, "MeasureBounds_Click", window, new RoutedEventArgs());
        Capture(window, folder, "Measurement-05-Overall-Bounds", null);

        modes.SelectedIndex = 2;
        Call(window, "SetSelection", Member(panel, "Parent"), false, true);
        Call(window, "IsolateSelected_Click", window, new RoutedEventArgs());
        Call(window, "SetSelection", null, false, true);
        SetView(window, "Left");
        double y = side.Y + side.SizeY * .46;
        double z = side.Z + side.SizeZ * .84;
        MeasureWorld(window, view, new Point3D(side.X, y, z));
        SetView(window, "Right");
        MeasureWorld(window, view, new Point3D(side.X + side.SizeX, y + side.SizeY * .02, z));
        CheckMeasurementComplete(window, "cabinet panel thickness capture");
        CheckNear((double)Member(Field<object>(window, "currentMeasurement"), "Value"), side.SizeX, 0.00001,
            "cabinet panel separation matches the imported thickness");
        SetView(window, "Iso");
        Capture(window, folder, "Measurement-02-Panel-Thickness", null);
        Call(window, "RestoreVisibility_Click", window, new RoutedEventArgs());
        Call(window, "SetSelection", null, false, false);
        modes.SelectedIndex = 0;

        Find<CheckBox>(window, "ExplosionAnimation").IsChecked = false;
        Find<CheckBox>(window, "ExplosionEnabled").IsChecked = true;
        Find<Slider>(window, "ExplosionAmount").Value = 78;
        SetView(window, "Iso");
        snap.SelectedIndex = 5;
        var first = VisibleCabinetPoint(window, view, front);
        MeasureWorld(window, view, first);
        var top = FindCabinetPart(parts, "[TTP]", parts[parts.Count / 2]);
        var second = VisibleCabinetPoint(window, view, top);
        MeasureWorld(window, view, second);
        CheckMeasurementComplete(window, "exploded cabinet measurement capture");
        Capture(window, folder, "Measurement-06-Exploded-Cabinet", null);

        snap.SelectedIndex = 0;
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 120; i++)
            Call(window, "UpdateMeasureHover", ProjectWorld(view, i % 2 == 0 ? first : second));
        timer.Stop();
        Console.WriteLine("Cabinet measurement hover: {0:F2} ms mean for warm native picks, snapping and annotation updates",
            timer.Elapsed.TotalMilliseconds / 120);
        Call(window, "Measure_Click", window, new RoutedEventArgs());
    }

    static void CheckAdditionalCabinetMeasurements(MainWindow window)
    {
        Call(window, "Measure_Click", window, new RoutedEventArgs());
        window.UpdateLayout();
        Find<ComboBox>(window, "MeasureMode").SelectedIndex = 4;
        Find<ComboBox>(window, "MeasureBoundsScope").SelectedIndex = 0;
        Find<ComboBox>(window, "MeasureBoundsAxes").SelectedIndex = 0;
        Call(window, "MeasureBounds_Click", window, new RoutedEventArgs());
        var result = Find<TextBlock>(window, "MeasureResult").Text;
        Check(result.Contains("World AABB") && result.Contains(" mm") && result.Contains("Original assembly"),
            "additional cabinet has measured world dimensions in mm");
        Call(window, "Measure_Click", window, new RoutedEventArgs());
    }

    static void SetPinnedShown(MainWindow window, int index, bool visible)
    {
        var row = (StackPanel)((Border)Find<StackPanel>(window, "MeasurePinnedList").Children[index]).Child;
        var checkbox = (CheckBox)((WrapPanel)row.Children[3]).Children[0];
        checkbox.IsChecked = visible;
        checkbox.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }

    static object FindCabinetPart(IList parts, string name, object fallback)
    {
        foreach (var part in parts)
            if (((string)Member(Member(part, "Parent"), "Name")).EndsWith(name, StringComparison.Ordinal))
                return part;
        return fallback;
    }

    static Point3D VisibleCabinetPoint(MainWindow window, Viewport3D view, object part)
    {
        var mesh = (MeshGeometry3D)Member(Member(part, "Mesh"), "Geometry");
        var transform = (Matrix3D)Member(part, "World");
        var offset = (Vector3D)Member(Member(part, "Component"), "Offset");
        transform.Translate(offset);
        double best = double.PositiveInfinity;
        Point3D answer = new Point3D();
        var bounds = (Rect3D)Member(part, "Bounds");
        var centre = bounds.Location + new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ) / 2 + offset;
        for (int i = 0; i < mesh.TriangleIndices.Count; i += 3)
        {
            var a = mesh.Positions[mesh.TriangleIndices[i]];
            var b = mesh.Positions[mesh.TriangleIndices[i + 1]];
            var c = mesh.Positions[mesh.TriangleIndices[i + 2]];
            var point = transform.Transform(a + ((b - a) + (c - a)) / 3);
            var pick = Call(window, "FindMeasurePick", ProjectWorld(view, point));
            if (pick == null || Member(pick, "Part") != part)
                continue;
            var distance = (point - centre).LengthSquared;
            if (distance < best)
            {
                best = distance;
                answer = point;
            }
        }
        Check(!double.IsPositiveInfinity(best), "cabinet component exposes a visible face");
        return answer;
    }

    static void CheckMeasurementComplete(MainWindow window, string label)
    {
        var active = Field<object>(window, "currentMeasurement");
        Check(active != null && (bool)Member(active, "Complete"), label);
    }
}
