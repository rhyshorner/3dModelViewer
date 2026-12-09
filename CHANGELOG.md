# Changelog

Release versioning is defined in `ReleaseVersion.props`. The entries below describe verified repository history; they do not imply published GitHub releases.

## Unreleased

- Add a project landing page, architecture documentation and portfolio case study.
- Add Windows Release build and existing import/render smoke checks in GitHub Actions.
- Adopt the MIT licence and include it alongside third-party notices in build and publish output.
- Align the roadmap with the existing .NET 10 migration.

## Existing 1.0.0 development baseline

- `66babfa`: establish an independent application identity, personal-edition installer and repository separation.
- `d31ec18`: migrate the WPF application from .NET Framework to .NET 10, retain AssimpNet, adapt validation and publish a self-contained Windows x64 payload.

The baseline includes scene exploration, camera controls, rendering presets, exploded views, measurements and calibration. Clean-machine acceptance and a public release remain outstanding.
