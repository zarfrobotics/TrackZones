![TrackZones](docs/banner.png)

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-2b2d31?style=flat-square" alt="Windows 10 and 11">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.x-2b2d31?style=flat-square" alt=".NET Framework 4.x">
  <img src="https://img.shields.io/badge/license-GPL--3.0-d66a1f?style=flat-square" alt="GPL 3.0 license">
</p>

<p align="center"><b><a href="../../releases/latest">Download the latest release</a></b></p>

Hold **Right Ctrl** and your laptop trackpad becomes a control surface. Let go and it is a normal trackpad again.

## Controls

| Where you touch | What it does |
|---|---|
| Left edge | Screen brightness |
| Right edge | Volume |
| Bottom edge | Seek video back and forward |
| Top edge | Five buttons you choose |
| Middle | Draw a shape to run an action |

Swipe away from an edge to return to the menu.

## Shapes

| Shape | Default action |
|---|---|
| Circle (clockwise) | Task view |
| Tick | Snip area |
| Z | Notes |

Record your own on the **Gestures** page. Direction matters, and a shape that matches nothing does nothing.

## Features

- Assign apps and system actions to the top buttons and shapes
- Accent colors, themes, corner styles, overlay size and opacity
- Start with Windows
- Built-in updates from GitHub Releases

## Getting started

1. Download `TrackZones.exe` from [Releases](../../releases/latest) into its own folder.
2. Run it. Windows SmartScreen may warn you because the app is not code-signed.
3. Slide one finger around the edges of your trackpad to calibrate, then press Enter.

**Requires** Windows 10 or 11 and a precision touchpad. Brightness control depends on your screen supporting it.

## Build from source

Run `build.bat`. It uses the C# compiler included with .NET Framework 4, so there is nothing else to install.

## Privacy

Settings stay in `%APPDATA%`. The only network use is checking GitHub for updates, which you can switch off.

## License

TrackZones is free software under the [GNU General Public License v3.0](LICENSE). If you share a modified version, you must share its source under the same license.

## Credits

Made by **Zarf**. Inspired by ZincWolf Trackpad for Mac. TrackZones is an independent project and is not affiliated with it.
