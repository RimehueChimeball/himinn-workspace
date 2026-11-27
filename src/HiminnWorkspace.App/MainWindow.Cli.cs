using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Services;

namespace HiminnWorkspace.App;

/// <summary>MainWindow CLI 辅助悬浮层部分（partial）：语句块分类卡片构建、拖动、执行。</summary>
public partial class MainWindow
{
    /// <summary>打开 CLI 辅助悬浮层（任务栏生成临时对象）。</summary>
    private void OpenCli()
    {
        _cliTempVisible = true;
        CliOverlay.Visibility = Visibility.Visible;
        RefreshCliBlocks();
        RefreshTaskBar();
    }

    /// <summary>加载语句块并按分类构建：顶部横向折叠卡片 + 展开分类链（分类在分类中嵌套展开）。</summary>
    private void RefreshCliBlocks()
    {
        var data = CliStore.Load();
        var categorySet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var block in data.Blocks)
        {
            var segs = SplitCategory(block.Category);
            for (var i = 1; i <= segs.Count; i++)
            {
                categorySet.Add(string.Join('/', segs.Take(i)));
            }
        }

        // 清理无效的展开链
        while (_cliExpandedPaths.Count > 0 && !categorySet.Contains(_cliExpandedPaths[^1]))
        {
            _cliExpandedPaths.RemoveAt(_cliExpandedPaths.Count - 1);
        }

        CliCollapsedWrap.Children.Clear();
        CliExpandedHost.Content = null;

        var firstExpanded = _cliExpandedPaths.Count > 0 ? _cliExpandedPaths[0] : null;
        var topCategories = categorySet
            .Where(c => !c.Contains('/'))
            .OrderBy(c => c, StringComparer.CurrentCulture)
            .ToList();
        foreach (var category in topCategories)
        {
            if (!string.Equals(category, firstExpanded, StringComparison.OrdinalIgnoreCase))
            {
                CliCollapsedWrap.Children.Add(BuildCollapsedCategoryCard(category, (_, _) =>
                {
                    _cliExpandedPaths.Clear();
                    _cliExpandedPaths.Add(category);
                    RefreshCliBlocks();
                }));
            }
        }

        if (_cliExpandedPaths.Count > 0)
        {
            CliExpandedHost.Content = BuildExpandedChain(_cliExpandedPaths[0], 0, categorySet, data);
            Animations.FadeIn(CliExpandedHost, 200);
        }

        UpdateCliToggleAllText();
    }

    private void UpdateCliToggleAllText()
    {
        CliToggleAllText.Text = _cliExpandedPaths.Count == 0 ? Loc("Cli_ExpandAll") : Loc("Cli_CollapseAll");
    }

    private static string NormalizeCategory(string? category) =>
        string.IsNullOrWhiteSpace(category) ? "默认" : category.Trim().Trim('/').Replace('\\', '/');

    private static List<string> SplitCategory(string category) =>
        NormalizeCategory(category).Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();

    /// <summary>顶部折叠分类卡片（横向排列，窄卡片）。onExpand 为空时默认展开到该分类。</summary>
    private Border BuildCollapsedCategoryCard(string category, Action<object?, RoutedEventArgs>? onExpand = null)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = Application.Current.TryFindResource("CardBg") as Brush ?? Brushes.White,
            BorderBrush = Application.Current.TryFindResource("CardBorder") as Brush ?? Brushes.Gray,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 6, 6),
            Cursor = Cursors.Hand,
        };
        var shortName = category[(category.LastIndexOf('/') + 1)..];
        var headerGrid = new Grid { Background = Brushes.Transparent };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = shortName,
            FontWeight = FontWeights.SemiBold,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var arrow = new TextBlock
        {
            Text = "\uE76C",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 10,
            Foreground = Application.Current.TryFindResource("TextSecondary") as Brush ?? Brushes.Gray,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
        };
        Grid.SetColumn(title, 0);
        Grid.SetColumn(arrow, 1);
        headerGrid.Children.Add(title);
        headerGrid.Children.Add(arrow);
        var panel = new StackPanel();
        panel.Children.Add(headerGrid);
        card.Child = panel;

        // 拖放：块/分类 → 嵌套到该分类
        card.AllowDrop = true;
        card.Drop += (_, e) => CliDropIntoCategory(e, category);

        // 点击展开 / 拖动移动
        card.PreviewMouseLeftButtonDown += (_, e) => _cliCategoryDragStart = e.GetPosition(this);
        card.PreviewMouseMove += (_, e) =>
        {
            if (_cliCategoryDragStart is null || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var pos = e.GetPosition(this);
            if (Math.Abs(pos.X - _cliCategoryDragStart.Value.X) <= 8 &&
                Math.Abs(pos.Y - _cliCategoryDragStart.Value.Y) <= 8)
            {
                return;
            }

            _cliCategoryDragStart = null;
            DragDrop.DoDragDrop(card, new DataObject(typeof(string), category), DragDropEffects.Move);
        };
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (_cliCategoryDragStart is null)
            {
                return;
            }

            _cliCategoryDragStart = null;
            if (onExpand is not null)
            {
                onExpand(card, e);
            }
            else
            {
                _cliExpandedPaths.Clear();
                _cliExpandedPaths.Add(category);
                RefreshCliBlocks();
            }
        };

        return card;
    }

    /// <summary>展开分类链（分类在分类中嵌套展开）：展开卡内显示子分类与本层块，子分类展开时嵌套在其下方。</summary>
    private Border BuildExpandedChain(string path, int depth, HashSet<string> categorySet, CliData data)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = Application.Current.TryFindResource("CardBg") as Brush ?? Brushes.White,
            BorderBrush = Application.Current.TryFindResource("CardBorder") as Brush ?? Brushes.Gray,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 4, 0, 4),
        };
        card.AllowDrop = true;
        card.Drop += (_, e) => CliDropIntoCategory(e, path);

        var stack = new StackPanel();
        var header = new Grid { Cursor = Cursors.Hand };
        header.Children.Add(new TextBlock
        {
            Text = path,
            FontWeight = FontWeights.SemiBold,
            FontSize = 12,
            Foreground = Application.Current.TryFindResource("TextSecondary") as Brush ?? Brushes.Gray,
        });
        header.Children.Add(new TextBlock
        {
            Text = "\uE70D",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 10,
            Foreground = Application.Current.TryFindResource("TextSecondary") as Brush ?? Brushes.Gray,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        });
        header.MouseLeftButtonUp += (_, _) =>
        {
            // 折叠该级（含更深层级）
            _cliExpandedPaths.RemoveRange(depth, _cliExpandedPaths.Count - depth);
            RefreshCliBlocks();
        };
        stack.Children.Add(header);

        // 子分类（更深一层）横向折叠卡片；已被展开的子分类显示为嵌套展开卡
        var childExpanded = depth + 1 < _cliExpandedPaths.Count ? _cliExpandedPaths[depth + 1] : null;
        var subCategories = categorySet
            .Where(c => c.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase) &&
                        c.Count(ch => ch == '/') == path.Count(ch => ch == '/') + 1)
            .OrderBy(c => c, StringComparer.CurrentCulture)
            .ToList();
        var wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        foreach (var sub in subCategories)
        {
            if (string.Equals(sub, childExpanded, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var subCopy = sub;
            wrap.Children.Add(BuildCollapsedCategoryCard(sub, (_, _) =>
            {
                // 在当前父链基础上展开该子分类
                _cliExpandedPaths.RemoveRange(depth + 1, _cliExpandedPaths.Count - depth - 1);
                _cliExpandedPaths.Add(subCopy);
                RefreshCliBlocks();
            }));
        }

        if (wrap.Children.Count > 0)
        {
            stack.Children.Add(wrap);
        }

        // 本层语句块
        foreach (var block in data.Blocks.Where(b =>
                     string.Equals(NormalizeCategory(b.Category), path, StringComparison.OrdinalIgnoreCase)))
        {
            stack.Children.Add(BuildBlockCard(block));
        }

        // 嵌套展开的子分类
        if (!string.IsNullOrEmpty(childExpanded))
        {
            stack.Children.Add(BuildExpandedChain(childExpanded, depth + 1, categorySet, data));
        }

        card.Child = stack;
        return card;
    }

    /// <summary>拖放到分类卡片：语句块移入该分类；分类嵌套到该分类。</summary>
    private void CliDropIntoCategory(DragEventArgs e, string targetCategory)
    {
        var data = CliStore.Load();
        var changed = false;

        if (e.Data.GetData(typeof(CliBlock)) is CliBlock block)
        {
            var target = data.Blocks.FirstOrDefault(b => b.Id == block.Id);
            if (target is not null &&
                !string.Equals(NormalizeCategory(target.Category), targetCategory, StringComparison.OrdinalIgnoreCase))
            {
                target.Category = targetCategory;
                changed = true;
            }
        }
        else if (e.Data.GetData(typeof(string)) is string sourceCategory)
        {
            changed = MoveCategory(data, sourceCategory, targetCategory);
        }

        if (changed)
        {
            CliStore.Save(data);
            RefreshCliBlocks();
        }

        e.Handled = true;
    }

    /// <summary>把分类（含子分类）移动到新前缀下；返回是否变化。</summary>
    private static bool MoveCategory(CliData data, string sourceCategory, string targetPath)
    {
        var source = NormalizeCategory(sourceCategory);
        // 空目标表示根（顶层），不做默认分类归一
        var target = string.IsNullOrWhiteSpace(targetPath) ? string.Empty : NormalizeCategory(targetPath);
        if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(source + "/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var sourceSegs = SplitCategory(source);
        var name = sourceSegs.Count > 0 ? sourceSegs[^1] : source;
        var newPrefix = string.IsNullOrEmpty(target) ? name : target + "/" + name;

        var changed = false;
        foreach (var block in data.Blocks)
        {
            var segs = SplitCategory(block.Category);
            var path = string.Join('/', segs);
            if (string.Equals(path, source, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(source + "/", StringComparison.OrdinalIgnoreCase))
            {
                var rest = segs.Skip(sourceSegs.Count).ToList();
                block.Category = string.Join('/', newPrefix.Split('/').Concat(rest));
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>拖到“全部折叠”卡片：移出嵌套到上级分类（顶层无响应）。</summary>
    private void CliMoveOutDrop(object sender, DragEventArgs e)
    {
        var data = CliStore.Load();
        var changed = false;

        if (e.Data.GetData(typeof(CliBlock)) is CliBlock block)
        {
            var target = data.Blocks.FirstOrDefault(b => b.Id == block.Id);
            if (target is not null)
            {
                var segs = SplitCategory(target.Category);
                if (segs.Count > 1)
                {
                    target.Category = string.Join('/', segs.Take(segs.Count - 1));
                    changed = true;
                }
            }
        }
        else if (e.Data.GetData(typeof(string)) is string sourceCategory)
        {
            var sourceSegs = SplitCategory(sourceCategory);
            if (sourceSegs.Count > 1)
            {
                // 移出嵌套到上级分类：去掉自身与父级（顶层无响应）
                changed = MoveCategory(data, sourceCategory,
                    string.Join('/', sourceSegs.Take(sourceSegs.Count - 2)));
            }
        }

        if (changed)
        {
            CliStore.Save(data);
            RefreshCliBlocks();
        }

        e.Handled = true;
    }

    /// <summary>拖动语句块到输入框：加入输入。</summary>
    private void CliInputDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(CliBlock)) is CliBlock block)
        {
            CliAppendBlock(block);
        }

        e.Handled = true;
    }

    private Border BuildBlockCard(CliBlock block)
    {
        var border = new Border
        {
            Background = Application.Current.TryFindResource("CardBg") as Brush ?? Brushes.White,
            BorderBrush = Application.Current.TryFindResource("CardBorder") as Brush ?? Brushes.Gray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = Cursors.Hand,
        };
        border.MouseLeftButtonUp += (_, _) => CliAppendBlock(block);

        // 拖动语句块：可拖到输入框或分类卡片
        border.PreviewMouseLeftButtonDown += (_, e) => _cliBlockDragStart = e.GetPosition(this);
        border.PreviewMouseMove += (_, e) =>
        {
            if (_cliBlockDragStart is null || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var pos = e.GetPosition(this);
            if (Math.Abs(pos.X - _cliBlockDragStart.Value.X) <= 8 &&
                Math.Abs(pos.Y - _cliBlockDragStart.Value.Y) <= 8)
            {
                return;
            }

            _cliBlockDragStart = null;
            DragDrop.DoDragDrop(border, new DataObject(typeof(CliBlock), block), DragDropEffects.Move);
        };

        var menu = new ContextMenu();
        var edit = new MenuItem { Header = Loc("Ctx_Edit") };
        edit.Click += (_, _) => CliEditBlock(block);
        var delete = new MenuItem { Header = Loc("Ctx_Delete") };
        delete.Click += (_, _) => CliDeleteBlock(block);
        menu.Items.Add(edit);
        menu.Items.Add(delete);
        border.ContextMenu = menu;

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = block.Name,
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
        });
        stack.Children.Add(new TextBlock
        {
            Text = block.Text,
            FontSize = 11,
            Foreground = Application.Current.TryFindResource("TextSecondary") as Brush ?? Brushes.Gray,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        border.Child = stack;
        return border;
    }

    private void CliAppendBlock(CliBlock block)
    {
        var current = CliInputBox.Text;
        var prefix = new string(' ', block.PrefixSpaces);
        var suffix = new string(' ', block.SuffixSpaces);

        if (current.Length == 0)
        {
            CliInputBox.Text = prefix + block.Text + suffix;
            return;
        }

        // 相邻块之间空格不叠加，只取最高数量
        var trailing = current.Length - current.TrimEnd().Length;
        CliInputBox.Text = current.TrimEnd() + new string(' ', Math.Max(trailing, block.PrefixSpaces)) + block.Text + suffix;
    }

    private void CliAddBlock_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new CliBlockEditDialog { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var data = CliStore.Load();
        data.Blocks.Add(new CliBlock
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = dialog.ResultName,
            Text = dialog.ResultText,
            PrefixSpaces = dialog.ResultPrefixSpaces,
            SuffixSpaces = dialog.ResultSuffixSpaces,
            Category = dialog.ResultCategory,
        });
        CliStore.Save(data);
        RefreshCliBlocks();
    }

    private void CliEditBlock(CliBlock block)
    {
        var dialog = new CliBlockEditDialog(block.Name, block.Text, block.PrefixSpaces,
            block.SuffixSpaces, block.Category) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var data = CliStore.Load();
        var target = data.Blocks.FirstOrDefault(b => b.Id == block.Id);
        if (target is null)
        {
            return;
        }

        target.Name = dialog.ResultName;
        target.Text = dialog.ResultText;
        target.PrefixSpaces = dialog.ResultPrefixSpaces;
        target.SuffixSpaces = dialog.ResultSuffixSpaces;
        target.Category = dialog.ResultCategory;
        CliStore.Save(data);
        RefreshCliBlocks();
    }

    private void CliDeleteBlock(CliBlock block)
    {
        var data = CliStore.Load();
        data.Blocks.RemoveAll(b => b.Id == block.Id);
        CliStore.Save(data);
        RefreshCliBlocks();
    }

    private void CliToggleAll_Click(object sender, MouseButtonEventArgs e)
    {
        // 有展开的分类 → 全部折叠；否则展开第一个顶层分类
        if (_cliExpandedPaths.Count > 0)
        {
            _cliExpandedPaths.Clear();
            RefreshCliBlocks();
            return;
        }

        var data = CliStore.Load();
        var top = data.Blocks
            .Select(b => NormalizeCategory(b.Category).Split('/')[0])
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.CurrentCulture)
            .FirstOrDefault();
        if (top is not null)
        {
            _cliExpandedPaths.Clear();
            _cliExpandedPaths.Add(top);
        }

        RefreshCliBlocks();
    }

    private void CliManage_Click(object sender, RoutedEventArgs e)
    {
        new CliManageDialog { Owner = this }.ShowDialog();
        RefreshCliBlocks();
    }

    /// <summary>关闭 CLI 悬浮层；reset=true 时点叉：剔除任务栏对象并重置页面。</summary>
    private void CloseCli(bool reset)
    {
        CliOverlay.Visibility = Visibility.Collapsed;
        if (reset)
        {
            _cliTempVisible = false;
            CliInputBox.Text = string.Empty;
        }

        // 无论点叉还是点空白，都刷新任务栏（选中状态/临时对象变化）
        RefreshTaskBar();
    }

    private void CliBackdrop_Click(object sender, MouseButtonEventArgs e) => CloseCli(reset: false);

    private void CliClose_Click(object sender, RoutedEventArgs e) => CloseCli(reset: true);

    /// <summary>把当前输入命令保存为 CLI 指令实例（主页/实例列表可直接启动）。</summary>
    private void CliSaveAsInstance_Click(object sender, RoutedEventArgs e)
    {
        var command = CliInputBox.Text.Trim();
        if (string.IsNullOrEmpty(command))
        {
            AppDialog.Show(this, Loc("About_Name"), Loc("Cli_EmptyCommand"));
            return;
        }

        var defaultName = command.Length > 20 ? command[..20] : command;
        var dialog = new InputDialog(defaultName, Loc("Cli_SaveAsInstanceHint")) { Owner = this };
        if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.InputText))
        {
            return;
        }

        Storage.Append(new Storage.SavedApp
        {
            Name = dialog.InputText.Trim(),
            ExecutablePath = command,
            Extension = "cli",
        });
        AppDialog.Show(this, Loc("About_Name"), Loc("Cli_SaveAsInstanceDone"));
    }

    private void CliExecute_Click(object sender, RoutedEventArgs e)
    {
        var command = CliInputBox.Text.Trim();
        if (string.IsNullOrEmpty(command))
        {
            return;
        }

        var shell = (CliShellBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "cmd";
        try
        {
            if (shell == "pwsh")
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        "pwsh.exe", $"-NoExit -Command \"{command}\"") { UseShellExecute = true });
                }
                catch
                {
                    // 系统未安装 PowerShell 7：回退 Windows PowerShell（powershell.exe）
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        "powershell.exe", $"-NoExit -Command \"{command}\"") { UseShellExecute = true });
                }
            }
            else
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "cmd.exe", $"/k {command}") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, Loc("About_Name"), ex.Message);
        }
    }
}
