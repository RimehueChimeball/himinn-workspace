using System.Windows;
using System.Windows.Shell;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>CLI 语句块管理对话框：列表内修改/删除/添加语句块。</summary>
public partial class CliManageDialog : Window
{
    public CliManageDialog()
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        RefreshList();
    }

    private void RefreshList()
    {
        BlockList.ItemsSource = null;
        BlockList.ItemsSource = CliStore.Load().Blocks;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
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
        RefreshList();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not CliBlock block)
        {
            return;
        }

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
        RefreshList();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not CliBlock block)
        {
            return;
        }

        var data = CliStore.Load();
        data.Blocks.RemoveAll(b => b.Id == block.Id);
        CliStore.Save(data);
        RefreshList();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
