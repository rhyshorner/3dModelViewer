# Portfolio case study

## Problem and result

3D Model Viewer provides a focused Windows interface for examining exported mesh parts and assemblies without loading a CAD authoring environment. Users can explore component structure, reveal internal geometry, separate components visually and check mesh dimensions. It is a personal continuation of a legacy .NET Framework 3.5 WPF application, now targeting .NET 10.

## Engineering work

- **Geometry and spatial mathematics:** node/world transforms, bounds, generated normals, welded vertices and feature-edge detection connect imported mesh data to understandable views.
- **Interactive rendering:** WPF geometry, materials and edge overlays support X-Ray and shaded/wireframe presets. Orbit, pan, zoom and projection changes require consistent camera fitting and screen projection.
- **Scene hierarchy:** shared meshes, per-instance transforms, visibility and isolation preserve the relationship between the imported assembly and viewport selection.
- **Exploded views:** grouped components move relative to their assembled transforms, with picking and annotations following the displayed positions.
- **Measurement:** topology-aware picking, distance/angle calculations, bounding dimensions and calibration connect model coordinates to physical units without claiming source CAD accuracy.
- **Desktop migration and deployment:** the SDK-style .NET 10 WPF project retains the application's architecture and appearance. Self-contained Windows x64 publishing bundles the desktop runtime and native Assimp library; Inno Setup retains a separate personal-edition identity.

These are implemented capabilities, not claims about adoption, production usage or benchmark performance. The smoke suite covers imports/rendering; full animation acceptance and clean-machine packaging acceptance are separate outstanding work.

## Visual assets

[CAD shaded application screenshot](3d-model-viewer-cad-shaded.png) shows the actual application, scene explorer, toolbar and an imported part. It was supplied in this repository and is reused without alteration. Model source, authorship and redistribution permission are not established by the image itself; confirm those rights before public reuse. The screenshot is illustrative UI evidence, not a fresh .NET 10 validation capture.

Additional consistent captures of X-Ray, explosion, measurement and wireframe should use synthetic fixtures from `Tests/fixtures.py` or explicitly approved public models. Private cabinet fixtures and the ignored `Screenshots/` directory are excluded from portfolio assets. No generated or fabricated application screenshots are used.

See [architecture](../architecture.md), [packaging](../../Installer/README.md) and [licensing status](../licensing.md) for supporting details. Portfolio: [rhyshorner.com](https://rhyshorner.com).
