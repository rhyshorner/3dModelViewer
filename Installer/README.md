# 3D Model Viewer for Windows

The personal edition is a .NET 10 WPF application for **Windows x64** (supported Windows 10 servicing editions and Windows 11). Windows x86 and ARM64 are outside this release target. The self-contained installer includes .NET; users do not need .NET Framework 3.5 or a separate .NET installation.

## Run and build locally

Install the **.NET 10 SDK 10.0.401** pinned in `global.json` on Windows x64. The pin disables SDK roll-forward and prerelease selection, and CI installs the same version from that file. Update the pin deliberately when servicing the toolchain. Visual Studio is optional; when using it, install the .NET desktop development workload with .NET 10 support. From the repository root:

```powershell
dotnet restore .\3dModelViewer.sln
dotnet build .\3dModelViewer.sln -c Release
dotnet run --project .\3dModelViewer.csproj -c Release -- 'C:\Models\example.glb'
```

Omit the model argument to open an empty viewer. Development, standard Release builds and the validation harness are framework-dependent Windows x64 executables. The application retains its Windows x64 runtime identifier for native Assimp resolution. NuGet access is needed for the initial restore. AssimpNet 5.0.0-beta1 is retained, using its .NET Standard assembly and Windows x64 native library.

## Publish and package

Publish a self-contained directory (no single-file bundling, trimming or AOT):

```powershell
dotnet publish .\3dModelViewer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:PublishAot=false -o .\artifacts\publish
.\artifacts\publish\3dModelViewer.exe
```

Distribute the entire published directory, including the runtime, WPF assemblies, AssimpNet.dll and assimp.dll. Do not distribute just the executable. The application icon, themes and resources are embedded. See Microsoft's [self-contained deployment documentation](https://learn.microsoft.com/dotnet/core/deploying/).

Deployment properties are passed explicitly during publishing rather than set as application build defaults. There are no publish profiles; `Build-Release.ps1` supplies the same properties for installer and portable releases. Validation against a staged payload uses `-BuildOutput` to reference its assembly and native dependencies while keeping the harness framework-dependent.

Direct publish also copies the application `LICENSE` and `THIRD-PARTY-NOTICES.md` from the project. For redistribution, use the release script: it additionally copies the original Assimp package licence and the .NET/Core and Windows Desktop runtime package licence/notice files, prefixed with their framework names to prevent filename collisions. A raw `dotnet publish` directory needs those runtime notices added from the matching restored runtime packages before distribution.

To build the existing Inno Setup installer, use the **.NET 10 SDK** and a working **Python 3** for fixture generation, then run:

```powershell
.\Installer\Build-Release.ps1 -ReplaceDownload
```

Use `-DotNetPath`, `-InnoSetupPath`, or `-PythonPath` to specify executable paths. If Inno Setup 6 is not installed, the script restores the pinned compiler through `InstallerTools.csproj`. `-ReplaceDownload` replaces `Installer/3DModelViewer-Setup-1.0.0.exe` and its companion `.sha256` only after successful verification and compilation. Omit this switch to keep the build solely under `artifacts`. Historical artifacts are left intact.

Use `-StageOnly` to publish, smoke-test, and retain the payload without compiling an installer. Each run has a unique directory under `artifacts\staging\<version>` or `artifacts\release\<version>`. The script explicitly publishes Release `net10.0-windows`, self-contained for `win-x64`, into an empty staging directory. It checks version metadata, .NET 10 Core/Desktop runtime inclusion, x64 PE headers and Assimp package hashes, rejects legacy/x86 files, launches the published executable, and runs the existing import/render smoke checks. Only that fresh payload is packaged, including application resources and redistribution notices.

`ReleaseVersion.props` remains the version source. Assembly/file versions add `.0`; informational and installer versions retain three components. Keep the installer AppId stable. Self-contained runtime servicing requires rebuilding and redistributing with an updated SDK/runtime.

The script also creates `3DModelViewer-Portable-<version>-win-x64.zip` and a companion `.sha256`. A full build puts these beside the installer; `-StageOnly` retains them in a sibling `<run>-distribution` directory beside the staged payload. These archives contain the complete self-contained application and notices. Verify a download with `Get-FileHash -Algorithm SHA256 <archive-or-installer>` and compare its hash with the companion file.

## Targeted validation

```powershell
.\Tests\Run-Validation.ps1 -Configuration Release -Smoke
# Verify against an existing published application assembly/native library:
.\Tests\Run-Validation.ps1 -BuildOutput .\artifacts\publish -Smoke
```

Python 3 and an interactive Windows session are required. If PowerShell blocks local scripts, invoke the script with `powershell -NoProfile -ExecutionPolicy Bypass -File` for that process only. `-PythonPath` overrides Python discovery. The smoke run reuses existing checks for resources/version, model imports and sidecars, normals, camera fit/immediate controls, rendering presets/themes, edge geometry, hierarchy and selection; it also renders a WPF bitmap. It does not run the full animation/measurement suites. Omit `-Smoke` only when intentionally running the complete legacy suite on .NET 10; known historical animation failures are recorded in docs/phase-0-report.md. The old CLR 2/CLR 4 test matrix no longer applies.

## Install, update, or remove

The **Windows x64 installer (v1.0.0)** is available from <a href="https://www.rhyshorner.com/projects/3d-model-viewer" target="_blank" rel="noopener noreferrer">https://www.rhyshorner.com/projects/3d-model-viewer</a>. Select **Download Windows x64 installer (v1.0.0)** on the project page to download `3DModelViewer-Setup-1.0.0.exe`. Users only need this setup file; it bundles the application, .NET runtime and native dependencies.

Run `3DModelViewer-Setup-1.0.0.exe`. Setup installs per user into `%LOCALAPPDATA%\Programs\3dModelViewer-Personal`, creates a Start menu shortcut, and offers a desktop shortcut and optional Open with registration for .glb, .gltf, .stl and .obj. Windows controls default file associations. Close running viewers before reinstalling or upgrading. Remove **3D Model Viewer (Personal)** through Settings > Apps.

The stable personal AppId is `{7295A90E-1584-49A4-9743-A427B2F7E298}`. Paths, shortcuts, mutex and registration remain separate from the legacy edition; Setup refuses a directory containing the legacy executable. Existing preferences remain in memory for each session.

## Distribution acceptance

The replacement **1.0.0** installer built on 10 December 2026 is **48,493,553 bytes** (46.25 MiB). Its SHA-256 is:

```text
71df29ba69662f6ce47b9c51fd8614aa580eef5b600424a56d9ca0f4c5c6677b
```

The maintained download is `Installer/3DModelViewer-Setup-1.0.0.exe`, with a companion `.exe.sha256`. The identical build copy is under `artifacts/release/1.0.0/f9aa86b8885448f994ba81667d4d03a1/`. Release publish, .NET 10.0.12 Core/Desktop runtime inclusion, x64 apphost/runtime/native Assimp checks, application startup, representative model import/render smoke checks, Inno Setup compilation and matching installer hashes passed. The build emitted an existing obsolete `FormattedText` constructor warning. The full regression suite was not run. This verifies the packaged publish output on the development host; clean-machine installation, upgrade and uninstall acceptance have not been performed for this replacement.

Run the [manual checklist](ACCEPTANCE.md) on clean x64 Windows machines before distribution, including upgrades from the previous personal edition. Historical reports in VALIDATION.md and docs/phase-0-report.md describe the pre-migration framework and are not .NET 10 acceptance results.

The build produces an unsigned local installer. The application uses the MIT licence. Publisher identity, third-party asset rights, compiler licensing, signing and public release approval remain owner decisions. Nothing in the migration authorizes publication. The editable icon remains Assets/Viewer.svg; preserve the existing PNG/ICO sizes and transparency when updating it.
