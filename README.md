# Himinn Workspace

Himinn Workspace（希敏工作空间）is a Windows-only desktop workspace launcher. It
replaces a cluttered desktop with a single home grid that organizes application
shortcuts by custom tags, keeps the wallpaper visible, and evolves into a
workspace for saved command snippets.

The English name comes from the Old Norse word *himinn* ("sky"); the Chinese name
希敏 carries the meaning "hope" (希) and is a transliteration of Himinn.

## Features

Current:

- Application home grid: add applications by drag and drop (`.exe` / `.lnk` /
  `.url`) or via the "Add" button. Icons are extracted through the Windows shell.
- Tag sidebar: define custom tags for each application and filter the grid.
  Applications without tags appear under 未分类 (Unclassified).
- Instant search by application name or path.
- One-click launch.
- Local persistence at `%LOCALAPPDATA%\HiminnWorkspace\apps.json`.

Planned:

- Command snippet library: save CLI presets with template fields, pick and fill
  fields, then execute directly from the workspace.
- Workspace pages and layout presets.
- Plugin system for custom cards and panels.
- Portable release and GitHub Releases distribution.

## Requirements

- Windows 10 (1809+) or Windows 11
- .NET 10 SDK for building; .NET 10 Desktop Runtime for running

## Build and run

```powershell
dotnet build
dotnet run --project src/HiminnWorkspace.App
```

## Project structure

```text
src/
  HiminnWorkspace.App/          WPF application
    Models/                     data models
    Services/                   shell icon extraction, launching, persistence
    Dialogs/                    tag editing dialog
```

## Tech stack

- WPF on .NET 10
- WPF UI 4.x (Fluent theme, Mica backdrop)

## License

MIT. See [LICENSE](LICENSE).

## 中文说明

希敏工作空间是一个仅支持 Windows 的桌面工作空间启动器：以网格主页集中管理应用
快捷方式，支持拖入添加、图标自动提取、标签分类与即时搜索。规划中的核心功能是
命令片段库（保存 cmd / pwsh 命令，带自定义字段拼接，点击即用）。
