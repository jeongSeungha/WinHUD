using System.Globalization;

namespace WinHud.Experiments.Assistant;

/// <summary>명령줄에서 `--이름 값` 모양의 옵션을 읽는다.</summary>
public static class Options
{
    public static bool Has(string[] args, string name) => Array.IndexOf(args, name) >= 0;

    public static string? Value(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    public static int Int(string[] args, string name, int fallback) =>
        int.TryParse(Value(args, name), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : fallback;
}
