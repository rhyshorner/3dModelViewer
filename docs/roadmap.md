# 3D Model Viewer roadmap

The personal edition is now a .NET 10 WPF application for Windows x64. Its legacy .NET Framework 3.5 origins and separation work are preserved in the [historical Phase 0 report](phase-0-report.md); that report is not current release acceptance.

| Area | Current state / next step |
| --- | --- |
| Repository identity | Independent project, namespace and personal-edition installer established. |
| Framework migration | SDK-style .NET 10 migration implemented; retain current architecture and visual behavior. |
| Presentation | README, architecture and portfolio material available; expand screenshots using approved models. |
| Licensing | MIT licence approved by the owner and included in distribution output. Retain third-party attribution and confirm screenshot model rights before public reuse. See [licensing](licensing.md). |
| Validation | Existing import/render smoke gate available locally and in Windows CI. Resolve historical full-suite animation assertions and establish current complete-suite acceptance. |
| Distribution | Windows x64 installer v1.0.0 is available from <a href="https://www.rhyshorner.com/projects/3d-model-viewer" target="_blank" rel="noopener noreferrer">https://www.rhyshorner.com/projects/3d-model-viewer</a>, bundling the application and runtime. Complete clean-machine install, upgrade, coexistence and uninstall checks; decide signing. |
| Public release | `3DModelViewer-Setup-1.0.0.exe` is available through the website's download buttons. Website availability does not imply a GitHub Release or completed clean-machine acceptance. |
| Future development | Prioritise user needs after baseline acceptance; avoid structural changes solely for presentation. |

Publication permission does not establish rights to relicense every inherited file or redistribute all model assets. No adoption, performance or production-use claims are made.
