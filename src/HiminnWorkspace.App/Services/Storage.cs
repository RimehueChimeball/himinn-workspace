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

    public static IReadOnlyList<SavedApp> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return Array.Empty<SavedApp>();
            }

            var json = File.ReadAllText(FilePath);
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
            File.WriteAllText(FilePath, JsonSerializer.Serialize(list, JsonOptions));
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
