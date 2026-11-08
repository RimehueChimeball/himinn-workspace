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
    public string Category { get; set; } = string.Empty;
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

    public static List<CliBlock> LoadBlocks()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new List<CliBlock>();
            }

            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<List<CliBlock>>(json, JsonOptions) ?? new List<CliBlock>();
        }
        catch
        {
            return new List<CliBlock>();
        }
    }

    public static void SaveBlocks(IEnumerable<CliBlock> blocks)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(blocks.ToList(), JsonOptions));
            Changed?.Invoke();
        }
        catch
        {
            // 持久化失败不打断使用
        }
    }
}
