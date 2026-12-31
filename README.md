# NagMe

**English** · [Русский](README.ru.md)

Lightweight Windows 11 desktop to-do & persistent nagging-reminder widget.

![Platform](https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows11)
![Framework](https://img.shields.io/badge/.NET-WPF-512BD4?style=flat-square&logo=dotnet)
![Mode](https://img.shields.io/badge/Offline-Local%20Data-2EA44F?style=flat-square)

## Features

- Desktop-pinned, floating, always-on-top, compact, and hover-reveal ghost modes with tray integration and optional Windows startup.
- Hierarchical tasks with drag-and-drop reordering and nesting, color tags, and click-to-expand notes.
- Completed tasks are struck through and archived at the end of the day; unfinished tasks automatically carry over.
- Persistent time and interval reminders with built-in or custom sounds, snooze, and quiet mode.
- Calendar scheduling, recurring rules, and a separate deferred list.
- Fluent 2 interface with light/dark/system themes, accent-tinted styling, and transparency controls.
- Local-first JSON storage with custom folder selection and backup export/import.

## Build & Run

```powershell
dotnet build NagMe.sln -c Release
dotnet run --project tests\NagMe.Tests -c Debug
.\src\NagMe.App\bin\Release\net11.0-windows\NagMe.exe
```

## Sync & Data

```powershell
git pull
git add -A
git commit -m "Describe your changes"
git push
```

> Tasks and settings are stored separately from the source code — you can point the data folder to any synced directory in Settings. Existing data from the previous name (*Napominalka*) is migrated automatically on first launch.
