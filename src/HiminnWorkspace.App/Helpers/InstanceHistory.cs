using System.IO;
using System.Text;
using System.Windows;

namespace HiminnWorkspace.App.Helpers;

/// <summary>一条“曾添加过的对象”历史记录。</summary>
public sealed class HistoryEntry
{
    public string Time { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public string TargetString { get; init; } = string.Empty;

    /// <summary>目标当前是否缺失（供清单核对展示）。</summary>
    public bool Missing => !File.Exists(Path) && !Directory.Exists(Path);

    /// <summary>类型展示文本（空后缀显示为文件/文件夹）。</summary>
    public string TypeLabel => !string.IsNullOrWhiteSpace(Type)
        ? Type
        : Loc(Directory.Exists(Path) ? "History_Type_Folder" : "History_Type_File");

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}

/// <summary>
/// 实例添加历史清单：所有曾添加过的对象都记录到一个文本文件中（只追加、自动去重），
/// 便于用户核对检查，也可作为“通过清单添加实例”的数据来源。
/// </summary>
public static class InstanceHistory
{
    private const string Separator = " | ";

    private static string FilePath => Path.Combine(AppPaths.DataDirectory, "instance-history.txt");

    private static readonly string[] HeaderLines =
    {
        "# 希敏实例添加历史（只追加、自动去重，便于核对检查）",
        "# 格式：添加时间 | 类型 | 名称 | 路径 | 固化字符串",
    };

    /// <summary>读取全部记录（按文件顺序）。</summary>
    public static IReadOnlyList<HistoryEntry> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return Array.Empty<HistoryEntry>();
            }

            var list = new List<HistoryEntry>();
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                {
                    continue;
                }

                var parts = trimmed.Split(Separator, 5, StringSplitOptions.None);
                if (parts.Length < 5)
                {
                    continue;
                }

                list.Add(new HistoryEntry
                {
                    Time = parts[0],
                    Type = parts[1],
                    Name = parts[2],
                    Path = parts[3],
                    TargetString = parts[4],
                });
            }

            return list;
        }
        catch
        {
            return Array.Empty<HistoryEntry>();
        }
    }

    /// <summary>
    /// 记录一条添加历史（只追加）。内容（类型/名称/路径/固化字符串）完全相同的记录自动去重。
    /// </summary>
    public static void Record(string name, string? type, string path, string? targetString)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            var entry = new HistoryEntry
            {
                Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Type = type ?? string.Empty,
                Name = name ?? string.Empty,
                Path = path,
                TargetString = targetString ?? string.Empty,
            };

            var key = string.Join(Separator, entry.Type, entry.Name, entry.Path, entry.TargetString);
            if (File.Exists(FilePath) &&
                File.ReadLines(FilePath).Any(line =>
                {
                    var trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                    {
                        return false;
                    }

                    var parts = trimmed.Split(Separator, 5, StringSplitOptions.None);
                    if (parts.Length < 5)
                    {
                        return false;
                    }

                    return string.Equals(
                        string.Join(Separator, parts[1], parts[2], parts[3], parts[4]),
                        key,
                        StringComparison.Ordinal);
                }))
            {
                return;
            }

            Directory.CreateDirectory(AppPaths.DataDirectory);
            var isNew = !File.Exists(FilePath);
            using var writer = new StreamWriter(FilePath, append: true, Encoding.UTF8);
            if (isNew)
            {
                foreach (var header in HeaderLines)
                {
                    writer.WriteLine(header);
                }
            }

            writer.WriteLine(string.Join(Separator, entry.Time, entry.Type, entry.Name, entry.Path, entry.TargetString));
        }
        catch
        {
            // 记录失败不打断使用
        }
    }

    /// <summary>清单文件完整路径（供界面提示）。</summary>
    public static string FilePathForDisplay => FilePath;
}
