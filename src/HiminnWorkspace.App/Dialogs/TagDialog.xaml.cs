using System.Windows;
using Wpf.Ui.Controls;

namespace HiminnWorkspace.App.Dialogs;

public partial class TagDialog : FluentWindow
{
    public List<string> Tags { get; } = new();

    public TagDialog(IEnumerable<string> initial)
    {
        InitializeComponent();
        TagBox.Text = string.Join(", ", initial);
        Loaded += (_, _) => TagBox.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Tags.Clear();
        Tags.AddRange(TagBox.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct());
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
