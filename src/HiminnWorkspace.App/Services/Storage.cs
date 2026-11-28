using System.IO;
using System.Text.Json;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Models;

namespace HiminnWorkspace.App.Services;

/// <summary>应用列表的本地持久化（JSON，存放于 %LOCALAPPDATA%\HiminnWorkspace）。</summary>
public static class Storage
{
    private static readonly string DirectoryPath = AppPaths.DataDirectory;

    private static string FilePath => Path.Combine(DirectoryPath, "apps.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public sealed class SavedApp
    {
        public string Name { get; set; } = string.Empty;
        public string ExecutablePath { get; set; } = string.Empty;
        public List<string> Tags { get; set; } = new();
        public string? PrimaryTag { get; set; }
        public string Extension { get; set; } = string.Empty;
        public string? CustomIconPath { get; set; }
        public string? CustomRunner { get; set; }
        public string? SourcePath { get; set; }
        public string? TargetString { get; set; }
    }

    /// <summary>apps.json 文件结构（带版本，便于字段演进迁移；读取旧版纯数组格式兼容）。</summary>
    private sealed class StorageFile
    {
        public int Version { get; set; } = 1;
        public List<SavedApp> Apps { get; set; } = new();
    }

    public static IReadOnlyList<SavedApp> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return Array.Empty<SavedApp>();
            }

            var json = File.ReadAllText(FilePath);

            // 新格式：{ "version": 1, "apps": [...] }
            try
            {
                var file = JsonSerializer.Deserialize<StorageFile>(json, JsonOptions);
                if (file?.Apps is not null)
                {
                    return file.Apps;
                }
            }
            catch
            {
                // 非对象格式，回退旧版纯数组
            }

            // 旧格式：[ { ... }, ... ]
            return JsonSerializer.Deserialize<List<SavedApp>>(json, JsonOptions) ?? new List<SavedApp>();
        }
        catch
        {
            return Array.Empty<SavedApp>();
        }
    }

    public static void Save(IEnumerable<AppItem> items)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var list = items
                .Select(i => new SavedApp
                {
                    Name = i.Name,
                    ExecutablePath = i.ExecutablePath,
                    Tags = i.Tags.ToList(),
                    PrimaryTag = i.PrimaryTag,
                    Extension = string.IsNullOrWhiteSpace(i.Extension)
                        ? Path.GetExtension(i.ExecutablePath).ToLowerInvariant()
                        : i.Extension,
                    CustomIconPath = i.CustomIconPath,
                    CustomRunner = i.CustomRunner,
                    SourcePath = i.SourcePath,
                    TargetString = i.TargetString,
                })
                .ToList();
            var file = new StorageFile { Version = 1, Apps = list };
            File.WriteAllText(FilePath, JsonSerializer.Serialize(file, JsonOptions));
            Changed?.Invoke();
        }
        catch
        {
            // 持久化失败不打断使用
        }
    }

    /// <summary>追加一个实例（保留现有列表）；用于 CLI 存为实例等外部添加。</summary>
    public static void Append(SavedApp app)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var list = Load().ToList();
            list.Add(app);
            var file = new StorageFile { Version = 1, Apps = list };
            File.WriteAllText(FilePath, JsonSerializer.Serialize(file, JsonOptions));
            Changed?.Invoke();
        }
        catch
        {
            // 持久化失败不打断使用
        }
    }

    /// <summary>直接保存 SavedApp 列表（内部使用，如批量清单导入）。</summary>
    public static void SaveSaved(IEnumerable<SavedApp> apps)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var file = new StorageFile { Version = 1, Apps = apps.ToList() };
            File.WriteAllText(FilePath, JsonSerializer.Serialize(file, JsonOptions));
            Changed?.Invoke();
        }
        catch
        {
            // 持久化失败不打断使用
        }
    }

    /// <summary>数据保存后触发（供页面自动刷新）。</summary>
    public static event Action? Changed;
}
