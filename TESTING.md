# Phase 36 validation and Windows acceptance testing

## Cloud workflow
- Run with Publish unchecked. Inspect updater-check test output; publish and Inno steps must succeed, and artifact must contain matching .exe/.exe.sha256 only.
- Use the test artifact to install on a Windows 10/11 x64 test machine. Close duplicate AuraSync processes normally before first installation.
- Existing 2.0.0 install should be upgraded rather than a second product (same AppId). Confirm About and Software update show build version.
- Check prior color, animation, transparency, music cover, lyrics, scoped presets, tray shortcuts, and FPS settings remain available.

## Real in-app update (after two compatible stable releases exist)
- Install version N with updater. Publish a tested version N+1 and confirm the automatic check or manual "Check for updates" reports it. No website visit needed.
- Click download, then cancel mid-transfer. Confirm version N still runs, no unverified installer starts.
- Start again and approve. Confirm progress, checksum check, visible Setup, normal app exit (including close-to-tray enabled), successful restart into version N+1. Confirm no duplicate tray icon.
- Verify settings, lyric styles, custom presets and edge lighting are preserved.
- Check offline behavior and retry. Check installed version N+1 reports no newer release. Try a debug build and confirm no installation starts.
- Bad checksum, wrong URL, oversized data, unexpected redirect, duplicate/missing assets: checked by test harness; verify no install prompt/launch on failure. Do not publish test/corrupt installers to the official public feed.
- Check Windows warnings normally; installer is unsigned unless a real signing certificate and signing process are added.

## Verification status
Static source/ZIP/XAML/YAML checks in this environment only. The included portable .NET mock tests and Windows WPF/installer build are intended to run in GitHub Actions; no .NET SDK or Windows installer compiler is available in the current workspace.
