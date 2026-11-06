# Himinn Workspace

Himinn Workspace（希敏工作空间）is a Windows-only desktop launcher. It replaces a
cluttered desktop with a single home grid that organizes application shortcuts by
custom tags, keeps the wallpaper visible, and is planned to grow into a workspace
for saved command snippets.

The English name comes from the Old Norse word *himinn* ("sky"); the Chinese name
希敏 consists of 希 ("hope") and 敏 ("agile, quick") and serves as the
transliteration of Himinn.

## Features

Current:

- Application home grid: add applications by drag and drop (`.exe` / `.lnk` /
  `.url`) or via the "Add" button. Icons are extracted through the Windows shell.
- Custom tags: assign any tags to each application and filter the grid through
  the tag chip bar. Applications without tags appear under 未分类 (Unclassified).
- Instant search by application name or path.
- One-click launch.
- Local persistence at `%LOCALAPPDATA%\HiminnWorkspace\apps.json`.
- Custom window: native Fluent window (non-transparent) with a 40px custom title
  bar. Title bar dragging, double-click maximize, edge resizing, system shadow
  and system animations are handled by the system through WindowChrome.
- Four theme modes: light / dark / follow-system / custom-background.
- Custom-background mode: control color scheme (light / dark / custom color),
  control background color (no transparency), page font, title bar solid overlay
  with adjustable opacity, and title bar font.
- Background board: solid color or wallpaper image (the wallpaper shows through
  when the content area is transparent; in image mode the content area uses a
  translucent veil for readability).
- Localization: all UI strings live in `Resources/Strings.zh-CN.xaml`; the
  application currently ships in Simplified Chinese.

Planned:

- Command snippet library: save CLI presets with template fields, pick and fill
  fields, then execute directly from the launcher.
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
    Helpers/                    settings, theme and palette management
    Views/                      home page, settings page
    Dialogs/                    tag editing dialog
    Styles/                     control styles (title bar, nav, chips, cards)
    Resources/                  localized strings
```

## Tech stack

- WPF on .NET 10
- WPF UI 4.x (Fluent controls and themes) plus custom resource dictionaries for
  the palette and the 40px title bar.

## License

MIT. See [LICENSE](LICENSE).
