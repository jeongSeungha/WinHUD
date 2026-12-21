using System.IO;
using WinHud.Experiments.Assistant.Probes;

namespace WinHud.Experiments.Assistant;

/// <summary>명령 이름을 실험에 연결한다. 종료 코드는 1단계 실험 프로그램과 같다.</summary>
public static class Commands
{
    /// <summary>통과 기준을 만족했다.</summary>
    public const int Ok = 0;

    /// <summary>끝까지 돌았지만 통과 기준에 못 미쳤다.</summary>
    public const int NotMet = 1;

    /// <summary>명령이나 준비가 잘못됐다(모델 파일 없음, 키 없음 등).</summary>
    public const int UsageError = 2;

    /// <summary>도중에 멈췄다.</summary>
    public const int Crashed = 3;

    private static readonly Dictionary<string, Func<string[], int>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["loop"] = LoopCommand.Run,
        ["local"] = LocalCommand.Run,
        ["korean"] = KoreanCommand.Run,
        ["note"] = NoteCommand.Run,
        ["preflight"] = PreflightCommand.Run,
        ["hold"] = HoldCommand.Run,
        ["badfile"] = BadFileCommand.Run,
        ["badfile-child"] = BadFileCommand.RunChild,
        ["key-set"] = KeyCommand.Set,
        ["key-clear"] = KeyCommand.Clear,
        ["cloud"] = CloudCommand.Run,
    };

    public static IReadOnlyCollection<string> Names => Table.Keys;

    public static int Run(string[] args, TextWriter output)
    {
        if (args.Length == 0 || !Table.TryGetValue(args[0], out var command))
        {
            output.WriteLine("usage: WinHud.Experiments.Assistant <" + string.Join("|", Table.Keys.Order(StringComparer.Ordinal)) + "> [options]");
            return UsageError;
        }

        return command(args[1..]);
    }
}
