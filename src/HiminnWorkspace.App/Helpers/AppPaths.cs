using System.IO;

namespace HiminnWorkspace.App.Helpers;

/// <summary>
/// 应用数据路径：自动识别开发运行（在 bin 目录下）与打包发布，使用不同的用户数据目录，
/// 避免开发调试数据污染正式数据。
/// </summary>
public static class AppPaths
{
    private static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HiminnWorkspace");

    /// <summary>是否在开发目录（bin）运行；打包发布的 exe 不在 bin 下。</summary>
    public static bool IsDevelopment =>
        Environment.ProcessPath?.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>当前用户数据目录（开发：HiminnWorkspace-Dev；发布：HiminnWorkspace）。</summary>
    public static string DataDirectory => IsDevelopment ? Root + "-Dev" : Root;

    /// <summary>导入对象副本目录（快捷方式 / 脚本等小文件复制到此处，exe 不复制）。</summary>
    public static string ImportsDirectory => Path.Combine(DataDirectory, "imports");
}
