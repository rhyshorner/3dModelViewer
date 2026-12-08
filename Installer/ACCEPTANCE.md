# Manual Windows release acceptance

For the personal edition, verify **3D Model Viewer (Personal)** shortcuts and Installed Apps entry under `%LOCALAPPDATA%\Programs\3dModelViewer-Personal`. Install alongside the legacy edition in a disposable VM. Confirm that a legacy install folder is rejected, both applications can run, personal upgrades retain only the personal registration, and personal uninstall preserves the legacy files, shortcuts, mutex, uninstall entry, and Open with values. Keep original application settings unchanged. Check both uninstall orders and repeat with Open with selected and cleared. These coexistence checks remain pending after Phase 0.

Run on clean snapshots with a standard user and no Visual Studio, SDK, Python, Assimp, or developer search paths. Use supported x64 Windows 10 and Windows 11 versions, plus x86 Windows 10 on supported servicing editions. Record OS build, account permissions, installed prerequisites, installer checksum, result, and evidence for each run.

- [ ] Verify the installer SHA-256 against its companion file. Check the expected signature and Windows publisher or SmartScreen prompt.
- [ ] With .NET Framework 3.5 absent and 4.x available, launch Setup. Confirm it explains the .NET 3.5 prerequisite and exits. Verify the Windows feature remains unchanged. Follow the instructions for the tested OS, enable or install 3.5, and rerun Setup.
- [ ] Verify the modern wizard, optional launch, install path selection, and per-user installation without an elevation prompt once .NET 3.5 is present.
- [ ] Check the default install path and repeat in a custom writable directory with spaces. Confirm the package contents match the release payload.
- [ ] Verify the desktop shortcut is selected by default and that clearing it on a fresh install leaves no desktop shortcut. Check both Start menu and desktop shortcuts launch the viewer.
- [ ] Check icons in Explorer at small and extra-large sizes, in Setup and Uninstall, in Installed Apps, on the window and taskbar, and in Help → About. Confirm About shows the release version, framework, rendering information, and Assimp acknowledgements.
- [ ] From an unrelated working directory, launch the installed EXE with one quoted cabinet GLB path containing spaces. Confirm the named model and geometry appear. Open an ASCII or binary STL. Verify native library resolution using the matching x86 or x64 path on each OS.
- [ ] For GLB, confirm X-Ray rendering and transparency, explode/reassemble the cabinet, and measure a known dimension. For STL, confirm geometry and measurement tools. Check glTF with a companion buffer and OBJ with an MTL file.
- [ ] Install with the Open with box cleared and confirm Setup adds no association. Repeat with Open with selected and verify all four formats appear as choices while existing default applications still open the files. Test Open with on a file path containing spaces.
- [ ] With the viewer running, start a reinstall and an uninstall. Confirm the prompt allows you to cancel and waits for the viewer to close before replacing or removing files.
- [ ] Reinstall the same version and then upgrade with a higher version built from ReleaseVersion.props. Confirm one Installed Apps entry, the original path, the updated version, and the remembered shortcut and Open with choices.
- [ ] Uninstall. Verify the viewer files, shortcuts, registration, and its Open with entries are removed. Check that a model and a test file you created in the install directory still exist, and that any user-profile files and other application associations are retained.
