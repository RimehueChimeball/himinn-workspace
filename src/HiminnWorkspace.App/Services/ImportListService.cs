using System.IO;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Services;

/// <summary>清单条目：路径 + 可选显示名。</summary>
public sealed record ListEntry(string Path, string? Name);

/// <summary>
/// 清单导入：文本清单（每行 路径|显示名，显示名可省略；# 开头为注释），
/// 用于批量生成候选清单交给 AI 筛选后导入，或由 agent 通过命令行自动导入。
/// </summary>
public static class ImportListService
{
    /// <summary>解析清单文件（忽略注释与空行，按路径去重）。</summary>
    public static List<ListEntry> Read(string file)
    {
        var result = new List<ListEntry>();
        if (!File.Exists(file))
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(file))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            var parts = trimmed.Split('|', 2);
            var path = parts[0].Trim();
            if (path.Length == 0 || !seen.Add(path))
            {
                continue;
            }

            var name = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : null;
            result.Add(new ListEntry(path, name));
        }

        return result;
    }

    /// <summary>写入清单（可选提示词注释头 + 条目）。</summary>
    public static void Write(string file, IEnumerable<ListEntry> entries, string? prompt = null)
    {
        using var writer = new StreamWriter(file, false, System.Text.Encoding.UTF8);
        if (!string.IsNullOrWhiteSpace(prompt))
        {
            writer.WriteLine(prompt);
        }

        foreach (var entry in entries)
        {
            writer.WriteLine(entry.Name is null ? entry.Path : $"{entry.Path}|{entry.Name}");
        }
    }

    /// <summary>
    /// 导入清单条目：新实例加入 apps.json（去重按来源路径），
    /// 返回（新增数量, 需要清理询问的复制副本来源, 跳过的不存在文件数）。
    /// </summary>
    public static (int Added, List<string> CopiedSources, int Skipped) Import(IEnumerable<ListEntry> entries)
    {
        var saved = Storage.Load().ToList();
        var existing = new HashSet<string>(
            saved.Select(s => s.SourcePath ?? s.ExecutablePath), StringComparer.OrdinalIgnoreCase);
        var added = new List<Storage.SavedApp>();
        var copied = new List<string>();
        var skipped = 0;

        foreach (var entry in entries)
        {
            var path = entry.Path;

            if (!File.Exists(path) && !Directory.Exists(path))
            {
                // 非文件路径：shell 入口（此电脑等）
                if (!Launcher.IsShellPath(path))
                {
                    skipped++;
                    continue;
                }

                if (!existing.Add(path))
                {
                    continue;
                }

                added.Add(new Storage.SavedApp
                {
                    Name = entry.Name ?? path,
                    ExecutablePath = path,
                    Extension = "system",
                });
                continue;
            }

            var import = AppImportService.Import(path);
            var source = import.SourcePath;
            if (!existing.Add(source))
            {
                continue;
            }

            added.Add(new Storage.SavedApp
            {
                Name = entry.Name ?? Path.GetFileNameWithoutExtension(source),
                ExecutablePath = import.LaunchPath,
                SourcePath = source,
                Extension = import.Extension,
            });
            if (import.Copied)
            {
                copied.Add(source);
            }
        }

        if (added.Count > 0)
        {
            Storage.SaveSaved(saved.Concat(added));
            foreach (var item in added)
            {
                InstanceHistory.Record(item.Name, item.Extension, item.SourcePath ?? item.ExecutablePath, null);
            }
        }

        return (added.Count, copied, skipped);
    }
}
