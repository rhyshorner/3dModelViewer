# 3D Model Viewer roadmap

This independent personal edition derives from a legacy .NET Framework 3.5 WPF proof of concept named `3dViewer_3-5`. Publication permission has been obtained from the original organization. The personal edition is maintained separately; work here must not modify or upgrade the original edition. Publication preparation still requires an asset and licensing review.

| Phase | Scope |
| --- | --- |
| Phase 0 — Repository separation and project renaming | Establish `3dModelViewer`, namespace `ModelViewer`, separate installer identity, repository hygiene, and validation evidence. See [report](phase-0-report.md). |
| Phase 1 — Open-source publication preparation | Review ownership, licensing, dependencies, screenshots, sample data, private references, and publication metadata. Replace or remove unapproved assets before staging a public commit. Owner approval required to begin. |
| Phase 2 — Legacy baseline validation | Establish reproducible Debug/Release and CLR 2 x86/x64 and CLR 4 x64 results, resolve existing validation issues, and complete clean-machine acceptance. |
| Phase 3 — Modern .NET migration assessment | Assess WPF, AssimpNet/native compatibility, framework choices, risks, and migration effort. |
| Phase 4 — Migration to modern .NET | Migrate the approved baseline while preserving behavior and regression coverage. |
| Phase 5 — Codebase modernisation | Improve structure, maintainability, and tests with measurable behavior parity. |
| Phase 6 — Modern installer and deployment | Reassess packaging, prerequisites, signing, updates, architectures, and coexistence. |
| Phase 7 — CI/CD and GitHub automation | Automate builds, validation, security checks, and controlled release artifacts. |
| Phase 8 — Public release | Complete acceptance, approvals, release notes, and public distribution. |
| Phase 9 — Professional portfolio | Prepare approved screenshots, examples, technical explanations, and portfolio materials. |
| Phase 10 — Resume feature development | Resume prioritized features against the validated modern baseline. |

Phase 0 retains .NET Framework 3.5, AssimpNet 5.0.0-beta1, rendering, importing, geometry, navigation, scene exploration, explosion, measurements, and application appearance. No later phase, commit, push, or publication is authorized by completing Phase 0.
