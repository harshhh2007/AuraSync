<div align="center">

<img src=".github/assets/hero.png" alt="AuraSync Liquid Glass Edition" width="100%" />

# A U R A S Y N C

**See your music. Feel every beat.**

![Windows](https://img.shields.io/badge/Windows-x64-22D3EE?style=for-the-badge&logo=windows) ![Version](https://img.shields.io/badge/Version-1.0.0-A855F7?style=for-the-badge) ![.NET](https://img.shields.io/badge/.NET-10-6366F1?style=for-the-badge)

[**⬇ Download AuraSync**](../../releases/latest) · [Features](#experience) · [Installation](#installation) · [Report a bug](../../issues/new)

</div>

---

## Experience

Your desktop becomes a canvas for the music you love. AuraSync combines synchronized lyrics, kinetic typography and reactive edge lighting in a customizable Windows overlay.

| **14** lyrics styles | **20** lighting effects | **6** built-in presets |
| :---: | :---: | :---: |
| Intelligent typography | Seamless gradients | One-click personalization |

### Motion meets music

- **Kinetic lyrics** — synchronized words, expressive typography and procedural generative scenes.
- **Living borders** — Aurora Flow, Liquid Flow, Neon Pulse and more.
- **Liquid Glass** — a modern interface with universal color wheels and transparent overlays.
- **Your refresh rate** — selectable targets from 30 FPS to the detected display maximum.
- **Make it yours** — save, import and export profiles; switch by music metadata.
- **Stay in control** — system tray, global shortcuts and fullscreen protection.

<img src=".github/assets/wave.svg" width="100%" alt="Animated decorative audio waveform" />

## Installation

1. Open the [latest release](../../releases/latest).
2. Download `AuraSync_Setup_v1.0.0.exe` when available.
3. Run the installer and launch AuraSync.
4. Play music, select your effects and personalize your desktop.

The self-contained x64 build does not require a separate .NET SDK. Unsigned builds may trigger Windows SmartScreen. Download only from the official repository.

## Controls

| Shortcut | Action |
| --- | --- |
| Ctrl + Alt + A | Open AuraSync |
| Ctrl + Alt + L | Toggle lyrics |
| Ctrl + Alt + E | Toggle lighting |
| Ctrl + Alt + P | Pause effects |

## Technology

C# · .NET 10 · WPF · NAudio · Windows media sessions

## Current limitations

Lyrics availability depends on the track and provider. One target monitor is supported at a time. FPS settings are targets, not guaranteed measured frame rates; native WPF animations retain compositor timing. Generative visuals use procedural rules. Compatibility and performance vary by device.

## Roadmap

- [ ] Simultaneous multi-monitor effects
- [ ] Hardware-accelerated rendering improvements
- [ ] Custom animation creator
- [ ] Community preset sharing

## Feedback

Found a bug? [Open an issue](../../issues/new) with your Windows version, display refresh rate and reproduction steps. Remove personal information from logs before sharing.

---

<div align="center">

**AURASYNC** · Built for the love of music.

</div>
