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
/// 实例添加历史清单：所有曾添加过的对象都记录到一个文本文件中（同一对象只保留一条记录，
/// 固化字符串变化时原位更新），便于用户核对检查，也可作为“导入历史清单添加实例”的数据来源。
/// </summary>
public static class InstanceHistory
{
    private const string Separator = " | ";

    private static string FilePath => Path.Combine(AppPaths.DataDirectory, "instance-history.txt");

    private static readonly string[] HeaderLines =
    {
        "# 希敏实例添加历史（同一对象只保留一条记录，固化字符串变化时原位更新）",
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
    /// 记录一条添加历史：新对象追加一行；同一对象（类型+名称+路径相同）只保留一条，
    /// 固化字符串变化时原位更新（添加时间保留首次记录），清单保持简洁。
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

            var identity = string.Join(Separator, entry.Type, entry.Name, entry.Path);
            Directory.CreateDirectory(AppPaths.DataDirectory);

            var lines = File.Exists(FilePath)
                ? File.ReadAllLines(FilePath).ToList()
                : new List<string>();
            var newLine = string.Join(Separator, entry.Time, entry.Type, entry.Name, entry.Path, entry.TargetString);

            for (var i = 0; i < lines.Count; i++)
            {
                var trimmed = lines[i].Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                {
                    continue;
                }

                var parts = trimmed.Split(Separator, 5, StringSplitOptions.None);
                if (parts.Length < 5)
                {
                    continue;
                }

                if (string.Equals(string.Join(Separator, parts[1], parts[2], parts[3]), identity, StringComparison.Ordinal))
                {
                    // 同一对象：原位更新固化字符串（保留首次添加时间）
                    lines[i] = string.Join(Separator, parts[0], entry.Type, entry.Name, entry.Path, entry.TargetString);
                    File.WriteAllLines(FilePath, lines, Utf8NoBom);
                    return;
                }
            }

            if (lines.Count == 0)
            {
                lines.AddRange(HeaderLines);
            }

            lines.Add(newLine);
            File.WriteAllLines(FilePath, lines, Utf8NoBom);
        }
        catch
        {
            // 记录失败不打断使用
        }
    }

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>清单文件完整路径（供界面提示）。</summary>
    public static string FilePathForDisplay => FilePath;

    /// <summary>确保清单文件存在（不存在时写入表头，便于用户手动编辑维护）。</summary>
    public static void EnsureFile()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return;
            }

            Directory.CreateDirectory(AppPaths.DataDirectory);
            File.WriteAllLines(FilePath, HeaderLines, Utf8NoBom);
        }
        catch
        {
            // 忽略
        }
    }
}
