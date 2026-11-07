namespace HiminnWorkspace.App.Helpers;

/// <summary>标签命名规则（Linux 文件命名风格）。</summary>
public static class TagRules
{
    private static readonly char[] InvalidChars = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };

    public static bool IsValid(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        var text = tag.Trim();
        if (text is "." or "..")
        {
            return false;
        }

        return !text.Any(c => InvalidChars.Contains(c) || char.IsControl(c));
    }
}
