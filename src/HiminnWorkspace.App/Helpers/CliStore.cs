using System.IO;
using System.Text.Json;

namespace HiminnWorkspace.App.Helpers;

/// <summary>CLI 语句块。</summary>
public sealed class CliBlock
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;

    /// <summary>开头空格数量。</summary>
    public int PrefixSpaces { get; set; }

    /// <summary>结尾空格数量。</summary>
    public int SuffixSpaces { get; set; }

    /// <summary>分类（类似实例集合路径，如 "网络/诊断"）。</summary>
    public string Category { get; set; } = "默认";
}

/// <summary>CLI 数据存储结构。</summary>
public sealed class CliData
{
    public List<CliBlock> Blocks { get; set; } = new();
    public List<string> Categories { get; set; } = new();
}

/// <summary>CLI 辅助数据持久化（%LOCALAPPDATA%\HiminnWorkspace\cli.json）。</summary>
public static class CliStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HiminnWorkspace",
        "cli.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>数据保存后触发（供界面刷新）。</summary>
    public static event Action? Changed;

    public static CliData Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new CliData();
            }

            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<CliData>(json, JsonOptions) ?? new CliData();
        }
        catch
        {
            return new CliData();
        }
    }

    public static void Save(CliData data)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(data, JsonOptions));
            Changed?.Invoke();
        }
        catch
        {
            // 持久化失败不打断使用
        }
    }
}
