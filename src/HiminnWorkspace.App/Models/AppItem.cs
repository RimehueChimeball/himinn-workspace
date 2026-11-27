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

    /// <summary>
    /// 原始来源路径（用户拖入/选择的文件路径）。快捷方式/脚本导入时副本在数据目录，
    /// 此字段用于去重、副本同步与清理提示；为空表示启动路径即来源路径。
    /// </summary>
    public string? SourcePath { get; set; }

    /// <summary>目标文件缺失标记（实例页展示用）。</summary>
    public bool FileMissing { get; set; }

    /// <summary>展示用路径：有原始来源时显示来源路径（数据目录副本对用户无意义）；系统入口不显示路径。</summary>
    public string DisplayPath => string.Equals(Extension, "system", StringComparison.OrdinalIgnoreCase)
        ? string.Empty
        : string.IsNullOrWhiteSpace(SourcePath) ? ExecutablePath : SourcePath;

    /// <summary>
    /// 固化字符串：非可执行目标（.url → URL 文本、文件夹 → 路径等）每次成功启动后刷新；
    /// 目标缺失时可将其保存为 CLI 指令执行实例。可执行文件通常为空。
    /// </summary>
    public string? TargetString { get; set; }

    /// <summary>目标缺失且已有历史备份（固化字符串）时，实例页显示“存为指令”按钮。</summary>
    public bool ShowSaveAsCommand { get; set; }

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
