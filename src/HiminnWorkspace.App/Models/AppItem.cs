using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace HiminnWorkspace.App.Models;

/// <summary>主页上的一个应用条目。</summary>
public class AppItem : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private ImageSource? _icon;
    private bool _isSelected;

    /// <summary>启动目标路径（.exe / .lnk / .url）。</summary>
    public string ExecutablePath { get; set; } = string.Empty;

    /// <summary>分类标签，可自定义。</summary>
    public ObservableCollection<string> Tags { get; } = new();

    /// <summary>主标签（集合路径，如 "游戏/FPS"），留空表示在顶层主页。</summary>
    public string? PrimaryTag { get; set; }

    /// <summary>文件后缀元数据（如 .exe / .lnk / .url），用于分类与辅助参数。</summary>
    public string Extension { get; set; } = string.Empty;

    /// <summary>自定义图标路径（为空表示使用程序原始图标）。</summary>
    public string? CustomIconPath { get; set; }

    /// <summary>自定义执行程序（为空则直接启动目标；填写则用该程序执行目标）。</summary>
    public string? CustomRunner { get; set; }

    /// <summary>目标文件缺失标记（实例页展示用）。</summary>
    public bool FileMissing { get; set; }

    /// <summary>多选模式：条目显示复选框。</summary>
    public bool ShowSelection { get; set; }

    /// <summary>多选模式：当前是否勾选。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public ImageSource? Icon
    {
        get => _icon;
        set => SetField(ref _icon, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
