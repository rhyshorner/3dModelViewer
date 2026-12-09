# 3D Model Viewer roadmap

The personal edition is now a .NET 10 WPF application for Windows x64. Its legacy .NET Framework 3.5 origins and separation work are preserved in the [historical Phase 0 report](phase-0-report.md); that report is not current release acceptance.

| Area | Current state / next step |
| --- | --- |
| Repository identity | Independent project, namespace and personal-edition installer established. |
| Framework migration | SDK-style .NET 10 migration implemented; retain current architecture and visual behavior. |
| Presentation | README, architecture and portfolio material available; expand screenshots using approved models. |
| Licensing | MIT licence approved by the owner and included in distribution output. Retain third-party attribution and confirm screenshot model rights before public reuse. See [licensing](licensing.md). |
| Validation | Existing import/render smoke gate available locally and in Windows CI. Resolve historical full-suite animation assertions and establish current complete-suite acceptance. |
| Distribution | Self-contained win-x64 publish and Inno Setup retained. Complete clean-machine install, upgrade, coexistence and uninstall checks; decide signing and release approval. |
| Public release | No push, remote tag or release is implied by preparation work. |
| Future development | Prioritise user needs after baseline acceptance; avoid structural changes solely for presentation. |

Publication permission does not establish rights to relicense every inherited file or redistribute all model assets. No adoption, performance or production-use claims are made.
