using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Models;
using HiminnWorkspace.App.Services;

namespace HiminnWorkspace.App.Views;

/// <summary>设置页实例管理部分（partial）：列表加载、筛选、多选、添加/编辑/删除、历史导入、数据副本。</summary>
public partial class SettingsPage
{
    private readonly DispatcherTimer _instanceSearchTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private bool _typeFilterEnabled;
    private string _typeFilterExtension = string.Empty;
    private bool _multiSelect;

    private void LoadInstances()
    {
        _instanceItems.Clear();
        _customItems.Clear();
        _systemItems.Clear();
        foreach (var saved in Storage.Load())
        {
            var isCliCommand = string.Equals(saved.Extension, "cli", StringComparison.OrdinalIgnoreCase);
            var isSystem = string.Equals(saved.Extension, "system", StringComparison.OrdinalIgnoreCase);
            var missing = !isCliCommand && !isSystem &&
                          !System.IO.File.Exists(saved.ExecutablePath) &&
                          !System.IO.Directory.Exists(saved.ExecutablePath);
            var isExternal = !isCliCommand && !isSystem;
            var item = new AppItem
            {
                Name = AppImportService.NormalizeDisplayName(saved.Name, saved.SourcePath),
                ExecutablePath = saved.ExecutablePath,
                SourcePath = saved.SourcePath,
                PrimaryTag = saved.PrimaryTag,
                CustomIconPath = saved.CustomIconPath,
                CustomRunner = saved.CustomRunner,
                Extension = saved.Extension,
                TargetString = saved.TargetString,
                FileMissing = missing,
                ShowSaveAsCommand = missing && !string.IsNullOrWhiteSpace(saved.TargetString),
                ShowSelection = _multiSelect && isExternal,
                Icon = null,
            };

            // 图标后台提取（仅文件类实例；CLI 指令与系统入口无文件图标）
            if (isExternal)
            {
                var iconPath = saved.ExecutablePath;
                var customIconPath = saved.CustomIconPath;
                _ = Task.Run(() =>
                {
                    var icon = !string.IsNullOrWhiteSpace(customIconPath)
                        ? IconExtractor.GetCustomIcon(customIconPath) ?? IconExtractor.GetIcon(iconPath)
                        : IconExtractor.GetIcon(iconPath);
                    if (icon is not null)
                    {
                        Dispatcher.BeginInvoke(() => item.Icon = icon);
                    }
                });
            }

            foreach (var tag in saved.Tags)
            {
                item.Tags.Add(tag);
            }

            if (isCliCommand)
            {
                _customItems.Add(item);
            }
            else if (isSystem)
            {
                _systemItems.Add(item);
            }
            else
            {
                _instanceItems.Add(item);
            }
        }

        BuildFilterBar();
        ApplyInstanceFilter();
    }

    private void SetBuiltInTools()
    {
        InstanceListBuiltIn.ItemsSource = new List<BuiltInTool>
        {
            new(Loc("Nav_Home"), "\uE80F", "Home"),
            new(Loc("Nav_Settings"), "\uE713", "Settings"),
            new(Loc("Instance_Cli"), "\uE756", "Cli"),
        };
    }

    /// <summary>保存全部实例（外部 + 自定义 + 系统入口），避免编辑自定义实例时丢失其余分类。</summary>
    private void SaveAllInstances()
    {
        Storage.Save(_instanceItems.Concat(_customItems).Concat(_systemItems));
    }

    private void BuildFilterBar()
    {
        var chips = new List<FilterChip>
        {
            new()
            {
                Key = "primary",
                Label = string.IsNullOrWhiteSpace(_primaryFilter) ? "/*" : _primaryFilter,
                Enabled = !_disabledChips.Contains("primary"),
            },
        };

        foreach (var tag in _filterTags)
        {
            chips.Add(new FilterChip
            {
                Key = "tag:" + tag,
                Label = tag,
                Enabled = !_disabledChips.Contains("tag:" + tag),
            });
        }

        FilterChipBar.ItemsSource = chips;
    }

    private void ApplyInstanceFilter()
    {
        IEnumerable<AppItem> items = _instanceItems;

        if (!string.IsNullOrWhiteSpace(_instanceSearch))
        {
            items = items.Where(i =>
                i.Name.Contains(_instanceSearch, StringComparison.OrdinalIgnoreCase) ||
                i.ExecutablePath.Contains(_instanceSearch, StringComparison.OrdinalIgnoreCase));
        }

        if (!_disabledChips.Contains("primary") && !string.Equals(_primaryFilter, "/*", StringComparison.Ordinal))
        {
            items = items.Where(i => MatchesPrimaryFilter(i.PrimaryTag, _primaryFilter));
        }

        foreach (var tag in _filterTags)
        {
            if (_disabledChips.Contains("tag:" + tag))
            {
                continue;
            }

            items = items.Where(i =>
                i.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase) ||
                SplitPath(i.PrimaryTag).Contains(tag, StringComparer.OrdinalIgnoreCase));
        }

        // 文件类型筛选：空 = 无后缀；填写 = 该后缀（.exe 或 exe 均可）
        if (_typeFilterEnabled)
        {
            var type = _typeFilterExtension.Trim().ToLowerInvariant();
            if (type.Length == 0)
            {
                items = items.Where(i => string.IsNullOrEmpty(i.Extension));
            }
            else
            {
                var normalized = type.StartsWith('.') ? type : "." + type;
                items = items.Where(i => string.Equals(i.Extension, normalized, StringComparison.OrdinalIgnoreCase));
            }
        }

        // 实例类型筛选：外部实例 / 内置工具 / 自定义实例 / 系统入口 / 全部对象（下拉框）
        var mode = (InstanceTypeComboBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "External";
        var showExternal = mode is "External" or "All";
        var showBuiltIn = mode is "BuiltIn" or "All";
        var showCustom = mode is "Custom" or "All";
        var showSystem = mode is "System" or "All";

        InstanceList.ItemsSource = showExternal
            ? items.OrderBy(i => i.Name, StringComparer.CurrentCulture).ToList()
            : new List<AppItem>();
        BuiltInSeparator.Visibility = showBuiltIn ? Visibility.Visible : Visibility.Collapsed;
        InstanceListBuiltIn.Visibility = showBuiltIn ? Visibility.Visible : Visibility.Collapsed;

        // 自定义实例（CLI 存为的实例）
        var customItems = _customItems.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(_instanceSearch))
        {
            customItems = customItems.Where(i =>
                i.Name.Contains(_instanceSearch, StringComparison.OrdinalIgnoreCase) ||
                i.ExecutablePath.Contains(_instanceSearch, StringComparison.OrdinalIgnoreCase));
        }

        CustomSeparator.Visibility = showCustom ? Visibility.Visible : Visibility.Collapsed;
        InstanceListCustom.Visibility = showCustom ? Visibility.Visible : Visibility.Collapsed;
        InstanceListCustom.ItemsSource = showCustom
            ? customItems.OrderBy(i => i.Name, StringComparer.CurrentCulture).ToList()
            : null;

        // 系统入口（此电脑 / 控制面板等）：预设行始终显示，已添加的行带删除按钮
        var rows = new List<SystemRow>();
        foreach (var preset in GetPresets().Where(p => !string.IsNullOrWhiteSpace(p.ShellPath)))
        {
            var added = _systemItems.FirstOrDefault(i =>
                string.Equals(i.ExecutablePath, preset.ShellPath, StringComparison.OrdinalIgnoreCase));
            if (added is not null &&
                !string.IsNullOrWhiteSpace(_instanceSearch) &&
                !added.Name.Contains(_instanceSearch, StringComparison.OrdinalIgnoreCase))
            {
                continue; // 已添加但被搜索过滤
            }

            rows.Add(new SystemRow
            {
                Name = preset.Name,
                Glyph = preset.Glyph,
                ShellPath = preset.ShellPath!,
                Instance = added,
            });
        }

        SystemSeparator.Visibility = showSystem ? Visibility.Visible : Visibility.Collapsed;
        InstanceListSystem.Visibility = showSystem ? Visibility.Visible : Visibility.Collapsed;
        InstanceListSystem.ItemsSource = showSystem ? rows : null;
    }

    /// <summary>系统入口行：预设入口（未添加时显示添加按钮，已添加显示删除按钮）。</summary>
    public sealed class SystemRow
    {
        public string Name { get; init; } = string.Empty;
        public string Glyph { get; init; } = string.Empty;
        public string ShellPath { get; init; } = string.Empty;
        public AppItem? Instance { get; init; }
        public bool CanAdd => Instance is null;
    }

    /// <summary>系统入口预设行：添加到主页实例。</summary>
    private void AddSystemPreset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string shellPath || string.IsNullOrWhiteSpace(shellPath))
        {
            return;
        }

        var preset = GetPresets().FirstOrDefault(p =>
            string.Equals(p.ShellPath, shellPath, StringComparison.OrdinalIgnoreCase));
        if (preset is null)
        {
            return;
        }

        Storage.Append(new Storage.SavedApp
        {
            Name = preset.Name,
            ExecutablePath = preset.ShellPath!,
            Extension = "system",
        });
        LoadInstances();
    }

    /// <summary>系统入口行：删除已添加的实例。</summary>
    private void SystemRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AppItem item)
        {
            return;
        }

        _systemItems.Remove(item);
        SaveAllInstances();
        LoadInstances();
    }

    private void InstanceType_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        ApplyInstanceFilter();
    }

    private IEnumerable<AppItem> VisibleInstances() =>
        InstanceList.ItemsSource as IEnumerable<AppItem> ?? Enumerable.Empty<AppItem>();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in VisibleInstances())
        {
            item.IsSelected = true;
        }
    }

    private void InvertSelection_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in VisibleInstances())
        {
            item.IsSelected = !item.IsSelected;
        }
    }

    private static List<string> SplitPath(string? primaryTag)
    {
        if (string.IsNullOrWhiteSpace(primaryTag))
        {
            return new List<string>();
        }

        var trimmed = primaryTag.Trim().TrimStart('/', '\\').TrimEnd('/', '\\');
        return trimmed.Length == 0
            ? new List<string>()
            : trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
    }

    private static bool MatchesPrimaryFilter(string? primaryTag, string pattern)
    {
        var segments = SplitPath(primaryTag);

        if (string.Equals(pattern, "/*", StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(pattern, "/", StringComparison.Ordinal))
        {
            return segments.Count == 0;
        }

        var isPrefix = pattern.EndsWith('*');
        var core = pattern.Trim('/').TrimEnd('*').Trim('/');
        var patternSegments = core.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();

        if (segments.Count < patternSegments.Count)
        {
            return false;
        }

        for (var i = 0; i < patternSegments.Count; i++)
        {
            if (!string.Equals(segments[i], patternSegments[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return isPrefix || segments.Count == patternSegments.Count;
    }

    private void FilterChip_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not FilterChip chip)
        {
            return;
        }

        if (!_disabledChips.Remove(chip.Key))
        {
            _disabledChips.Add(chip.Key);
        }

        BuildFilterBar();
        ApplyInstanceFilter();
    }

    private void InstanceSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        _instanceSearchTimer.Stop();
        _instanceSearchTimer.Start();
    }

    private void EditFilter_Click(object sender, RoutedEventArgs e)
    {
        var existing = _instanceItems
            .SelectMany(i => i.Tags)
            .Concat(_instanceItems.SelectMany(i => SplitPath(i.PrimaryTag)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var dialog = new FilterDialog(_primaryFilter, _filterTags, existing, _typeFilterEnabled, _typeFilterExtension)
        {
            Owner = Window.GetWindow(this),
        };
        if (dialog.ShowDialog() == true)
        {
            _primaryFilter = dialog.ResultPrimaryFilter;
            _filterTags = dialog.ResultTags;
            _typeFilterEnabled = dialog.ResultTypeEnabled;
            _typeFilterExtension = dialog.ResultTypeExtension;
            _disabledChips.Clear();
            BuildFilterBar();
            ApplyInstanceFilter();
        }
    }

    private void InstanceEditTags_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        var existing = _instanceItems
            .SelectMany(i => i.Tags)
            .Concat(_instanceItems.SelectMany(i => SplitPath(i.PrimaryTag)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var dialog = new TagEditorDialog(item.Tags, item.PrimaryTag, existing) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            item.Tags.Clear();
            foreach (var tag in dialog.ResultSecondaryTags)
            {
                item.Tags.Add(tag);
            }

            item.PrimaryTag = dialog.ResultPrimaryTag;
            SaveAllInstances();
            LoadInstances();
        }
    }

    private void InstanceEditDetails_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        var isSpecial = string.Equals(item.Extension, "cli", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(item.Extension, "system", StringComparison.OrdinalIgnoreCase);
        var dialog = new InstanceEditDialog(item.Name, isSpecial ? string.Empty : item.ExecutablePath,
            item.CustomIconPath, item.CustomRunner, hidePath: isSpecial)
        {
            Owner = Window.GetWindow(this),
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var path = dialog.ResultFilePath;
        if (string.IsNullOrWhiteSpace(path) && !isSpecial)
        {
            return;
        }

        var cleanupSources = new List<string>();
        var currentSource = item.SourcePath ?? item.ExecutablePath;
        if (!isSpecial && !string.IsNullOrWhiteSpace(path) &&
            System.IO.File.Exists(path) &&
            !string.Equals(path, currentSource, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(path, item.ExecutablePath, StringComparison.OrdinalIgnoreCase))
        {
            // 路径变更：导入（快捷方式/脚本复制到数据目录副本，exe 保持原路径）
            var import = AppImportService.Import(path);
            item.ExecutablePath = import.LaunchPath;
            item.SourcePath = import.SourcePath;
            item.Extension = import.Extension;
            if (import.Copied)
            {
                cleanupSources.Add(import.SourcePath);
            }
        }

        item.Name = string.IsNullOrWhiteSpace(dialog.ResultDisplayName)
            ? (isSpecial ? item.Name : System.IO.Path.GetFileNameWithoutExtension(item.SourcePath ?? item.ExecutablePath))
            : dialog.ResultDisplayName;
        item.CustomIconPath = dialog.ResultUseCustomIcon && !string.IsNullOrWhiteSpace(dialog.ResultCustomIconPath)
            ? dialog.ResultCustomIconPath
            : null;
        item.CustomRunner = dialog.ResultCustomRunner;
        item.Icon = !string.IsNullOrWhiteSpace(item.CustomIconPath)
            ? IconExtractor.GetCustomIcon(item.CustomIconPath) ?? IconExtractor.GetIcon(item.ExecutablePath)
            : IconExtractor.GetIcon(item.ExecutablePath);

        SaveAllInstances();
        LoadInstances();

        if (cleanupSources.Count > 0)
        {
            ShowImportCleanup(cleanupSources);
        }
    }

    private void AddInstance_Click(object sender, RoutedEventArgs e)
    {
        var menu = new AddInstanceMenuDialog { Owner = Window.GetWindow(this) };
        if (menu.ShowDialog() != true)
        {
            return;
        }

        switch (menu.Mode)
        {
            case AddInstanceMode.Single:
                OpenSingleAddDialog();
                break;
            case AddInstanceMode.Batch:
                OpenBatchAddDialog();
                break;
            case AddInstanceMode.List:
                OpenHistoryAddDialog();
                break;
            case AddInstanceMode.Cli:
                // 占位：计划打开特殊的 CLI 辅助窗口（当前先打开普通 CLI 辅助）
                CliRequested?.Invoke();
                break;
        }
    }

    /// <summary>导入历史清单：勾选条目批量添加为实例。</summary>
    private void OpenHistoryAddDialog()
    {
        var dialog = new InstanceHistoryDialog { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var skipped = new List<HistoryEntry>();
        var copiedSources = new List<string>();
        var addedAny = false;
        foreach (var entry in dialog.SelectedEntries)
        {
            if (TryImportHistoryEntry(entry, skipped, copiedSources))
            {
                addedAny = true;
            }
        }

        if (addedAny)
        {
            SaveAllInstances();
            LoadInstances();
        }

        if (copiedSources.Count > 0)
        {
            ShowImportCleanup(copiedSources);
        }

        if (skipped.Count > 0)
        {
            AppDialog.Show(
                Window.GetWindow(this),
                Loc("History_Title"),
                string.Format(
                    Loc("History_ImportSkipped"),
                    string.Join("\n", skipped.Select(e => "  · " + e.Name + "  " + e.Path))));
        }
    }

    /// <summary>从清单导入单条条目；返回是否有条目被添加（跳过则不添加）。</summary>
    private bool TryImportHistoryEntry(HistoryEntry entry, List<HistoryEntry> skipped, List<string> copiedSources)
    {
        var sourcePath = entry.Path;

        // 去重：已存在（按原始来源路径比较）则跳过
        var existing = _instanceItems.Concat(_customItems).Concat(_systemItems);
        if (existing.Any(i => string.Equals(
                i.SourcePath ?? i.ExecutablePath, sourcePath, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var ext = string.IsNullOrWhiteSpace(entry.Type)
            ? System.IO.Path.GetExtension(sourcePath).ToLowerInvariant()
            : entry.Type;
        string? frozen = string.IsNullOrWhiteSpace(entry.TargetString) ? null : entry.TargetString;
        string launchPath;

        if (System.IO.File.Exists(sourcePath))
        {
            // 源文件仍在：导入（快捷方式/脚本复制副本）
            var import = AppImportService.Import(sourcePath);
            launchPath = import.LaunchPath;
            if (import.Copied)
            {
                copiedSources.Add(import.SourcePath);
            }
        }
        else if (AppImportService.TryGetCopy(sourcePath) is { } copy)
        {
            // 源文件已删除：用数据目录中的导入副本兜底
            launchPath = copy;
        }
        else if (System.IO.Directory.Exists(sourcePath))
        {
            launchPath = sourcePath;
        }
        else
        {
            // 旧数据兜底：非可执行目标且无固化字符串则跳过
            if (!Launcher.IsExecutableType(ext) && frozen is null)
            {
                skipped.Add(entry);
                return false;
            }

            launchPath = sourcePath;
        }

        var exists = System.IO.File.Exists(launchPath) || System.IO.Directory.Exists(launchPath);

        // 非可执行文件需要固化字符串：优先使用历史值，缺失时若文件仍在则现读
        if (frozen is null && exists && !Launcher.IsExecutableType(ext))
        {
            frozen = Launcher.ReadFrozenString(launchPath);
        }

        _instanceItems.Add(new AppItem
        {
            Name = string.IsNullOrWhiteSpace(entry.Name)
                ? System.IO.Path.GetFileNameWithoutExtension(sourcePath)
                : entry.Name,
            ExecutablePath = launchPath,
            SourcePath = sourcePath,
            Extension = ext,
            TargetString = frozen,
            FileMissing = !exists,
            Icon = IconExtractor.GetIcon(launchPath),
        });
        return true;
    }

    private void OpenSingleAddDialog()
    {
        var dialog = new InstanceEditDialog(string.Empty, string.Empty) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var path = dialog.ResultFilePath;
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
        {
            return;
        }

        // 快捷方式/脚本复制到数据目录副本，exe 保持原路径
        var import = AppImportService.Import(path);
        var source = import.SourcePath;
        if (_instanceItems.Any(i => string.Equals(
                i.SourcePath ?? i.ExecutablePath, source, StringComparison.OrdinalIgnoreCase)))
        {
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Instance_DuplicateHint"));
            return;
        }

        var customIcon = dialog.ResultUseCustomIcon && !string.IsNullOrWhiteSpace(dialog.ResultCustomIconPath)
            ? dialog.ResultCustomIconPath
            : null;
        var added = new AppItem
        {
            Name = string.IsNullOrWhiteSpace(dialog.ResultDisplayName)
                ? System.IO.Path.GetFileNameWithoutExtension(source)
                : dialog.ResultDisplayName,
            ExecutablePath = import.LaunchPath,
            SourcePath = source,
            Extension = import.Extension,
            CustomIconPath = customIcon,
            CustomRunner = dialog.ResultCustomRunner,
            Icon = !string.IsNullOrWhiteSpace(customIcon)
                ? IconExtractor.GetCustomIcon(customIcon) ?? IconExtractor.GetIcon(import.LaunchPath)
                : IconExtractor.GetIcon(import.LaunchPath),
        };
        _instanceItems.Add(added);
        InstanceHistory.Record(added.Name, added.Extension, source, null);

        SaveAllInstances();
        LoadInstances();

        if (import.Copied)
        {
            ShowImportCleanup(new[] { source });
        }
    }

    /// <summary>导入成功后询问是否删除原件（默认勾选快捷方式，脚本不勾选，exe 不显示）。</summary>
    private void ShowImportCleanup(IEnumerable<string> sourcePaths)
    {
        var list = sourcePaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0)
        {
            return;
        }

        var dialog = new ImportCleanupDialog(list) { Owner = Window.GetWindow(this) };
        dialog.ShowDialog();
    }

    private void OpenBatchAddDialog()
    {
        var dialog = new BatchAddDialog { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        // 清单导入（AI 整理后的清单 / 手写清单）
        if (dialog.ResultImports is { Count: > 0 } imports)
        {
            var (addedCount, copied, skippedCount) = ImportListService.Import(imports);
            LoadInstances();
            if (copied.Count > 0)
            {
                ShowImportCleanup(copied);
            }

            if (addedCount == 0 && skippedCount > 0)
            {
                AppDialog.Show(Window.GetWindow(this), Loc("About_Name"),
                    string.Format(Loc("Batch_ImportListDone"), addedCount, skippedCount));
            }

            return;
        }

        var copiedSources = new List<string>();
        foreach (var file in dialog.ResultFiles)
        {
            if (!System.IO.File.Exists(file))
            {
                continue;
            }

            // 快捷方式/脚本复制到数据目录副本，exe 保持原路径
            var import = AppImportService.Import(file);
            var source = import.SourcePath;
            if (_instanceItems.Any(i => string.Equals(
                    i.SourcePath ?? i.ExecutablePath, source, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var added = new AppItem
            {
                Name = System.IO.Path.GetFileNameWithoutExtension(source),
                ExecutablePath = import.LaunchPath,
                SourcePath = source,
                Extension = import.Extension,
                CustomRunner = dialog.ResultRunner,
                Icon = IconExtractor.GetIcon(import.LaunchPath),
            };
            _instanceItems.Add(added);
            InstanceHistory.Record(added.Name, added.Extension, source, null);
            if (import.Copied)
            {
                copiedSources.Add(source);
            }
        }

        SaveAllInstances();
        LoadInstances();

        if (copiedSources.Count > 0)
        {
            ShowImportCleanup(copiedSources);
        }
    }

    private void InstanceRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        _instanceItems.Remove(item);
        SaveAllInstances();
        LoadInstances();
    }

    /// <summary>
    /// 目标缺失但已有历史备份（固化字符串）时，把备份保存为 CLI 指令执行实例（需用户确认）。
    /// </summary>
    private void InstanceSaveAsCommand_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item ||
            string.IsNullOrWhiteSpace(item.TargetString))
        {
            return;
        }

        var confirmed = AppDialog.Show(
            Window.GetWindow(this),
            Loc("About_Name"),
            string.Format(Loc("Instance_SaveAsCommandAsk"), item.TargetString),
            DialogButtons.YesNo);
        if (!confirmed)
        {
            return;
        }

        var data = CliStore.Load();
        data.Blocks.Add(new CliBlock
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrWhiteSpace(item.Name) ? Loc("Instance_Cli") : item.Name,
            Text = item.TargetString,
            PrefixSpaces = 0,
            SuffixSpaces = 0,
            Category = "默认",
        });
        CliStore.Save(data);
        AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Instance_SaveAsCommandDone"));
    }

    // ---------- 多选批量操作 ----------

    private void MultiSelect_Click(object sender, RoutedEventArgs e)
    {
        _multiSelect = !_multiSelect;
        if (_multiSelect)
        {
            BatchBar.Visibility = Visibility.Visible;
            Animations.FadeIn(BatchBar, 200);
        }
        else
        {
            Animations.FadeOut(BatchBar, 150, () =>
            {
                if (!_multiSelect)
                {
                    BatchBar.Visibility = Visibility.Collapsed;
                }
            });
        }

        LoadInstances();
    }

    /// <summary>退出多选模式（切页/离开设置页时调用）。</summary>
    public void ExitMultiSelect()
    {
        if (!_multiSelect)
        {
            return;
        }

        _multiSelect = false;
        BatchBar.Visibility = Visibility.Collapsed;
        LoadInstances();
    }

    private List<AppItem> SelectedItems => _instanceItems.Where(i => i.IsSelected).ToList();

    private bool EnsureSelection()
    {
        if (SelectedItems.Count > 0)
        {
            return true;
        }

        AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Instance_SelectHint"));
        return false;
    }

    private void BatchDelete_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        foreach (var item in SelectedItems)
        {
            _instanceItems.Remove(item);
        }

        SaveAllInstances();
        LoadInstances();
    }

    private void ToggleSelection_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AppItem item)
        {
            item.IsSelected = !item.IsSelected;
        }
    }

    private void BatchAddTag_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty, Loc("Instance_TagHint")) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var tag = dialog.InputText.Trim();
        if (!TagRules.IsValid(tag))
        {
            return;
        }

        foreach (var item in SelectedItems)
        {
            if (!item.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                item.Tags.Add(tag);
            }
        }

        SaveAllInstances();
        LoadInstances();
    }

    private void BatchRemoveTag_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty, Loc("Instance_TagHint")) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var tag = dialog.InputText.Trim();
        if (string.IsNullOrEmpty(tag))
        {
            return;
        }

        foreach (var item in SelectedItems)
        {
            item.Tags.Remove(tag);
        }

        SaveAllInstances();
        LoadInstances();
    }

    private void BatchSetRunner_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var runner = string.IsNullOrWhiteSpace(dialog.InputText) ? null : dialog.InputText.Trim();
        foreach (var item in SelectedItems)
        {
            item.CustomRunner = runner;
        }

        SaveAllInstances();
        LoadInstances();
    }

    private void BatchSetPrimary_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var text = dialog.InputText.Trim();
        var primary = string.IsNullOrWhiteSpace(text) || text is "/" or "\\"
            ? null
            : "/" + text.Trim('/', '\\').Replace('\\', '/');

        foreach (var item in SelectedItems)
        {
            item.PrimaryTag = primary;
        }

        SaveAllInstances();
        LoadInstances();
    }
}
