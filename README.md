# Himinn Workspace

**English** | [简体中文](README_zh.md)

![Home](docs/screenshot-home.png)
![Settings](docs/screenshot-settings.png)

A Windows desktop launcher: keep your frequently used programs in one clean grid. Collections, a task bar and command snippet assistance together form a complete desktop workbench.

- Version: v0.1.0-beta.1 (public beta)
- Requirements: Windows 10 / 11 (64-bit)
- Website: https://suzuyukicorridor.pages.dev/works/himinn-workspace/
- Repository: https://github.com/RimehueChimeball/himinn-workspace

## Distribution

Two forms are provided, with identical features:

| Form | Description |
|---|---|
| Installer (recommended) | Run the MSI setup (requires administrator rights); creates Start menu / desktop shortcuts and supports uninstalling from Settings. Data is stored in `%LOCALAPPDATA%\HiminnWorkspace\` |
| Portable (trial) | Unzip and run `HiminnWorkspace.App.exe` directly; no installation. Data is stored in the `data\` folder next to the exe — copy the folder to carry all configuration with you |

The single-file build bundles the .NET runtime, so neither form requires extra runtimes.

## Features

### Home grid
- Drop files in, or add instances from Settings; 256 px system icons are extracted automatically
- Collections: group programs by tag path (e.g. `Games/ACT`); the home page expands them level by level, with drag-and-drop ordering and nesting
- Swipe down on empty space to reveal search

### Task bar
- Pinned buttons (Home, Settings and designated shortcuts), reorderable by dragging
- Supported designated entries: Settings (this app), This PC, Control Panel, Recycle Bin

### Instance management
- Instances are shown in four categories: external instances, built-in components, custom instances (CLI commands) and system entries
- Batch import: scan a folder (recursive + extension filter + collapsible cards grouped by directory)
- List import: scan to produce a candidate list, filter it with AI, then import; agents can import automatically from the command line
- Instance history: records every object ever added, with checkbox-based import
- Custom icons, custom runners, tag filtering, multi-select batch operations

### CLI assistant
- Statement blocks: organize commonly used commands into reusable blocks and insert them with one click
- Horizontal collapsible accordion for categories, with nesting and drag-and-drop ordering
- Supports cmd / PowerShell (falls back to Windows PowerShell when pwsh is unavailable)
- Save the current command as an instance, appearing on the home page and in the instance list

### Appearance and settings
- Light/dark themes, accent color, custom color schemes (save/import)
- Wallpaper background (copied into the data directory; the copy is the fallback if the original is lost)
- Chinese and English UI; custom language files in the Lang folder hot-reload
- Close behavior: hide to tray / exit directly, with an optional confirmation prompt

### System integration
- Start with Windows (writes the current user registry, no admin rights needed)
- Global hotkey
- Create desktop / Start menu shortcuts
- Pin to the system taskbar (writes the pinned items folder; some systems require dragging manually)

### Startup and data
- Single-instance; launching again brings the running window to front
- Imported shortcuts and scripts are copied into the data directory, so they keep working after the originals are deleted
- Copies are synchronized at startup (new content from updated source files takes effect)

## Data directory

The data location depends on the distribution form:

| Form | Data directory |
|---|---|
| Installer | `%LOCALAPPDATA%\HiminnWorkspace\` |
| Portable | `data\` next to the exe (e.g. `D:\Tools\HiminnWorkspace\data\`) |

Directory contents:

| File / folder | Description |
|---|---|
| apps.json | Instance list |
| settings.json | Settings |
| cli.json | CLI statement blocks |
| instance-history.txt | Add history list |
| imports\ | Copies of imported shortcuts / scripts |
| icons\ | Icon cache |
| wallpaper\ | Wallpaper copy |
| schemes\ | Custom color schemes |

Settings → About opens the data directory in one click and supports exporting/importing data backups (zip). Installer and portable data are independent; to migrate, export a backup from Settings → About and import it in the other form.

## Usage

**Installer**

1. Run `HiminnWorkspace-Setup-0.1.0-beta.1-win-x64.msi` and finish the installation
2. Launch from the Start menu or the desktop shortcut
3. Uninstall: Settings → Apps → Himinn Workspace (the data directory is kept; delete it manually if desired)

**Portable**

1. Unzip to any folder
2. Double-click `HiminnWorkspace.App.exe`
3. To migrate, copy the whole folder (including `data\`)

The first launch shows a welcome page; after entering the home page, drop programs in or add them from the right-click menu.

## FAQ

- **Can I delete the desktop shortcut after importing a program?** Yes — shortcuts and scripts are copied into the data directory at import time, and the copies are used to launch.
- **A game shortcut fails to launch after import?** Make sure you import the `.lnk` shortcut itself (it preserves the full launch semantics). If the program must be started through a launcher, import the `.lnk` together with its launch parameters unchanged.
- **Pinning to the taskbar does not show up?** Windows offers no public API; the app writes into the user's pinned folder, and some systems require dragging the shortcut onto the taskbar manually.
- **Can the portable and installer versions share data?** Not by default (different data directories). Export a backup from Settings → About and import it in the other form.

## Build (developers)

Requires the .NET 10 SDK.

```powershell
dotnet build src/HiminnWorkspace.App/HiminnWorkspace.App.csproj
```

Publish the portable single file:

```powershell
dotnet publish src/HiminnWorkspace.App/HiminnWorkspace.App.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

Build the MSI setup (WiX Toolset v4+; install with `dotnet tool install --global wix`):

```powershell
# Publish to 发布\publish (output of the previous command), then run in the installer folder:
wix build -arch x64 -o ..\HiminnWorkspace-Setup-<version>.msi HiminnWorkspace.wxs
```

The setup installs per-machine into `Program Files\Himinn Workspace` (requires administrator rights) and creates Start menu and desktop shortcuts.

## License

This project is open source under the MIT License. See [LICENSE](LICENSE).
