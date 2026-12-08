# 3D Model Viewer for Windows

This is the independent personal edition. Setup and shortcuts use **3D Model Viewer (Personal)** to coexist with the legacy edition; the application window and icon retain **3D Model Viewer** branding. The stable personal AppId is `{7295A90E-1584-49A4-9743-A427B2F7E298}`. Do not reuse the legacy edition's identifier or installation folder. Setup refuses a folder containing the legacy executable.

See the [Phase 0 report](../docs/phase-0-report.md) for current validation limits. The older validation report describes the copied edition only.

3D Model Viewer installs for the current Windows user. Use the x86/x64 installer on a supported Windows 10 (including supported servicing editions) or Windows 11 installation. Setup defaults to %LOCALAPPDATA%\Programs\3dModelViewer-Personal and allows a different writable folder on first install. ARM64 is outside this release's architecture support.

## Install, update, or remove

1. Install .NET Framework 3.5 SP1 if Setup asks for it. On Windows 10 and Windows 11 versions where it is a Windows component, open **Turn Windows features on or off** and enable **.NET Framework 3.5 (includes .NET 2.0 and 3.0)**. On Windows 11 26H1 and later releases using the standalone distribution, use Microsoft's installer for the specific Windows version. Enabling or installing the framework may require an administrator. [Microsoft's .NET Framework 3.5 instructions](https://learn.microsoft.com/dotnet/framework/install/dotnet-35-windows-11)
2. Run 3DModelViewer-Setup-1.0.0.exe. Choose the optional desktop shortcut (selected by default) and Open with registration (clear by default). Setup also creates a Start menu shortcut. At the end of Setup you can select **Launch 3D Model Viewer**.
3. To upgrade or repair, close all running viewers and run the newer or same-version installer under the same Windows account. The stable application ID reuses the installation path and Installed Apps entry. Setup remembers the selected tasks. To remove an existing desktop shortcut after deselecting that task, delete the shortcut in Explorer.
4. To remove the application, close it and uninstall **3D Model Viewer (Personal)** from **Settings → Apps**. Uninstall removes the files, shortcuts, and Open with registry values installed by Setup. Existing user files and any settings stored in a user profile remain. This viewer currently keeps its view preferences in memory for each session.

The optional Open with registration adds a per-user choice for .glb, .gltf, .stl, and .obj. Windows still controls the default application for each extension. You can also launch the viewer directly with a quoted model path:

~~~powershell
& "$env:LOCALAPPDATA\Programs\3dModelViewer-Personal\3dModelViewer.exe" 'C:\Models\Floor Cabinet.glb'
~~~

## Build a release

Use an x64 Windows build machine with Visual Studio or Visual Studio Build Tools providing desktop WPF MSBuild targets and **.NET Framework 3.5 Development Tools**, .NET Framework 3.5 SP1 and 4.x, and Python 3 on PATH. A first build may need access to the NuGet package source. The regression harness needs an interactive Windows session for WPF and checks CLR 2 x86, CLR 2 x64, and CLR 4 x64.

Install **Inno Setup 6** using the official Inno Setup 6 download. This local evaluation build used 6.7.4, whose compiler reports non-commercial use only. Confirm the intended use and arrange a commercially licensed compiler build if applicable. [Inno Setup 6 downloads and licensing](https://jrsoftware.org/inno-setup/downloads)

From the project root in Windows PowerShell:

~~~powershell
.\Installer\Build-Release.ps1
~~~

The script locates MSBuild and ISCC in standard locations or on PATH. Use **-MSBuildPath** or **-InnoSetupPath** to supply the full executable path. Use **-Cabinet** with one or more local cabinet GLB paths to add the existing cabinet-specific checks. Use **-StageOnly** to build, validate, and stage the Windows payload while ISCC is unavailable. Staging runs are kept under artifacts\staging\<version>\<run-id>.

The release script restores and rebuilds into an isolated Release output directory, runs the existing regression suite, and compares the staged Assimp assemblies with the restored NuGet package. A successful run writes the installer and its .exe.sha256 file under artifacts\release\<version>\<run-id>. Each run has its own output directory. Staging and installers are ignored by Git.

To release a new version, change the three numeric components of **ReleaseVersion** in [ReleaseVersion.props](../ReleaseVersion.props) and rerun the release script. The product and installer version use the three components. Assembly and assembly file versions add a trailing .0. Keep the installer AppId stable for upgrades.

## Runtime and redistribution

The Windows payload contains the AnyCPU viewer executable, the .NET 3.5 build of AssimpNet, and the native Assimp binaries under runtimes\win-x86\native and runtimes\win-x64\native. WPF resources and the app icon are embedded. The current executable ships without a CLR startup configuration file. A future build-supplied executable configuration file will travel with the executable.

The normal executable uses CLR 2 activation and requires .NET Framework 3.5 SP1. The test harness also runs the viewer assembly on the CLR 4 x64 host by configuring the **test executable**. The AssimpNet loader chooses the native library for the viewer's process architecture.

The package's original MIT and BSD 3-Clause notices are copied verbatim from AssimpNet's NuGet package into Third-Party-Notices.txt. Include that file with redistributed binaries. The Windows native libraries in AssimpNet 5.0.0-beta1 import only KERNEL32.dll, and neither has a delay-import table. A Visual C++ Redistributable is unnecessary for those binaries. Recheck imports and notices when updating AssimpNet. [AssimpNet package](https://www.nuget.org/packages/AssimpNet/5.0.0-beta1)

The editable icon is [Viewer.svg](../Assets/Viewer.svg). When changing it, regenerate the 128-pixel PNG and the ICO, preserving the 16, 24, 32, 48, 64, 128, and 256-pixel frames and transparency.

## Release ownership and signing

Confirm the publisher identity, copyright holder and notice, application licensing terms, and signing identity with the owner before public distribution. The local build leaves those fields unspecified and produces an unsigned installer. Windows SmartScreen may show a reputation warning. For a signed release, use an owner-approved code-signing certificate and timestamp service. Integrate signing of the viewer and Inno Setup's signed-uninstaller option before compiling the final Setup. Record the SHA-256 after signing the final distributable. [Microsoft SignTool](https://learn.microsoft.com/windows/win32/seccrypto/signtool)

Follow the [manual acceptance checklist](ACCEPTANCE.md) on clean Windows VMs before distribution. See the [validation report](VALIDATION.md) for the development-machine results.
