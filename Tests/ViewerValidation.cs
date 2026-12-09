using System;
using System.Collections;
using System.Diagnostics;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using ModelViewer;

partial class ViewerValidation
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Console.WriteLine("CLR " + Environment.Version + ", " + (IntPtr.Size * 8) +
                "-bit, WPF " + typeof(Window).Assembly.GetName().Version);
            var window = new MainWindow();
            Check(typeof(MainWindow).Namespace == "ModelViewer" &&
                typeof(MainWindow).Assembly.GetName().Name == "3dModelViewer", "personal assembly identity");
            Check(window.Icon != null, "embedded application icon");
            var resources = new System.Resources.ResourceManager("ModelViewer.Properties.Resources", typeof(MainWindow).Assembly);
            Check(resources.GetResourceSet(System.Globalization.CultureInfo.InvariantCulture, true, false) != null,
                "renamed manifest resources");
            var about = new AboutWindow();
            Check(about.Icon != null && ((TextBlock)about.FindName("VersionText")).Text == "Version " +
                ((AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(MainWindow).Assembly,
                    typeof(AssemblyInformationalVersionAttribute))).InformationalVersion, "About resources and version");
            about.Close();
            Console.WriteLine("PASS personal assembly identity, manifest resources, application icon and About.");
            if (args.Length == 1 && args[0] == "--missing-native")
            {
                Assimp.Unmanaged.AssimpLibrary.Instance.Resolver.SetOverrideLibraryName("assimp-intentionally-missing.dll");
                ExpectImportFailure(window, "mixed.glb", "native Assimp");
                return 0;
            }

            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Left = -10000;
            window.Top = -10000;
            window.Width = 1180;
            window.Height = 895;
            window.Show();

            window.UpdateLayout();
            Call(window, "LoadModel", "mixed.glb");
            var model = (ModelVisual3D)window.FindName("CurrentModel");
            var modes = Find<ComboBox>(window, "RenderMode");
            Check(modes.SelectedIndex == 0, "new windows open in X-Ray");
            modes.SelectedIndex = 2;
            var group = (Model3DGroup)model.Content;
            var view = (Viewport3D)window.FindName("Viewport");
            var surface = (Border)window.FindName("ViewportSurface");
            var camera = (PerspectiveCamera)view.Camera;
            Check(group.Bounds.SizeX == 4, "non-triangle vertices must not inflate model bounds");
            bool imported = false, generated = false;
            int triangles = 0;
            foreach (GeometryModel3D child in group.Children)
            {
                var mesh = (MeshGeometry3D)child.Geometry;
                triangles += mesh.TriangleIndices.Count / 3;
                Check(mesh.Normals.Count == mesh.Positions.Count, "normal count");
                foreach (var normal in mesh.Normals)
                {
                    imported |= (normal - new Vector3D(0, .6, .8)).Length < 1e-5;
                    generated |= (normal - new Vector3D(1, 0, 0)).Length < 1e-5;
                }
            }
            Check(triangles == 4 && imported && generated, "triangles and imported/generated normals");
            CheckFit(camera, view, group.Bounds);
            var menu = (Menu)((Border)((DockPanel)window.Content).Children[0]).Child;
            var viewMenu = (MenuItem)menu.Items[1];
            foreach (var item in viewMenu.Items)
            {
                var action = item as MenuItem;
                if (action == null || action.Tag == null)
                    continue;
                action.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                CheckFit(camera, view, group.Bounds);
                var back = -camera.LookDirection;
                back.Normalize();
                switch (action.Tag as string)
                {
                    case "Front": Check((back - new Vector3D(0, 0, 1)).Length < 1e-8, "front"); break;
                    case "Back": Check((back - new Vector3D(0, 0, -1)).Length < 1e-8, "back"); break;
                    case "Left": Check((back - new Vector3D(-1, 0, 0)).Length < 1e-8, "left"); break;
                    case "Right": Check((back - new Vector3D(1, 0, 0)).Length < 1e-8, "right"); break;
                    case "Top": Check((back - new Vector3D(0, 1, 0)).Length < 1e-8, "top"); break;
                }
            }
            window.Width = 1500; window.Height = 400;

            window.UpdateLayout();
            CheckFit(camera, view, group.Bounds);

            Find<CheckBox>(window, "SmoothNavigation").IsChecked = false;
            var beforeOrbit = camera.LookDirection;
            var beforeOrbitTarget = camera.Position + beforeOrbit;
            Drag(window, surface, MouseButton.Left, 80, 30);
            Check(camera.LookDirection != beforeOrbit &&
                ((camera.Position + camera.LookDirection) - beforeOrbitTarget).Length < 1e-8,
                "orbit rotates around the target");
            Drag(window, surface, MouseButton.Left, 0, 2000);
            Check(Math.Abs(camera.LookDirection.Y / camera.LookDirection.Length) < 1, "orbit pitch limit");
            var beforePan = camera.Position;
            var beforePanLook = camera.LookDirection;
            Drag(window, surface, MouseButton.Right, -50, 20);
            Check(camera.Position != beforePan && camera.LookDirection == beforePanLook, "pan translation");
            double oldDistance = camera.LookDirection.Length;
            Wheel(surface, 120);
            Check(camera.LookDirection.Length < oldDistance, "wheel zoom in");
            Wheel(surface, -120);
            Check(Math.Abs(camera.LookDirection.Length - oldDistance) < 1e-8, "wheel zoom out");
            Wheel(surface, 120000);
            Check(camera.LookDirection.Length > 0, "minimum zoom");
            Wheel(surface, -120000);
            Check(camera.LookDirection.Length < 10000, "maximum zoom");

            Call(window, "ResetView");
            window.Width = 1180;
            window.Height = 895;
            window.UpdateLayout();
            CheckRendering(view);
            CheckInvalidGeometry();

            group = (Model3DGroup)model.Content;
            var savedPosition = camera.Position;
            ExpectImportFailure(window, "lines.glb", "no valid triangles");
            ExpectImportFailure(window, "broken.glb", "could not read this model");
            Check(object.ReferenceEquals(group, model.Content) && camera.Position == savedPosition,
                "failed imports preserve geometry and camera");
            Console.WriteLine("PASS import, normals, bounds, aspect fit, standard views, immediate input and failed-import preservation.");
            CheckEdges();
            CheckPresets(window, view);
            if (args.Length == 1 && args[0] == "--smoke")
            {
                CheckSharedInstances(window);
                CheckModelFormats(window, view, surface);
                var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(window);
                Check(image.PixelWidth > 0 && image.PixelHeight > 0, "WPF render target");
                window.Close();
                Console.WriteLine("PASS .NET 10 x64 import/render smoke checks (animation and measurement suites not run).");
                return 0;
            }
            CheckSmoothNavigation(window, view, surface);
            CheckSharedInstances(window);
            CheckModelFormats(window, view, surface);
            CheckExplosion(window, view, surface);
            CheckMeasurements(window, view, surface);
            if (args.Length >= 2)
                CaptureCabinets(window, args);
            Call(window, "LoadModel", "instance.glb");
            Find<CheckBox>(window, "ExplosionEnabled").IsChecked = true;
            Wheel(surface, 120);
            Check(Field<bool>(window, "cameraAnimating") && Field<bool>(window, "explosionAnimating"),
                "both animations running before close");
            window.Close();
            Check(!Field<bool>(window, "cameraAnimating") && !Field<bool>(window, "explosionAnimating") &&
                !Field<Stopwatch>(window, "frameClock").IsRunning, "window close unsubscribes both animations");
            Pump(60);
            Console.WriteLine("PASS camera event cleanup.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            return 1;
        }
    }

    static T Find<T>(MainWindow window, string name)
    {
        return (T)window.FindName(name);
    }

    static T Field<T>(MainWindow window, string name)
    {
        return (T)typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
    }

    static Model3DGroup Group(MainWindow window, string name)
    {
        return (Model3DGroup)Find<ModelVisual3D>(window, name).Content;
    }

    static void CheckEdges()
    {
        foreach (double scale in new double[] { 0.001, 1, 10000 })
        {
            var a = new Point3D(0, 0, 0);
            var b = new Point3D(scale, 0, 0);
            var c = new Point3D(scale, scale, 0);
            var d = new Point3D(0, scale, 0);
            var da = new Point3D(scale * 0.0000003, 0, 0);
            var dc = new Point3D(scale * (1 - 0.0000003), scale, 0);
            var panel = Mesh(a, b, c, da, d, dc); // The second triangle has reversed winding.
            Check(EdgeCount(panel, true, 0) == 4, "near-duplicate positions with reversed winding");
            Check(EdgeCount(panel, false, 12) == 6, "raw triangle edges preserve distinct positions");
            Check(EdgeCount(Mesh(a, b, c, a, c, d), false, 12) == 5, "raw triangle diagonal");
            Check(EdgeCount(Mesh(a, b, c, a, c, new Point3D(0, 0, scale)), true, 12) == 5, "hard edge retained");
            Check(EdgeCount(Mesh(a, b, c, a, c, new Point3D(0, scale, scale * 0.1)), true, 2) == 5 &&
                EdgeCount(Mesh(a, b, c, a, c, new Point3D(0, scale, scale * 0.1)), true, 12) == 4,
                "adjustable angle threshold");
            Check(EdgeCount(Mesh(a, b, c, a, c, d, a, da, c), true, 12) == 4, "weld-degenerate triangles ignored");
            Check(EdgeCount(Mesh(a, b, c, a, c, d, a, c, new Point3D(0, 0, scale)), true, 12) == 7,
                "non-manifold junction retained");
            Check(EdgeCount(Mesh(a, b, c), true, 12) + EdgeCount(Mesh(a, c, d), true, 12) == 6,
                "coincident boundaries on separate meshes are retained");
            Check(EdgeCount(Mesh(a, b, c, a, c, new Point3D(scale * 0.95, scale * 0.1, 0)), true, 12) == 5,
                "same-side coplanar overlapping faces preserve shared seam");
        }
        Console.WriteLine("PASS spatial welding, reversed winding, coplanar, hard, non-manifold, degenerate and separate edges.");
    }

    static object Mesh(params Point3D[] points)
    {
        var geometry = new MeshGeometry3D();
        foreach (var point in points)
        {
            geometry.TriangleIndices.Add(geometry.Positions.Count);
            geometry.Positions.Add(point);
        }
        geometry.Freeze();
        var type = typeof(MainWindow).Assembly.GetType("ModelViewer.SceneMesh");
        return Activator.CreateInstance(type, "test", null, geometry);
    }

    static MeshGeometry3D EdgeMesh(object mesh, bool features, double angle, double thickness)
    {
        var type = typeof(MainWindow).Assembly.GetType("ModelViewer.EdgeGeometry");
        return (MeshGeometry3D)type.GetMethod("Get").Invoke(null, new object[] { mesh, features, angle, thickness });
    }

    static int EdgeCount(object mesh, bool features, double angle)
    {
        return EdgeMesh(mesh, features, angle, 1).TriangleIndices.Count / 18;
    }

    static void CheckPresets(MainWindow window, Viewport3D view)
    {
        var modes = Find<ComboBox>(window, "RenderMode");
        var original = Field<object>(window, "scene");
        for (int i = 0; i < 6; i++)
        {
            modes.SelectedIndex = i;
            Check(Group(window, "CurrentModel").Children.Count == (i >= 1 && i <= 3 ? 2 : 0), "preset opaque surfaces " + i);
            Check(Group(window, "EdgeVisual").Children.Count == (i == 0 || i == 1 || i >= 4 ? 2 : 0), "preset edge overlay " + i);
            Check(Group(window, "TransparentVisual").Children.Count == (i == 0 ? 2 : 0), "preset transparent surfaces " + i);
        }

        modes.SelectedIndex = 4;
        var features = (MeshGeometry3D)((GeometryModel3D)Group(window, "EdgeVisual").Children[0]).Geometry;
        modes.SelectedIndex = 5;
        var raw = (MeshGeometry3D)((GeometryModel3D)Group(window, "EdgeVisual").Children[0]).Geometry;
        Check(raw.TriangleIndices.Count > features.TriangleIndices.Count, "feature and mesh wireframes differ");

        modes.SelectedIndex = 0;
        Call(window, "ResetView");
        var transparent = Group(window, "TransparentVisual");
        var first = (GeometryModel3D)transparent.Children[0];
        var second = (GeometryModel3D)transparent.Children[1];
        Check(first.BackMaterial == null && ((SolidColorBrush)((DiffuseMaterial)first.Material).Brush).Color.A == 38,
            "X-Ray uses 15 percent front-face alpha");
        Call(window, "StandardView_Click", new MenuItem { Tag = "Left" }, new RoutedEventArgs());
        Check(transparent.Children[0] == second, "transparent objects reorder with camera depth");
        Call(window, "ResetView");
        Find<Slider>(window, "SurfaceOpacity").Value = 40;
        Find<Slider>(window, "EdgeOpacity").Value = 75;
        Find<CheckBox>(window, "BackfacesToggle").IsChecked = true;
        Find<TextBox>(window, "EdgeColour").Text = "#485869";
        Find<TextBox>(window, "ModelColour").Text = "#AABBCC";
        Find<TextBox>(window, "BackgroundColour").Text = "#ECE8E3";
        Check(modes.SelectedIndex == 6 && Group(window, "EdgeVisual").Children.Count == 0 &&
            Group(window, "TransparentVisual").Children.Count == 4, "independent alpha, colour and backface settings");
        var edited = ((SolidColorBrush)((DiffuseMaterial)first.Material).Brush).Color;
        Check(first.BackMaterial == first.Material && edited.A == 102 && edited.R == 0xAA &&
            edited.G == 0xBB && edited.B == 0xCC, "edited surface material " + edited);
        Check(object.ReferenceEquals(original, Field<object>(window, "scene")) &&
            object.ReferenceEquals(first, Group(window, "TransparentVisual").Children[0]), "changes reuse scene and surfaces");

        Call(window, "ResetRendering_Click", window, new RoutedEventArgs());
        Call(window, "Theme_Click", window, new RoutedEventArgs());
        Check(Find<TextBox>(window, "BackgroundColour").Text == "#171D25" && modes.SelectedIndex == 0,
            "dark theme keeps the X-Ray preset and its theme background");
        Call(window, "Theme_Click", window, new RoutedEventArgs());
        Check(Find<TextBox>(window, "BackgroundColour").Text == "#ECEFF1", "light theme restores its background");
        var points = new Point[] { new Point(view.ActualWidth / 2, view.ActualHeight / 2),
            new Point(view.ActualWidth * 0.45, view.ActualHeight / 2) };
        object selected = null;
        var selection = Field<IEnumerable>(window, "selection");
        foreach (var point in points)
        {
            Call(window, "SelectAt", point);
            foreach (object part in selection)
                selected = part;
            if (selected != null)
                break;
        }
        Check(selected != null, "X-Ray viewport picking");
        Call(window, "HideSelected_Click", window, new RoutedEventArgs());
        Check(Group(window, "TransparentVisual").Children.Count == 1, "hidden part removed from X-Ray");
        Call(window, "ShowAll_Click", window, new RoutedEventArgs());
        Check(Group(window, "TransparentVisual").Children.Count == 2, "show all restores X-Ray geometry");
        Call(window, "IsolateSelected_Click", window, new RoutedEventArgs());
        Check(Group(window, "TransparentVisual").Children.Count == 1, "isolation works in X-Ray");
        Call(window, "RestoreVisibility_Click", window, new RoutedEventArgs());
        Check(Group(window, "TransparentVisual").Children.Count == 2, "restored isolation");
        foreach (int wire in new int[] { 4, 5 })
        {
            modes.SelectedIndex = wire;
            Call(window, "SelectAt", points[0]);
            Check(selection.GetEnumerator().MoveNext(), "wireframe picking uses surface geometry");
        }
        Call(window, "ResetRendering_Click", window, new RoutedEventArgs());
        Console.WriteLine("PASS all six presets, transparency ordering, settings, reuse, picking, hiding and isolation.");
    }

    static void CheckSmoothNavigation(MainWindow window, Viewport3D view, Border surface)
    {
        Call(window, "ResetNavigation_Click", window, new RoutedEventArgs());
        Call(window, "ResetView");
        var perspective = (PerspectiveCamera)view.Camera;
        var pivot = perspective.Position + perspective.LookDirection;
        var look = perspective.LookDirection;
        Drag(window, surface, MouseButton.Left, 90, 20);
        Check(perspective.LookDirection == look && Field<bool>(window, "cameraAnimating"), "orbit queues a target");
        Call(window, "AdvanceCamera", 0.025);
        var partial = perspective.LookDirection;
        Check(partial != look && (perspective.Position + perspective.LookDirection - pivot).Length < 1e-8, "smoothed orbit pivot");
        Pump(700);
        Check(!Field<bool>(window, "cameraAnimating") && perspective.LookDirection != partial, "camera settles and unsubscribes");
        Drag(window, surface, MouseButton.Right, 35, -10);
        Call(window, "AdvanceCamera", 0.05);
        Check((perspective.Position + perspective.LookDirection - pivot).Length > 1e-4, "smooth pan");
        var distance = perspective.LookDirection.Length;
        Wheel(surface, 120);
        Check(perspective.LookDirection.Length == distance, "zoom queues a target");
        Call(window, "AdvanceCamera", 0.05);
        Check(perspective.LookDirection.Length < distance, "smooth zoom");

        var beforeProjection = perspective.Position + perspective.LookDirection;
        double expectedWidth = 2 * perspective.LookDirection.Length * Math.Tan(perspective.FieldOfView * Math.PI / 360);
        Call(window, "Projection_Click", window, new RoutedEventArgs());
        var ortho = (OrthographicCamera)view.Camera;
        Check((ortho.Position + ortho.LookDirection - beforeProjection).Length < 1e-8 &&
            Math.Abs(ortho.Width - expectedWidth) < 1e-8, "projection toggle preserves current pivot and scale");
        Call(window, "AdvanceCamera", 0.05);
        Check(ortho.Width < expectedWidth, "pending zoom carries into orthographic mode");
        Call(window, "FitToView");
        Check(!Field<bool>(window, "cameraAnimating"), "Fit cancels pending smoothing");
        Wheel(surface, -120);
        Call(window, "ResetView");
        Check(!Field<bool>(window, "cameraAnimating"), "Reset cancels pending smoothing");

        Find<CheckBox>(window, "SmoothPresetViews").IsChecked = true;
        Call(window, "StandardView_Click", new MenuItem { Tag = "Top" }, new RoutedEventArgs());
        Check(Field<bool>(window, "cameraAnimating"), "standard views optionally animate");
        Find<CheckBox>(window, "SmoothNavigation").IsChecked = false;
        Check(!Field<bool>(window, "cameraAnimating") && Math.Abs(ortho.LookDirection.Y / ortho.LookDirection.Length + 1) < 1e-8,
            "disabling smoothing commits the pending target immediately");
        Call(window, "ResetNavigation_Click", window, new RoutedEventArgs());
        Wheel(surface, -120);
        Call(window, "LoadModel", "mixed.glb");
        Check(!Field<bool>(window, "cameraAnimating") && ((IEnumerable)Field<object>(window, "selection")).GetEnumerator().MoveNext() == false,
            "loading replacement resets camera motion and selection");
        Call(window, "Projection_Click", window, new RoutedEventArgs());
        CheckInertia(window, view, surface);
        Console.WriteLine("PASS smooth orbit, pan, zoom, settling, projection, standard views, fit/reset and replacement.");
    }

    static void CheckInertia(MainWindow window, Viewport3D view, Border surface)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(MainWindow);
        Find<CheckBox>(window, "NavigationInertia").IsChecked = true;
        type.GetField("dragButton", flags).SetValue(window, MouseButton.Left);
        type.GetField("dragged", flags).SetValue(window, true);
        type.GetField("lastDrag", flags).SetValue(window, Stopwatch.GetTimestamp());
        type.GetField("dragVelocity", flags).SetValue(window, new Vector(500, 0));
        var camera = (ProjectionCamera)view.Camera;
        var look = camera.LookDirection;
        surface.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            { RoutedEvent = Mouse.MouseUpEvent });
        surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.LostMouseCaptureEvent });
        Check(Field<Vector>(window, "coastVelocity").Length > 0, "recent drag starts optional inertia");
        Call(window, "AdvanceCamera", 0.05);
        Check(camera.LookDirection != look && Field<Vector>(window, "coastVelocity").Length < 500,
            "inertia moves the camera and decays with time");
        Call(window, "ResetView");
        Call(window, "ResetNavigation_Click", window, new RoutedEventArgs());
    }

    static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    static void CheckSharedInstances(MainWindow window)
    {
        Call(window, "LoadModel", "instance.glb");
        var surfaces = Group(window, "TransparentVisual").Children;
        var edges = Group(window, "EdgeVisual").Children;
        Check(surfaces.Count == 4 && edges.Count == 4, "both mesh instances render");
        for (int i = 0; i < 2; i++)
        {
            var first = (GeometryModel3D)edges[i];
            var second = (GeometryModel3D)edges[i + 2];
            Check(first.Geometry == second.Geometry && first.Transform.Value != second.Transform.Value,
                "instances share feature geometry and retain separate transforms");
        }
        Console.WriteLine("PASS shared geometry and separate mesh instance transforms.");
    }

    static void CheckModelFormats(MainWindow window, Viewport3D view, Border surface)
    {
        Check(window.Title == "3D Model Viewer", "general-purpose viewer title");
        var filter = (string)typeof(MainWindow).GetMethod("GetModelFileFilter", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, null);
        string[] filters = filter.Split('|');
        string[] all = filters[1].Split(';');
        Check(filters[0] == "All Supported Models" && filters.Length % 2 == 0 && filters.Length >= 20,
            "grouped model dialog filters");
        foreach (string extension in new string[] { "glb", "gltf", "stl", "obj", "fbx", "dae", "ply", "3ds", "off", "mesh.xml" })
            Check(Array.IndexOf(all, "*." + extension) >= 0, "native extension in All Supported Models: " + extension);
        Check(Array.IndexOf(all, "*.stp") < 0 && Array.IndexOf(all, "*.iges") < 0, "CAD exclusions in dialog");
        Console.WriteLine("Assimp " + Assimp.Unmanaged.AssimpLibrary.Instance.GetVersion() +
            " viewer extensions (" + all.Length + "): " + filters[1]);

        var modes = Find<ComboBox>(window, "RenderMode");
        var tree = Find<TreeView>(window, "SceneTree");
        var info = Find<TextBlock>(window, "ObjectInfo");
        var camera = (PerspectiveCamera)view.Camera;
        foreach (string file in new string[] { "sidecars/external.gltf", "sidecars/external.obj", "folded-ascii.stl",
            "folded-binary.STL", "centimetres-z-up.dae", "panel.ply", "panel.3ds", "panel.fbx", "panel.off" })
        {
            modes.SelectedIndex = 2;
            Call(window, "LoadModel", file);
            var shaded = Group(window, "CurrentModel");
            var bounds = shaded.Bounds;
            int count = 0;
            foreach (GeometryModel3D part in shaded.Children)
                count += ((MeshGeometry3D)part.Geometry).TriangleIndices.Count / 3;
            string extension = Path.GetExtension(file).ToLowerInvariant();
            int expected = extension == ".stl" ? 4 : extension == ".gltf" ? 8 : 2;
            Check(count == expected && !bounds.IsEmpty, file + " shaded triangles and bounds");
            CheckFit(camera, view, bounds);

            var root = (TreeViewItem)tree.Items[0];
            var leaf = root;
            int depth = 0;
            while (leaf.Items.Count != 0)
            {
                leaf = (TreeViewItem)leaf.Items[0];
                depth++;
            }
            leaf.IsSelected = true;
            Check(tree.Items.Count == 1 && depth > 0 && tree.SelectedItem == leaf &&
                Find<TextBlock>(window, "ObjectName").Text.Length > 0 && info.Text.Contains("1 meshes"),
                file + " scene tree and mesh selection");
            root.IsSelected = true;
            Check(info.Text.Contains(count + " triangles"), file + " root selection includes all triangles");

            modes.SelectedIndex = 0;
            Check(Group(window, "TransparentVisual").Children.Count == shaded.Children.Count &&
                CountEdges(Group(window, "EdgeVisual")) > 0, file + " X-Ray surfaces and edges");

            switch (extension)
            {
                case ".gltf":
                    Check(bounds.SizeX == 10 && root.Items.Count == 2 &&
                        info.Text.Contains("Metres"), "external glTF buffer and instanced transforms");
                    break;
                case ".obj":
                    Check(bounds.SizeX == 2 && bounds.SizeY == 3 && info.Text.Contains("SidecarMaterial"),
                        "OBJ quad and material name");
                    using (var importer = new Assimp.AssimpContext())
                    {
                        var scene = importer.ImportFile(Path.GetFullPath(file));
                        var material = scene.Materials[scene.Meshes[0].MaterialIndex];
                        Check(Math.Abs(material.ColorDiffuse.R - .2) < 1e-6, "OBJ reads relative MTL material data");
                    }
                    break;
                case ".stl":
                    Check(bounds.SizeX == 2 && bounds.SizeY == 3 && bounds.SizeZ == 1 &&
                        info.Text.Contains("Units and up axis unspecified"), "STL coordinates and unknown units");
                    Check(CountEdges(Group(window, "EdgeVisual")) == 7, "STL feature edges keep fold and omit diagonals");
                    modes.SelectedIndex = 5;
                    Check(CountEdges(Group(window, "EdgeVisual")) == 9, "STL raw edges include both diagonals");
                    break;
                case ".dae":
                    Check(depth >= 3 && info.Text.Contains("Metres") &&
                        (bounds.Location - new Point3D(.1, .3, -.23)).Length < 1e-6 &&
                        (new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ) - new Vector3D(.02, 0, .03)).Length < 1e-6,
                        "COLLADA preserves hierarchy and Assimp applies Z-up and centimetre conversion once");
                    break;
                case ".fbx":
                    Check(bounds.Location == new Point3D(10, 20, 30) && bounds.SizeY == 3 &&
                        info.Text.Contains("Imported units and axes"), "FBX preserves translation and imported units and axes");
                    break;
            }
            Console.WriteLine("PASS " + file + ": shaded rendering, X-Ray, feature edges, scene tree, selection and camera fit.");
        }

        var current = Group(window, "TransparentVisual");
        var position = camera.Position;
        object selected = tree.SelectedItem;
        ExpectImportFailure(window, "invalid.stl", "could not read this model");
        ExpectImportFailure(window, "unsupported.viewer-test", "unsupported");
        ExpectImportFailure(window, "missing-buffer.gltf", "companion file");
        ExpectImportFailure(window, "excluded.stp", "STEP and IGES files are unsupported");
        Check(object.ReferenceEquals(current, Group(window, "TransparentVisual")) && camera.Position == position &&
            object.ReferenceEquals(tree.SelectedItem, selected), "failed multi-format imports preserve model, selection and camera");

        Call(window, "LoadModel", "folded-ascii.stl");
        Find<CheckBox>(window, "SmoothNavigation").IsChecked = false;
        var look = camera.LookDirection;
        Drag(window, surface, MouseButton.Left, 50, 20);
        Check(camera.LookDirection != look && CountEdges(Group(window, "EdgeVisual")) == 7,
            "successful STL recovery and camera orbit");
        Find<CheckBox>(window, "SmoothNavigation").IsChecked = true;
        Console.WriteLine("PASS failed import preservation and recovery across formats.");
    }

    static void CheckExplosion(MainWindow window, Viewport3D view, Border surface)
    {
        var modes = Find<ComboBox>(window, "RenderMode");
        var enabled = Find<CheckBox>(window, "ExplosionEnabled");
        var animate = Find<CheckBox>(window, "ExplosionAnimation");
        var amount = Find<Slider>(window, "ExplosionAmount");
        var distance = Find<Slider>(window, "ExplosionDistance");
        var direction = Find<ComboBox>(window, "ExplosionDirection");
        var scope = Find<ComboBox>(window, "ExplosionScope");
        var guides = Find<CheckBox>(window, "ExplosionGuides");
        var labels = Find<CheckBox>(window, "ExplosionLabels");
        var tree = Find<TreeView>(window, "SceneTree");
        var camera = (PerspectiveCamera)view.Camera;
        modes.SelectedIndex = 1;
        Call(window, "LoadModel", "explosion-nested.glb");
        Check(enabled.IsEnabled && enabled.IsChecked == false && animate.IsChecked == true &&
            guides.IsChecked == false && labels.IsChecked == false, "explosion panel defaults");
        var parts = Group(window, "CurrentModel").Children;
        var edges = Group(window, "EdgeVisual").Children;
        Check(parts.Count == 6 && edges.Count == 6, "three components with two primitives each");
        var original = new Matrix3D[parts.Count];
        var originalEdges = new Geometry3D[edges.Count];
        for (int i = 0; i < parts.Count; i++)
        {
            original[i] = parts[i].Transform.Value;
            originalEdges[i] = ((GeometryModel3D)edges[i]).Geometry;
        }
        Check(Math.Abs(original[0].M12) > 1 && original[0].M33 == 0.5 &&
            ((GeometryModel3D)parts[0]).Geometry == ((GeometryModel3D)parts[2]).Geometry,
            "rotated and scaled nested nodes share imported geometry");

        var root = (TreeViewItem)tree.Items[0];
        root.IsSelected = true;
        string originalInfo = Find<TextBlock>(window, "ObjectInfo").Text;
        var assembledBounds = (Rect3D)Call(window, "VisibleBounds");
        animate.IsChecked = false;
        amount.Value = 0;
        enabled.IsChecked = true;
        for (int i = 0; i < parts.Count; i++)
            Check(parts[i].Transform.Value == original[i], "zero amount preserves original matrix");

        var position = camera.Position;
        amount.Value = 100;
        Check(camera.Position == position, "slider preserves the camera pose");
        var assemblyCentre = assembledBounds.Location +
            new Vector3D(assembledBounds.SizeX, assembledBounds.SizeY, assembledBounds.SizeZ) / 2;
        for (int i = 0; i < parts.Count; i += 2)
        {
            var first = (GeometryModel3D)parts[i];
            var second = (GeometryModel3D)parts[i + 1];
            var offset = Translation(first.Transform.Value, original[i]);
            Rect3D bounds = first.Bounds;
            bounds.Union(second.Bounds);
            var outward = bounds.Location - offset + new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ) / 2 - assemblyCentre;
            Check(Vector3D.DotProduct(offset, outward) > 0 &&
                Vector3D.CrossProduct(offset, outward).Length < 1e-5, "radial displacement points outward");
            Check(offset == Translation(second.Transform.Value, original[i + 1]),
                "both meshes of a component move together");
            Check(first.Transform == edges[i].Transform && ((GeometryModel3D)edges[i]).Geometry == originalEdges[i],
                "feature edges share display transforms and cached geometry");
            var restored = first.Transform.Value;
            restored.Translate(-offset);
            Check((restored.Transform(new Point3D(1, 1, 1)) -
                original[i].Transform(new Point3D(1, 1, 1))).Length < 1e-9, "translation is applied after rotation and scale");
        }
        Check(Translation(parts[0].Transform.Value, original[0]) != Translation(parts[2].Transform.Value, original[2]),
            "a nested component moves independently of its mesh-bearing parent");
        Check(Find<TextBlock>(window, "ObjectInfo").Text == originalInfo, "object information retains assembly dimensions");
        labels.IsChecked = true;
        Call(window, "FitToView");
        var labelsCanvas = Find<Canvas>(window, "ExplosionLabelOverlay");
        bool sourceNameFound = false;
        foreach (Border badge in labelsCanvas.Children)
            sourceNameFound |= ((TextBlock)badge.Child).Text == "Panel [P]" && badge.Visibility == Visibility.Visible;
        Check(sourceNameFound, "viewport label uses the imported component name");
        var firstLabel = (Border)labelsCanvas.Children[0];
        var labelText = (TextBlock)firstLabel.Child;
        var lightLabelColour = ((SolidColorBrush)labelText.Foreground).Color;
        Call(window, "Theme_Click", window, new RoutedEventArgs());
        Check(((SolidColorBrush)labelText.Foreground).Color != lightLabelColour, "overlay label follows the dark theme");
        Call(window, "Theme_Click", window, new RoutedEventArgs());
        for (int axis = 1; axis <= 3; axis++)
        {
            direction.SelectedIndex = axis;
            var offset = Translation(parts[0].Transform.Value, original[0]);
            double[] coordinates = { offset.X, offset.Y, offset.Z };
            for (int i = 0; i < 3; i++)
                Check(i + 1 == axis ? Math.Abs(coordinates[i]) > 1e-4 : coordinates[i] == 0, "axis-only displacement");
        }
        var baseOffset = Translation(parts[0].Transform.Value, original[0]);
        distance.Value = 2;
        Check((Translation(parts[0].Transform.Value, original[0]) - 2 * baseOffset).Length < 1e-9, "distance multiplier");
        distance.Value = 1;
        for (int cycle = 0; cycle < 20; cycle++)
        {
            enabled.IsChecked = false;
            for (int i = 0; i < parts.Count; i++)
                Check(parts[i].Transform.Value == original[i], "exact original matrix after repeated cycles");
            enabled.IsChecked = true;
            Check(Translation(parts[0].Transform.Value, original[0]) == baseOffset, "repeatable displacement");
        }
        Call(window, "ResetExplosion_Click", window, new RoutedEventArgs());
        Check(amount.Value == 0 && (Rect3D)Call(window, "VisibleBounds") == assembledBounds, "reset assembly restores bounds");

        Call(window, "LoadModel", "instance.glb");
        parts = Group(window, "CurrentModel").Children;
        original[0] = parts[0].Transform.Value;
        original[2] = parts[2].Transform.Value;
        animate.IsChecked = false;
        direction.SelectedIndex = 1;
        scope.SelectedIndex = 1;
        amount.Value = 100;
        enabled.IsChecked = true;
        Check(parts[0].Transform.Value == original[0] && parts[2].Transform.Value == original[2], "empty selection stays assembled");
        root = (TreeViewItem)tree.Items[0];
        var node = (TreeViewItem)root.Items[0];
        node.IsSelected = true;
        Check(parts[0].Transform.Value != original[0] && parts[2].Transform.Value == original[2], "tree selection moves one component");
        var example = (GeometryModel3D)parts[0];
        var displayed = example.Transform.Value;
        var pickedPoint = displayed.Transform(new Point3D(0, 0, 0));
        guides.IsChecked = labels.IsChecked = true;
        Call(window, "StandardView_Click", new MenuItem { Tag = "Front" }, new RoutedEventArgs());
        Call(window, "FitToView");
        CheckFit(camera, view, (Rect3D)Call(window, "VisibleBounds"));
        var overlay = Find<Canvas>(window, "ExplosionGuideOverlay");
        var labelOverlay = Find<Canvas>(window, "ExplosionLabelOverlay");
        Check(overlay.Children.Count == 1 && overlay.Children[0].Visibility == Visibility.Visible &&
            !overlay.IsHitTestVisible && !labelOverlay.IsHitTestVisible, "guide follows only the moving component");
        var oldSelected = node;
        for (int mode = 0; mode < 6; mode++)
        {
            modes.SelectedIndex = mode;
            Point point = ProjectFront(view, (ProjectionCamera)view.Camera, pickedPoint);
            Call(window, "SelectAt", point);
            Check(tree.SelectedItem != oldSelected && ((TreeViewItem)tree.SelectedItem).Parent == node &&
                example.Transform.Value == displayed, "picking a displaced mesh keeps its entire component displaced in mode " + mode);
            tree.UpdateLayout();
        }
        modes.SelectedIndex = 1;
        Call(window, "FitSelected_Click", window, new RoutedEventArgs());
        CheckFit(camera, view, example.Bounds);
        Call(window, "Projection_Click", window, new RoutedEventArgs());
        Call(window, "FitToView");
        var ortho = (OrthographicCamera)view.Camera;
        var orthoPosition = ortho.Position;
        amount.Value = 65;
        Check(ortho.Position == orthoPosition, "slider preserves the orthographic camera pose");
        amount.Value = 100;
        Call(window, "SelectAt", ProjectFront(view, ortho, pickedPoint));
        Check(((TreeViewItem)tree.SelectedItem).Parent == node, "exploded orthographic picking and fit");
        Call(window, "Projection_Click", window, new RoutedEventArgs());
        node.IsSelected = true;
        Call(window, "HideSelected_Click", window, new RoutedEventArgs());
        Check(Group(window, "CurrentModel").Children.Count == 2 &&
            overlay.Children[0].Visibility == Visibility.Collapsed, "hide removes exploded geometry and guide");
        Call(window, "RestoreVisibility_Click", window, new RoutedEventArgs());
        Call(window, "IsolateSelected_Click", window, new RoutedEventArgs());
        Check(Group(window, "CurrentModel").Children.Count == 2 && example.Transform.Value == displayed &&
            overlay.Children[0].Visibility == Visibility.Visible, "isolated geometry preserves its display offset");
        Call(window, "RestoreVisibility_Click", window, new RoutedEventArgs());
        Check(Group(window, "CurrentModel").Children.Count == 4, "restore visibility while exploded");

        modes.SelectedIndex = 0;
        direction.SelectedIndex = 3;
        scope.SelectedIndex = 0;
        enabled.IsChecked = false;
        Call(window, "StandardView_Click", new MenuItem { Tag = "Back" }, new RoutedEventArgs());
        var transparent = Group(window, "TransparentVisual").Children;
        Model3D beforeDepthChange = transparent[0];
        enabled.IsChecked = true;
        Check(transparent[0] != beforeDepthChange, "transparency reorders when only component depth changes");
        modes.SelectedIndex = 1;
        direction.SelectedIndex = 1;
        scope.SelectedIndex = 1;

        animate.IsChecked = true;
        amount.Value = 0;
        Call(window, "AdvanceExplosion", 0.09);
        var partial = example.Transform.Value;
        Check(partial != displayed && partial != original[0], "animated slider reaches an intermediate position");
        amount.Value = 100;
        Check(example.Transform.Value == partial, "reversal starts at the current position");
        Wheel(surface, 120);
        Pump(550);
        Check(example.Transform.Value == displayed && !Field<bool>(window, "explosionAnimating") &&
            !Field<Stopwatch>(window, "frameClock").IsRunning, "camera and reversed explosion settle and release rendering");
        enabled.IsChecked = false;
        animate.IsChecked = false;
        Check(example.Transform.Value == original[0] && !Field<bool>(window, "explosionAnimating"),
            "turning off animation immediately restores the original matrix");
        enabled.IsChecked = animate.IsChecked = true;
        Check(Field<bool>(window, "explosionAnimating"), "explosion starts before replacement");
        ExpectImportFailure(window, "broken.glb", "could not read this model");
        Check(Field<bool>(window, "explosionAnimating") && Group(window, "CurrentModel").Children[0] == example,
            "failed replacement preserves the active explosion");
        Call(window, "LoadModel", "folded-ascii.stl");
        Check(enabled.IsChecked == false && !enabled.IsEnabled && guides.IsChecked == false &&
            !Field<Stopwatch>(window, "frameClock").IsRunning && overlay.Children.Count == 0,
            "single-mesh STL disables explosion and replacement clears animation and overlays");
        Console.WriteLine("PASS exploded view grouping, offsets, restoration, selection, visibility, presets, picking, fit and animation.");
    }

    static Vector3D Translation(Matrix3D display, Matrix3D original)
    {
        return new Vector3D(display.OffsetX - original.OffsetX, display.OffsetY - original.OffsetY, display.OffsetZ - original.OffsetZ);
    }

    static Point ProjectFront(Viewport3D view, ProjectionCamera camera, Point3D point)
    {
        var relative = point - camera.Position;
        var ortho = camera as OrthographicCamera;
        double scale = ortho != null ? view.ActualWidth / ortho.Width :
            view.ActualWidth / (-2 * relative.Z * Math.Tan(((PerspectiveCamera)camera).FieldOfView * Math.PI / 360));
        return new Point(view.ActualWidth / 2 + relative.X * scale, view.ActualHeight / 2 - relative.Y * scale);
    }

    static void CaptureCabinets(MainWindow window, string[] args)
    {
        var modes = Find<ComboBox>(window, "RenderMode");
        var stopwatch = new Stopwatch();
        for (int i = 1; i < args.Length; i++)
        {
            modes.SelectedIndex = 2;
            stopwatch.Reset(); stopwatch.Start();
            Call(window, "LoadModel", args[i]);
            stopwatch.Stop();
            double load = stopwatch.Elapsed.TotalMilliseconds;
            stopwatch.Reset(); stopwatch.Start();
            modes.SelectedIndex = 0;
            stopwatch.Stop();
            double setup = stopwatch.Elapsed.TotalMilliseconds;
            var featureCount = CountEdges(Group(window, "EdgeVisual"));
            modes.SelectedIndex = 5;
            var rawCount = CountEdges(Group(window, "EdgeVisual"));
            Check(featureCount > 0 && featureCount < rawCount, "cabinet feature filtering");
            modes.SelectedIndex = 0;
            Console.WriteLine("{0}: {1}; load {2:F1} ms, cold X-Ray setup {3:F1} ms; {4} feature / {5} raw edges",
                Path.GetFileName(args[i]), Find<TextBlock>(window, "ModelStatus").Text, load, setup, featureCount, rawCount);
            MeasureCabinetExplosion(window);
            if (i != 1)
            {
                CheckAdditionalCabinetMeasurements(window);
                continue;
            }

            Capture(window, args[0], "Cabinet-X-Ray", null);
            modes.SelectedIndex = 1;
            Capture(window, args[0], "Cabinet-CAD-Shaded", null);
            modes.SelectedIndex = 4;
            Capture(window, args[0], "Cabinet-Feature-Wireframe", null);
            modes.SelectedIndex = 0;
            var popup = Find<System.Windows.Controls.Primitives.Popup>(window, "SettingsPopup");
            popup.IsOpen = true;
            Capture(window, args[0], "Cabinet-Rendering-Settings", popup.Child);
            Find<TabControl>(window, "ViewportSettingsTabs").SelectedIndex = 1;
            Capture(window, args[0], "Cabinet-Navigation-Settings", popup.Child);
            popup.IsOpen = false;
            CaptureCabinetExplosion(window, args[0]);
            CaptureCabinetMeasurements(window, args[0], args[i]);
        }
    }

    static void MeasureCabinetExplosion(MainWindow window)
    {
        var enabled = Find<CheckBox>(window, "ExplosionEnabled");
        var animate = Find<CheckBox>(window, "ExplosionAnimation");
        var guides = Find<CheckBox>(window, "ExplosionGuides");
        var labels = Find<CheckBox>(window, "ExplosionLabels");
        var amount = Find<Slider>(window, "ExplosionAmount");
        Check(enabled.IsEnabled, "cabinet has separable components");
        animate.IsChecked = false;
        enabled.IsChecked = guides.IsChecked = labels.IsChecked = true;
        amount.Value = 100;
        Call(window, "FitToView");
        window.UpdateLayout();
        var stopwatch = new Stopwatch();
        double total = 0, peak = 0;
        for (int i = 0; i < 60; i++)
        {
            stopwatch.Reset(); stopwatch.Start();
            amount.Value = 1 + i * 1.65;
            window.UpdateLayout();
            stopwatch.Stop();
            total += stopwatch.Elapsed.TotalMilliseconds;
            peak = Math.Max(peak, stopwatch.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine("Explosion sweep with guide lines and labels: {0:F2} ms mean, {1:F2} ms peak UI update and layout", total / 60, peak);
        enabled.IsChecked = guides.IsChecked = labels.IsChecked = false;
        Call(window, "ResetView");
    }

    static void CaptureCabinetExplosion(MainWindow window, string folder)
    {
        var modes = Find<ComboBox>(window, "RenderMode");
        var enabled = Find<CheckBox>(window, "ExplosionEnabled");
        var amount = Find<Slider>(window, "ExplosionAmount");
        modes.SelectedIndex = 1;
        Capture(window, folder, "Exploded-View-01-Assembled", null);
        enabled.IsChecked = true;
        amount.Value = 45;
        Call(window, "FitToView");
        Capture(window, folder, "Exploded-View-02-Partial", null);
        amount.Value = 100;
        Call(window, "FitToView");
        Capture(window, folder, "Exploded-View-03-Full", null);
        Find<CheckBox>(window, "ExplosionGuides").IsChecked = true;
        Find<CheckBox>(window, "ExplosionLabels").IsChecked = true;
        modes.SelectedIndex = 0;
        Capture(window, folder, "Exploded-View-04-X-Ray", null);
        modes.SelectedIndex = 1;
        Capture(window, folder, "Exploded-View-05-CAD-Shaded", null);
        Find<CheckBox>(window, "ExplosionAnimation").IsChecked = true;
        var popup = Find<System.Windows.Controls.Primitives.Popup>(window, "ExplosionPopup");
        popup.IsOpen = true;
        Capture(window, folder, "Exploded-View-06-Settings", popup.Child, "ExplosionButton");
        popup.IsOpen = false;
    }

    static int CountEdges(Model3DGroup group)
    {
        int count = 0;
        foreach (GeometryModel3D edge in group.Children)
            count += ((MeshGeometry3D)edge.Geometry).TriangleIndices.Count / 18;
        return count;
    }

    static void Capture(MainWindow window, string folder, string name, UIElement popup)
    {
        Capture(window, folder, name, popup, "SettingsButton");
    }

    static void Capture(MainWindow window, string folder, string name, UIElement popup, string popupButton)
    {
        var content = (FrameworkElement)window.Content;
        content.UpdateLayout();
        Pump(40);
        int width = (int)Math.Ceiling(content.ActualWidth);
        int height = (int)Math.Ceiling(content.ActualHeight);
        // Supersample the separate WPF popup and the viewer, then downsample together.
        var bitmap = new RenderTargetBitmap(width * 2, height * 2, 192, 192, PixelFormats.Pbgra32);
        var stopwatch = Stopwatch.StartNew();
        bitmap.Render(content);
        if (popup != null)
        {
            popup.UpdateLayout();
            var size = popup.RenderSize;
            Check(size.Width > 0 && size.Height > 0, "settings popup has rendered content");
            var overlay = new RenderTargetBitmap((int)Math.Ceiling(size.Width * 2), (int)Math.Ceiling(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
            overlay.Render(popup);
            var button = Find<Button>(window, popupButton);
            var origin = button.TranslatePoint(new Point(0, button.ActualHeight), content);
            origin.X = Math.Min(origin.X, width - size.Width - 8);
            var visual = new DrawingVisual();
            using (var brush = visual.RenderOpen())
                brush.DrawImage(overlay, new Rect(origin, size));
            bitmap.Render(visual);
        }
        var downsample = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(downsample, BitmapScalingMode.HighQuality);
        using (var brush = downsample.RenderOpen())
            brush.DrawImage(bitmap, new Rect(0, 0, width, height));
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(downsample);
        stopwatch.Stop();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var file = File.Create(Path.Combine(folder, name + ".png")))
            encoder.Save(file);
        Console.WriteLine("{0}: {1:F1} ms offscreen capture", name, stopwatch.Elapsed.TotalMilliseconds);
    }

    static void CheckRendering(Viewport3D view)
    {
        Pump(100);
        int width = (int)view.ActualWidth;
        int height = (int)view.ActualHeight;
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        int opaque = 0;
        int maxAlpha = 0;
        int darkest = 255;
        int brightest = 0;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            maxAlpha = Math.Max(maxAlpha, pixels[i + 3]);
            if (pixels[i + 3] >= 254)
            {
                opaque++;
                darkest = Math.Min(darkest, pixels[i]);
                brightest = Math.Max(brightest, pixels[i]);
            }
        }
        Console.WriteLine("Render: " + opaque + " opaque pixels, maximum alpha " + maxAlpha +
            ", grayscale " + darkest + "-" + brightest);
        Check(opaque > 100 && brightest > darkest, "rendered model is visible and shaded");
    }

    static void CheckInvalidGeometry()
    {
        var mesh = new Assimp.Mesh();
        mesh.Vertices.Add(new Assimp.Vector3D(0, 0, 0));
        mesh.Vertices.Add(new Assimp.Vector3D(1, 0, 0));
        mesh.Vertices.Add(new Assimp.Vector3D(0, 1, 0));
        mesh.Vertices.Add(new Assimp.Vector3D(float.NaN, 0, 0));
        mesh.Vertices.Add(new Assimp.Vector3D(10000, 0, 0));
        mesh.Normals.Add(new Assimp.Vector3D(0, .6f, .8f));
        mesh.Normals.Add(new Assimp.Vector3D(float.PositiveInfinity, 0, 0));
        mesh.Faces.Add(new Assimp.Face(new int[] { 0, 1, 2 }));
        mesh.Faces.Add(new Assimp.Face(new int[] { 0, 1, 3 }));
        mesh.Faces.Add(new Assimp.Face(new int[] { 0, 4, 1 }));
        mesh.Faces.Add(new Assimp.Face(new int[] { 0, 1, 42 }));
        mesh.Faces.Add(new Assimp.Face(new int[] { -1, 0, 1 }));
        mesh.Faces.Add(new Assimp.Face(new int[] { 0, 4 }));
        var geometry = (MeshGeometry3D)typeof(MainWindow).Assembly.GetType("ModelViewer.ViewerScene").GetMethod("CreateGeometry",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { mesh });
        Check(geometry.TriangleIndices.Count == 3 && geometry.Positions.Count == 3 &&
              geometry.Bounds.SizeX == 1, "out-of-range, non-finite, degenerate and non-triangle faces are skipped");
        Check(Math.Abs(geometry.Normals[0].Y - .6) < 1e-6 && geometry.Normals[1].Z == 1 &&
              geometry.Normals[2].Z == 1, "valid, invalid, and missing normals on the same mesh");
    }

    static void Drag(MainWindow window, Border surface, MouseButton button, double x, double y)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(MainWindow).GetField("dragged", flags).SetValue(window, true);
        typeof(MainWindow).GetField("dragButton", flags).SetValue(window, button);
        typeof(MainWindow).GetField("dragPosition", flags).SetValue(window, Mouse.GetPosition(surface) - new Vector(x, y));
        surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseMoveEvent });
        surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.LostMouseCaptureEvent });
    }

    static void Wheel(Border surface, int delta)
    {
        surface.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = Mouse.MouseWheelEvent });
    }

    static void CheckFit(PerspectiveCamera camera, Viewport3D view, Rect3D bounds)
    {
        var forward = camera.LookDirection;
        forward.Normalize();
        var right = Vector3D.CrossProduct(forward, camera.UpDirection);
        var horizontal = Math.Tan(camera.FieldOfView * Math.PI / 360);
        var vertical = horizontal * view.ActualHeight / view.ActualWidth;
        Check(view.ActualHeight > 0 && view.ActualWidth > 0, "viewport layout");
        for (int i = 0; i < 8; i++)
        {
            var point = new Point3D(bounds.X + ((i & 1) != 0 ? bounds.SizeX : 0),
                bounds.Y + ((i & 2) != 0 ? bounds.SizeY : 0),
                bounds.Z + ((i & 4) != 0 ? bounds.SizeZ : 0));
            var relative = point - camera.Position;
            var depth = Vector3D.DotProduct(relative, forward);
            Check(depth > camera.NearPlaneDistance, "near clipping");
            Check(Math.Abs(Vector3D.DotProduct(relative, right)) < depth * horizontal, "horizontal fit");
            Check(Math.Abs(Vector3D.DotProduct(relative, camera.UpDirection)) < depth * vertical, "vertical fit");
        }
    }

    static void ExpectImportFailure(MainWindow window, string name, string expected)
    {
        try
        {
            Call(window, "LoadModel", Path.GetFullPath(name));
        }
        catch (TargetInvocationException ex)
        {
            var error = ex.InnerException;
            var message = (string)typeof(MainWindow).GetMethod("GetImportError", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { error });
            Console.WriteLine(name + ": " + error.GetType().FullName + ": " + error.Message + " => " + message);
            Check(!string.IsNullOrEmpty(message) && (expected == null || message.Contains(expected)), "friendly error message");
            return;
        }

        foreach (System.Diagnostics.ProcessModule module in System.Diagnostics.Process.GetCurrentProcess().Modules)
            if (module.ModuleName.IndexOf("assimp", StringComparison.OrdinalIgnoreCase) >= 0)
                Console.WriteLine("Native module: " + module.FileName);
        throw new Exception("Unexpected success: " + name);
    }

    static object Call(MainWindow window, string name, params object[] args)
    {
        return typeof(MainWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, args);
    }

    static void Check(bool result, string message)
    {
        if (!result)
            throw new Exception(message);
    }
}
