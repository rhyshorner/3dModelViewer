# Phase 0 completion report

Date: 8 December 2026. Scope: repository separation and project identity only.

## Repository safety

Before edits, Git confirmed the root as `C:\Users\IT2\source\repos\rhyshorner\3dModelViewer` and the sole configured remote as `https://github.com/rhyshorner/3dModelViewer.git` for fetch and push. Branch `main` has no commits; all supplied source files were untracked. Only this checkout's `.git` directory was found, with no nested repositories. No original repository was opened or modified. Source changes were restricted to this personal checkout; test scratch files also used the Windows temporary directory.

Copied Team Foundation bindings were found in the solution and project, together with two source-control sidecars. They have been removed from this checkout. The personal Git configuration was retained. Nothing was staged, committed, pushed, uploaded, or published, and Phase 1 has not begun.

## Identity and files

| Item | Copied identity | Personal identity |
| --- | --- | --- |
| Solution | `3dViewer_3-5.sln` | `3dModelViewer.sln` |
| Main project | `3dViewer_3-5.csproj` | `3dModelViewer.csproj` |
| Assembly / executable | `3dViewer_3-5` / `3dViewer_3-5.exe` | `3dModelViewer` / `3dModelViewer.exe` |
| Root / C# namespace | `_3dViewer_3_5` | `ModelViewer` |
| Application display name | `3D Model Viewer` | `3D Model Viewer` |

The solution and project are the only renamed source files. Removed copied metadata: `3dViewer_3-5.csproj.vspscc` and `3dViewer_3-5.vssscc`. Project and solution GUIDs remain stable within this independent repository; they are not installer identifiers.

Updated references:

- Solution project name/path; project root namespace and assembly name; removed project and solution TFS bindings.
- All application C# namespace declarations, including every MainWindow partial, geometry, scene, explosion, measurement, App, and About classes.
- `App.xaml`, `MainWindow.xaml`, and `AboutWindow.xaml` class declarations; the assembly-qualified Light/Dark theme URI in `MainWindow.xaml.cs`.
- `Properties/Resources.Designer.cs` namespace and ResourceManager base name, and `Properties/Settings.Designer.cs` namespace. Their generator inputs remain valid under the renamed project root namespace.
- Test imports and reflection type names in `Tests/ViewerValidation.cs` and `Tests/MeasurementValidation.cs`; executable references in `Tests/Run-Validation.ps1`.
- Project/executable references in `Installer/Build-Release.ps1`; installer payload, identities, paths, shortcuts, associations, documentation, and acceptance checklist.
- New identity regression assertions cover the assembly/namespace, manifest ResourceManager, embedded icon, and About version/resources.

Assembly title, description, product, company, version attributes, and release version already matched the requested display identity and were preserved. No application config file or separate test project exists. The original generated settings file is empty; application preferences are currently session-only, with no settings migration or shared mutable store. The new executable and settings namespace separate future default .NET settings identity from the original.

Source comparison against a pre-edit snapshot verified that application C#/XAML changes consist solely of namespace, theme assembly URI, and installer mutex identity substitutions. Framework `v3.5`, AssimpNet `5.0.0-beta1`, algorithms, rendering, importing, interaction, appearance, assembly metadata, fixture generator, themes, and all three branding source assets were preserved.

## Installer separation

| Item | Personal edition |
| --- | --- |
| Stable AppId | `{7295A90E-1584-49A4-9743-A427B2F7E298}` |
| Runtime / Setup mutex | `3dModelViewer.Personal.{7295A90E-1584-49A4-9743-A427B2F7E298}` |
| Default installation | `%LOCALAPPDATA%\Programs\3dModelViewer-Personal` |
| Installed Apps / shortcut names | `3D Model Viewer (Personal)` |
| Open with ProgID | `3dModelViewer.Personal.Model.7295A90E` |
| Executable | `3dModelViewer.exe` |

The copied AppId was `{E4DD2F15-24DB-43C0-BADB-014C67DFB5EC}`; it is not reused. Keep the new AppId stable for subsequent personal-edition upgrades. The different AppId separates uninstall registration and remembered installation/task state. Separate paths, shortcut names, mutex, and association values avoid collisions with the legacy edition. Setup additionally refuses a destination containing `3dViewer_3-5.exe`.

Associations remain optional and per-user. Only this edition's ProgID and named OpenWithProgids values are created or removed; Windows default handlers are not assigned. The application title, icon, and executable product description intentionally remain the same branding. Windows may therefore present similarly named application choices or taskbar windows; distinguish editions by shortcut suffix, executable path, and personal Installed Apps entry. No legacy settings, files, or registration are migrated or deleted.

## Repository hygiene and Phase 1 inventory

`.gitignore` now covers nested build outputs and IDE caches, installer output, artifacts, test results, Python caches, temporary/backup files, source-control sidecars, user settings, local environment files, and local tool/credential directories. Existing copied `bin`, `obj`, and `artifacts` remain local and ignored; they include stale legacy binaries, installer packages, and staged payloads that must not be mistaken for renamed release artifacts.

`Screenshots/` contains copied cabinet model renders, model/component labels, and measurement evidence. A representative image was inspected and confirms model-specific information. All screenshots are held out of Git by an explicit ignore rule pending Phase 1 ownership/confidentiality review. Preserve them locally for now; replace with synthetic or explicitly approved public models before publication. No copied model source files were found among the source inventory; generated synthetic test fixtures are produced locally by `Tests/fixtures.py`.

Phase 1 must also review cabinet examples and historical model identifiers in `Installer/VALIDATION.md` and optional cabinet capture code in the tests, verify rights to the retained icon assets and source, choose the source license and publisher/copyright metadata, and review third-party notices/compiler licensing. Historical validation is now explicitly labeled as predating Phase 0. Permission to publish the project does not establish that each copied model screenshot is approved for public distribution. No potentially confidential assets have been committed or uploaded.

## Validation

Host: Windows 10 x64, build 19045; Visual Studio 18 Community MSBuild; .NET Framework 3.5/CLR 2 and CLR 4 available. Local evidence and temporary diagnostic harnesses are under ignored `artifacts/phase0/`.

| Check | Result |
| --- | --- |
| Original Debug rebuild | Passed before edits. |
| Renamed Debug and Release solution rebuilds | Passed, producing `3dModelViewer.exe`. Both retain pre-existing NU1900: the NuGet vulnerability service index was unreachable. Restore/build succeeded using available dependencies; vulnerability data was not verified. |
| Canonical regression runner, both configurations | Failed at `camera settles and unsubscribes` on its first CLR 2 x86 target, as it did before edits. |
| Each existing CLR target run independently | CLR 2 x86, CLR 2 x64, and CLR 4 x64 all reproduced the same camera assertion in original Debug and renamed Debug/Release. A temporary harness continued between targets without changing checked-in fail-fast behavior. |
| Supplemental baseline comparison | Bypassing the earlier smooth-navigation function exposed `camera and reversed explosion settle and release rendering` in the original Debug code on all three targets. The renamed application reproduced it. These are observed baseline failures; their underlying cause was not fixed or conclusively diagnosed in Phase 0. |
| Remaining coverage | In temporary diagnostic copies only, bypassing the smooth-navigation function and that one explosion-settling assertion let all three targets finish successfully in both Debug and Release. This exercised imports/sidecars and failures, scene exploration, presets/transparency, geometry, explosion grouping/restoration/picking, measurement snapping/angles/units/pins/exploded references, and cleanup. These partial diagnostic runs are not full regression passes. Checked-in assertions were retained. |
| Rename-specific checks | Passed in all six configuration/CLR combinations: namespace/assembly identity, manifest resources, application icon, About resources/version. Both theme pack URIs and all rendering presets passed before the baseline failure. |
| Missing native dependency diagnostic | Passed in the independent matrix runs using the existing CLR 2 x86 negative test. |
| Native dependency integrity | AssimpNet.dll and x86/x64 native assimp.dll in Release output matched SHA-256 values of the restored package files. |
| Real executable startup / command line | Passed from an unrelated working directory with a generated GLB in a path containing spaces. UI Automation found `3D Model Viewer` and the status text showing mixed.glb, 2/2 visible meshes, 12 vertices, and 4 triangles. Loaded modules included CLR 2 x64 and this output's runtimes/win-x64/native/assimp.dll. The personal mutex existed; the application closed cleanly. |
| Branding | ICO, PNG, SVG, and assembly display metadata match the copied baseline byte-for-byte. Embedded window/About icon loading passed; no fresh visual shell/DPI acceptance was performed. |
| Installer configuration / compilation | Reviewed personal AppId, mutex, paths, shortcuts, registry ownership, command quoting, legacy-folder guard, and uninstall scope. Inno Setup 6.7.4 compilation passed against an isolated allowlisted payload. This local unsigned diagnostic installer is ignored and is not an approved release. |
| Installer execution | Blocked before installation: the tool session's Windows shell-folder lookup failed to expand localappdata (SHGetFolderPath 0x80070002). A workspace legacy-executable sentinel remained unchanged, but execution did not reach the destination guard, so this is not a guard pass. Full install/upgrade/uninstall and simultaneous-edition acceptance remain pending in an interactive session or VM. |
| Release pipeline | The unchanged regression gate prevents a validated release/staging run while baseline tests fail. Direct installer compilation above checked configuration only and did not bypass that gate in the release script. |

Useful local evidence: `baseline-debug.log`, `debug.log`, `release.log`, `baseline-matrix.log`, `debug-matrix.log`, `release-matrix.log`, `baseline-supplemental.log`, `supplemental-remaining.log`, `debug-supplemental-remaining.log`, `startup.log`, `installer-compile.log`, `installer-guard.log`, and `source.diff`. The pre-edit snapshot and diagnostic copies are also ignored. Do not publish these raw local records without reviewing their paths and copied content.

## Remaining risks and decision

No newly introduced application regression was observed. Full regression acceptance remains incomplete because of the two reproduced baseline animation assertions; smooth-navigation coverage beyond its first failure is not claimed. Optional private cabinet fixture checks were not run; the historical fixture/component-name mismatch remains unresolved. Interactive installer coexistence, both uninstall orders, upgrades, actual Open with presentation, clean x86/x64 machines, and shell icons remain acceptance work in [the checklist](../Installer/ACCEPTANCE.md). Installer execution is additionally blocked by this tool session's shell-folder environment.

**GO recommendation for Phase 1 review and publication preparation, subject to owner approval.** The repository and identity separation are in place, and the remaining issues are documented inputs to preparation and baseline validation. This is not approval to commit or publish, and not a claim of a green regression or release gate. Phase 2 must establish full baseline acceptance before migration or release.

Recommended commit message after owner approval and review of the complete initial file set:

`chore: establish independent 3dModelViewer identity and installer`

Because this repository has no existing commits, a future commit would be an initial snapshot, not a tracked rename-only patch. Review its entire staged content and exclusions before committing.
