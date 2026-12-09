# Architecture

The application is one Windows x64 .NET 10 WPF project. Its existing code-behind architecture is split into focused partial files; no additional application framework is required.

```mermaid
flowchart LR
    File[Model and companion files] --> Assimp[AssimpNet / native Assimp]
    Assimp --> Scene[ViewerScene hierarchy and meshes]
    Scene --> Render[Rendering and edge geometry]
    Scene --> Explosion[Component explosion transforms]
    Scene --> Measure[Measurement topology and calibration]
    Camera[Camera and projection] --> View[WPF viewport and overlays]
    Render --> View
    Explosion --> View
    Measure --> View
```

## Import and scene representation

`ViewerScene.cs` imports by file path through Assimp, allowing companion files to resolve. Triangulation supplies renderable meshes. Scene items retain parent/child relationships and world transforms; mesh data can be shared across instances. Bounds exclude invalid geometry, and generated normals cover meshes without usable imported normals. glTF uses metres; STL/OBJ units remain unspecified until the user supplies scale. STEP/IGES imports are explicitly rejected.

`MainWindow.Scene.cs` connects this hierarchy to selection, visibility, isolation and object information. Failed imports preserve the current model. Preferences are session-only.

## Rendering and navigation

`MainWindow.Rendering.cs` builds WPF geometry/material presentation and applies rendering presets, lighting and themes. `EdgeGeometry.cs` caches welded vertices and all/feature edges. Feature edges expose geometric changes without displaying every triangulation edge; screen-facing edge geometry is refreshed for the camera.

`MainWindow.Camera.cs` manages orbit, pan, zoom, fitting, orientation presets and perspective/orthographic projection. Optional navigation smoothing uses frame updates and stops subscriptions when settled or when the window closes.

## Exploded views

`ExplosionComponent.cs` represents component grouping and placement. `MainWindow.Exploded.cs` applies adjustable animated offsets while retaining assembled transforms. Scene picking and measurements account for the displaced geometry; reassembly restores the model rather than editing source meshes.

## Measurement and calibration

`Measurement.cs` and `MeasurementGeometry.cs` represent measurements, projections and mesh topology. `MainWindow.Measurement.cs` handles point/edge/face picking, angle and bounding modes, unit conversion, calibration and pinned results. `MainWindow.MeasurementOverlay.cs` draws annotations and coordinates feature processing with the UI. Measurements can reference assembled or displayed exploded positions. Mesh quality and the chosen physical scale bound their accuracy.

## Build and distribution

`ReleaseVersion.props` supplies the unchanged `1.0.0` version; assembly/file versions append `.0`. The SDK project embeds icon and theme resources and references AssimpNet. `Installer/Build-Release.ps1` publishes a self-contained `win-x64` directory, verifies metadata/runtime/native dependency hashes, includes notices and runs the existing smoke harness before staging or compiling Inno Setup. Trimming, single-file publishing and AOT remain disabled.

The [packaging guide](../Installer/README.md) is the source for commands and prerequisites. [Historical validation](phase-0-report.md) predates .NET 10 and must not be treated as current release acceptance. CI covers the lightweight smoke path; interactive install/upgrade/uninstall acceptance remains separate.
