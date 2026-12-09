# Changelog

Release versioning is defined in `ReleaseVersion.props`. The entries below describe verified repository history; they do not imply published GitHub releases.

## Unreleased

- Document the Windows x64 v1.0.0 installer download available from <a href="https://www.rhyshorner.com/projects/3d-model-viewer" target="_blank" rel="noopener noreferrer">https://www.rhyshorner.com/projects/3d-model-viewer</a>.
- Add a project landing page, architecture documentation and portfolio case study.
- Add Windows Release build and existing import/render smoke checks in GitHub Actions.
- Adopt the MIT licence and include it alongside third-party notices in build and publish output.
- Align the roadmap with the existing .NET 10 migration.

## Existing 1.0.0 development baseline

- `66babfa`: establish an independent application identity, personal-edition installer and repository separation.
- `d31ec18`: migrate the WPF application from .NET Framework to .NET 10, retain AssimpNet, adapt validation and publish a self-contained Windows x64 payload.

The baseline includes scene exploration, camera controls, rendering presets, exploded views, measurements and calibration. The v1.0.0 Windows x64 installer is available from <a href="https://www.rhyshorner.com/projects/3d-model-viewer" target="_blank" rel="noopener noreferrer">https://www.rhyshorner.com/projects/3d-model-viewer</a>. Clean-machine acceptance remains outstanding.
