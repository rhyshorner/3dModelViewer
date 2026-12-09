> Historical validation of the original copied edition, before Phase 0 renaming. These results and artifact hashes do not validate the personal edition. See [Phase 0 report](../docs/phase-0-report.md).

# 3D Model Viewer 1.0.0 validation

Validation ran on December 8, 2026, on the existing Windows 10 22H2 x64 development machine, build 19045, with .NET Framework 3.5 SP1 and 4.8 installed. The release compiler was Inno Setup 6.7.4, extracted to a temporary directory from its Authenticode-verified download. The resulting installer is unsigned.

| Check | Development-machine result |
| --- | --- |
| Debug and isolated Release rebuilds | Passed. Visual Studio MSBuild built the AnyCPU .NET Framework 3.5 WPF application. Its PE metadata reports product and file description *3D Model Viewer*, product version 1.0.0, and assembly and file versions 1.0.0.0. |
| Existing regression suite | Passed in both configurations on CLR 2 x86, CLR 2 x64, and CLR 4 x64. Coverage includes Assimp formats and sidecars, failed imports, missing native diagnostics, X-Ray, exploded views, and measurement tools. |
| Cabinet-specific optional regression | a private cabinet GLB imported with 11 meshes. X-Ray, feature edges, and the explosion sweep passed. The existing fixture-specific point-to-point capture assertion failed with this cabinet. The capture code expects tagged door and side components with specific fixture tags, while the supplied fixture uses a different component naming convention. The fixture-specific measurement run remains open. |
| Payload and native dependencies | Passed. The Windows payload matched the Release allowlist and the three Assimp binaries matched the restored package. The x86 and x64 native DLLs had the expected PE machine types, each had a single KERNEL32.dll import, and neither had delay imports. The Release output used the executable's default CLR startup policy. |
| Per-user setup and shortcuts | Passed. An Explorer-launched install logged *User privileges: None*, selected HKEY_CURRENT_USER, and used the default Local AppData path. Desktop and Start menu shortcuts each launched the installed viewer. A second path containing spaces also worked, and a separate fresh install respected a cleared desktop task. |
| Installed viewer, command line, and About | Passed for a private cabinet GLB and ASCII STL. Both model paths and the installation path contained spaces. The viewer launched from another working directory and displayed each model in its status bar. The process loaded CLR 2 and the installed runtimes\win-x64\native\assimp.dll. Help â†’ About displayed 1.0.0. |
| Icon and branding resources | Visually inspected each source ICO size and verified the 16, 24, 32, 48, 64, 128, and 256 pixel resources in Setup, the installed viewer, and Uninstall. Setup's manifest declares asInvoker. |
| Open with | Verified that a fresh default setup left registrations absent. A same-version reinstall with the task selected added all four per-user Open with registry entries and a command quoting both paths. Upgrade retained the entries. Uninstall removed the viewer's entries and left the Windows default handlers as found. The Explorer Open with chooser itself remains a manual check. |
| Reinstall, upgrade, and uninstall | Passed. In silent tests, both Setup and Uninstall aborted while the viewer held its mutex. An isolated 1.0.1 test installer upgraded 1.0.0 in place under the same per-user registration. Uninstall removed the installed files, shortcuts, and registration and preserved a model and text file created in the installation directory. The current viewer has session-only preferences, so there was no persisted preferences file to test. |
| Packaging paths | Inno compilation and independent SHA-256 verification passed. A staging-only run succeeded and an invalid compiler path failed with a missing-prerequisite message. |

## Release artifact

- artifacts/release/1.0.0/5c938a502ccf48a28a8d3dc4f73dba2f/3DModelViewer-Setup-1.0.0.exe
- Size **5,498,082 bytes**
- SHA-256 **80a05dad7d9d0c961d1a6db763ef04ec9a772fd2e3917657e38a2b894a6859da**

## Remaining acceptance

Run the [manual checklist](ACCEPTANCE.md) on clean x86 and x64 Windows machines or VMs. The development machine tests did not exercise an actual x86 Windows install, Windows 11, the missing-.NET prerequisite screens, SmartScreen reputation, or visual inspection of the interactive Setup and Uninstall wizards. The clean-machine pass should also cover shell presentation of Open with, Installed Apps and taskbar icons at different DPI settings, optional post-install launch, and manual cabinet measurements against known dimensions. Owner confirmation is pending for viewer publishing metadata, app licensing, and signing.
