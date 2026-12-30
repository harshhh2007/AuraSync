# AuraSync 3.1 development — Phase 37

The Windows WPF source lives in `src/AuraSync`. This repository is public; do not commit credentials or private material. The existing product README and release pages remain the public download entry points.

## Build and test
Push changes to main, or use **Actions → AuraSync Windows build and release → Run workflow**. Manual builds take a stable X.Y.Z version (default 3.1.0). Leave Publish unchecked until tested. Pushes to main build without publishing. The workflow runs mocked updater tests, publishes Windows x64 self-contained .NET 10, builds Inno Setup, and creates a SHA-256 sidecar. Download the successful installer's artifact and follow TESTING.md before releasing.

## Release
After testing, run the workflow with an unused stable version and Publish checked, or push the matching vX.Y.Z tag after testing. The GitHub Actions release job uses the same repository's built-in GITHUB_TOKEN (Contents: write); no separate personal token is necessary. It verifies the artifact and creates a draft before publishing both installer and checksum. It does not overwrite an existing release.

## Existing and future users
Install the first updater-enabled setup once. Later, AuraSync Settings → Software update can check/download/verify/install updates with approval. The app uses only the official release feed, refuses non-GitHub download hosts, validates asset size and SHA-256, and will not overwrite a debug or portable executable. It retains its existing per-user installer AppId and preferences. The checksum validates integrity, not publisher identity; no independent code signing certificate is configured. Do not bypass Windows security warnings.

See TESTING.md and VALIDATION.txt for validation status; the Linux preparation workspace did not run the Windows build or installer. Run the cloud build and complete Windows acceptance testing before publication.
