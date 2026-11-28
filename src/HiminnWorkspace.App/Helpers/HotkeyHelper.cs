namespace HiminnWorkspace.App.Helpers;

/// <summary>全局热键解析：支持 "Ctrl+Alt+H" 等组合，输出 RegisterHotKey 所需的修饰键与虚拟键码。</summary>
public static class HotkeyHelper
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;

    /// <summary>解析热键字符串；无效返回 false。</summary>
    public static bool TryParse(string? text, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        foreach (var part in parts)
        {
            var lower = part.ToLowerInvariant();
            switch (lower)
            {
                case "ctrl" or "control":
                    modifiers |= ModControl;
                    break;
                case "alt":
                    modifiers |= ModAlt;
                    break;
                case "shift":
                    modifiers |= ModShift;
                    break;
                case "win" or "windows":
                    modifiers |= ModWin;
                    break;
                default:
                    if (TryParseKey(part, out var keyCode))
                    {
                        virtualKey = keyCode;
                    }
                    else
                    {
                        return false;
                    }

                    break;
            }
        }

        return virtualKey != 0 && modifiers != 0;
    }

    private static bool TryParseKey(string part, out uint keyCode)
    {
        keyCode = 0;

        // 功能键 F1-F24
        if (part.Length >= 2 && (part[0] == 'F' || part[0] == 'f') &&
            int.TryParse(part[1..], out var f) && f >= 1 && f <= 24)
        {
            keyCode = (uint)(0x70 + f - 1);
            return true;
        }

        // 字母
        if (part.Length == 1 && char.IsLetter(part[0]))
        {
            keyCode = (uint)char.ToUpperInvariant(part[0]);
            return true;
        }

        // 数字
        if (part.Length == 1 && char.IsDigit(part[0]))
        {
            keyCode = (uint)part[0];
            return true;
        }

        return false;
    }
}
