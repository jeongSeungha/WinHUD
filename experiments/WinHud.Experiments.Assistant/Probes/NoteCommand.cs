using System.IO;
using System.Text;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 사람이 본 것을 결과 파일에 한 줄 더한다: 게임이 끊겼는지(hold 뒤), 원격으로 접속한 채 돌렸는지.
/// 정해 둔 키와 yes/no만 받는다. 판정 줄 바로 앞에 넣는다.
/// </summary>
internal static class NoteCommand
{
    private static readonly string[] Keys = { "gameStutter", "remote" };
    private static readonly string[] Values = { "yes", "no" };

    public static int Run(string[] args)
    {
        var key = Options.Value(args, "--key");
        var value = Options.Value(args, "--value");
        var path = Options.Value(args, "--out");
        if (key is null || value is null || path is null || !Keys.Contains(key) || !Values.Contains(value) || !File.Exists(path))
        {
            Console.WriteLine("usage: note --key gameStutter|remote --value yes|no --out <있는 결과 파일>");
            return Commands.UsageError;
        }

        File.WriteAllText(path, NoteLines.Insert(File.ReadAllText(path), key, value), new UTF8Encoding(false));
        return Commands.Ok;
    }
}

internal static class NoteLines
{
    public static string Insert(string text, string key, string value)
    {
        var line = $"{key}: {value}\n";
        var index = text.LastIndexOf("\nverdict: ", StringComparison.Ordinal);
        if (index < 0)
        {
            return text.Length == 0 || text.EndsWith('\n') ? text + line : text + "\n" + line;
        }

        return text[..(index + 1)] + line + text[(index + 1)..];
    }
}
