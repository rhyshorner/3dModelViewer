<img src="Assets/Viewer.png" alt="3D Model Viewer icon" width="64" align="left">

# 3D Model Viewer

A Windows desktop viewer for inspecting mesh models, exploring assemblies and measuring geometry, built with C# and .NET 10 WPF.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4) ![WPF](https://img.shields.io/badge/UI-WPF-0078D4) ![Windows x64](https://img.shields.io/badge/platform-Windows_x64-555)

![3D Model Viewer showing CAD shaded geometry and the scene explorer](docs/portfolio/3d-model-viewer-cad-shaded.png)

## Overview

Inspect exported parts without opening a full CAD authoring application. Explore a model's hierarchy, reveal internal components, separate an assembly visually and check dimensions using mesh measurements. This personal edition continues a legacy .NET Framework 3.5 WPF application, migrated to .NET 10 while retaining its interaction and rendering systems.

## Features

- Import **GLB, glTF, STL and OBJ**, including supported companion files.
- Orbit, pan and zoom with optional smooth navigation; perspective and orthographic projection, fit controls and orientation presets.
- Explore the scene hierarchy, inspect mesh information, hide components and isolate selections.
- Switch between X-Ray, CAD shaded, smooth shaded, solid, feature wireframe and mesh wireframe rendering; adjust lighting and edge display.
- Explode and reassemble components with adjustable separation.
- Measure point distances, edge lengths, face separation, angles and bounding dimensions; pin measurements and calibrate model scale.
- Use light and dark themes; run a self-contained Windows deployment without installing .NET separately.

Measurements describe the imported triangulated mesh. Their accuracy depends on geometry, units and calibration; they are not a substitute for source CAD tolerances.

## Model formats

GLB/glTF, STL and OBJ are covered by the import smoke checks. The Open dialog also lists formats reported by the bundled Assimp importer, including FBX, COLLADA, PLY and 3DS where available. Compatibility varies by file and importer. Keep glTF buffers and OBJ material files beside their models. **STEP and IGES are unsupported**; export a mesh first. glTF uses metres; unitless formats such as STL and OBJ require a unit choice or calibration for physical dimensions.

## Download and install

The **Windows x64 installer (v1.0.0)** is available from <a href="https://www.rhyshorner.com/projects/3d-model-viewer" target="_blank" rel="noopener noreferrer">https://www.rhyshorner.com/projects/3d-model-viewer</a>. On the project page, select **Download Windows x64 installer (v1.0.0)** to download `3DModelViewer-Setup-1.0.0.exe` directly.

Double-click the downloaded `3DModelViewer-Setup-1.0.0.exe` to install. Setup installs per user without administrator privileges, creates a Start menu shortcut, and offers a desktop shortcut and optional Open with registration. Remove **3D Model Viewer (Personal)** through Windows Settings > Apps. If a companion SHA-256 file is supplied, use it to verify the download. Local builds are unsigned.

Requires **Windows x64**: Windows 11 or a Windows 10 edition still receiving applicable servicing. x86 and ARM64 are outside the release target. Self-contained packages include the .NET Desktop Runtime and native Assimp library. See [installation and packaging](Installer/README.md) and the [release acceptance checklist](Installer/ACCEPTANCE.md).

## Build from source

Install the **.NET 10 SDK 10.0.401** pinned in `global.json` on Windows x64. SDK selection is exact, with roll-forward and prerelease SDKs disabled; update the pin deliberately when servicing the toolchain. Visual Studio with the .NET desktop workload is optional. Initial restore needs NuGet access.

```powershell
dotnet restore .\3dModelViewer.sln
dotnet build .\3dModelViewer.sln -c Release --no-restore
dotnet run --project .\3dModelViewer.csproj -c Release
# Optionally pass a model path after --
```

Development and standard Release builds are framework-dependent Windows x64 builds. Self-contained deployment settings are applied explicitly by the [release script](Installer/README.md#publish-and-package) when publishing the installer and portable payload.

## Testing and validation

With Python 3 available and a Windows desktop session:

```powershell
.\Tests\Run-Validation.ps1 -Configuration Release -Smoke
```

This existing harness generates synthetic fixtures and checks imports, normals, bounds, immediate camera controls, rendering presets, themes, edges, hierarchy and WPF bitmap rendering. Use `-PythonPath` for an explicit Python executable. Omit `-Smoke` to run the full suite, which includes animation and measurement checks; historical animation assertions remain known limitations and are not part of the CI smoke gate. See [validation details](Installer/README.md#targeted-validation). CI uses the pinned SDK for a Windows Release build, the smoke checks, and a staging-only self-contained publish with payload validation. It does not compile an installer or establish clean-machine installation acceptance.

## Technology and architecture

C# · .NET 10 · WPF `Viewport3D` · AssimpNet 5.0.0-beta1 / native Assimp · Inno Setup 6.

`ViewerScene` imports meshes and retains the node hierarchy and transforms. Focused `MainWindow` partials handle rendering, navigation, scene exploration, explosion and measurement. Geometry helpers build edge caches and measurement topology. The existing single application project and source layout are retained to keep packaging and resources stable.

- [Architecture and engineering details](docs/architecture.md)
- [Build, publish and installer guide](Installer/README.md)
- [Changelog](CHANGELOG.md) · [Roadmap](docs/roadmap.md)
- [Portfolio case study and asset provenance](docs/portfolio/README.md)
- [Third-party notices](THIRD-PARTY-NOTICES.md)

## Licence and author

Maintained by **Rhys Horner** · [rhyshorner.com](https://rhyshorner.com).

Licensed under the [MIT licence](LICENSE). Third-party components retain their own licences; see [licensing and attribution](docs/licensing.md).
