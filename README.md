<div align="center">

<img src="docs/assets/logo.png" width="84" alt="NagMe logo" />

# NagMe

**English** · [Русский](README.ru.md)

Lightweight Windows 11 desktop to-do & persistent nagging-reminder widget.

[![Platform](https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows11)](https://github.com/Sirendil/NagMe)
[![Framework](https://img.shields.io/badge/.NET%2011-WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![Build & Test](https://github.com/Sirendil/NagMe/actions/workflows/build.yml/badge.svg)](https://github.com/Sirendil/NagMe/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/Sirendil/NagMe?style=flat-square&color=2EA44F)](https://github.com/Sirendil/NagMe/releases/latest)
[![License](https://img.shields.io/github/license/Sirendil/NagMe?style=flat-square)](LICENSE)

<img src="docs/screenshots/hero-skins.png" alt="NagMe skin showcase — Fluent 2 Dark, Parchment Craftbook Light, Starlight Night" />

</div>

## Features

- **Flexible widget modes:** Desktop-pinned, floating, always-on-top, position lock, compact tasks-only mode, and 0% hover-reveal ghost mode with optional Windows startup and global hotkey (`Ctrl + Win + Alt + Space`).
- **Tasks & hierarchy:** Up to 2 subtask levels with smooth accordion animation, drag-and-drop reordering and nesting, color-coded cards, priority stars, and in-place note expansion.
- **Persistent reminders:** One-time, interval, and time+interval nagging alarms with missed-alert coalescing, snooze buttons, synthesized or custom sounds, and quiet mode.
- **Scheduling & workflow:** Header calendar popup, future dates, recurring rules (daily, weekly, monthly, yearly) with subtask templates, searchable deferred backlog, daily archiving, and automatic carryover.
- **Skins & styling:** Built-in **Fluent 2** plus 5 cozy themes (**Parchment Craftbook**, **Sakura Craftbook**, **Mint Breeze Craftbook**, **Lavender Cloud Craftbook**, **Starlight Night**), custom & URL-loaded JSON skins, background images, and custom fonts/sizes.
- **Consistent Fluent 2 UI:** Rounded menus, system tray integration, tooltips, calendar, and dropdowns matched to your active theme or skin.
- **English & Russian:** Defaults to English (automatically switches to Russian when the Windows region is Russia), with live switching in Settings.
- **Local-first & offline:** Zero external dependencies, JSON storage with custom folder selection, and backup export/import.

## Gallery

<details>
<summary><b>View more screenshots</b> (notes, Craftbook skins, compact mode, tabs, editor, settings & menus)</summary>

<p align="center">
  <img src="docs/screenshots/main-fluent-dark.png" alt="In-place note expansion and inline subtask bar" /><br/>
  <img src="docs/screenshots/skins-craftbook-variants.png" alt="Craftbook pastel skin variants" /><br/>
  <img src="docs/screenshots/compact-and-popups.png" alt="Compact mode, Fluent 2 calendar, and quick color picker" /><br/>
  <img src="docs/screenshots/tabs-overview.png" alt="Plan, Deferred, and Archive tabs" /><br/>
  <img src="docs/screenshots/editor-and-alarm.png" alt="Task editor and persistent alarm popup" /><br/>
  <img src="docs/screenshots/settings-all-tabs.png" alt="All four Settings tabs" /><br/>
  <img src="docs/screenshots/menus-fluent2.png" alt="Fluent 2 task context menu and system tray menu" /><br/>
  <img src="docs/screenshots/main-russian.png" alt="Russian interface preview" />
</p>

</details>

## Download

Grab the latest Windows build from **[Releases](https://github.com/Sirendil/NagMe/releases/latest)**:

- **`NagMe-v1.0.0-win-x64-portable.zip`** — self-contained portable build, no .NET installation needed.
- **`NagMe-v1.0.0-win-x64-slim.zip`** — lightweight build (requires .NET 11 Desktop Runtime).

Unzip anywhere and run `NagMe.exe`. Existing data from *Napominalka* migrates automatically on first launch.

## Custom Skins

Open **Settings → Skins → From URL...** and paste any NagMe skin JSON link to try community themes.
Try the example skin: [`docs/examples/retro-sunset-skin.json`](docs/examples/retro-sunset-skin.json).

## Build from Source

```powershell
dotnet build NagMe.sln -c Release
dotnet run --project tests\NagMe.Tests -c Debug
.\src\NagMe.App\bin\Release\net11.0-windows\NagMe.exe
```

## License

Released under the [MIT License](LICENSE). See [CHANGELOG.md](CHANGELOG.md) for version history.
