using System.Globalization;

namespace WinHud.App.Checks;

/// <summary>
/// check 명령의 옵션(05 문서 9절, 06 문서 8절). Fullscreen이면 오버레이 대신 전체 화면 HUD를 본다(--fullscreen).
/// </summary>
internal sealed record CheckOptions(int Seconds, string OutPath, bool Smoke, bool Fullscreen = false)
{
    public const int DefaultSeconds = 60;

    /// <summary>전체 화면 HUD를 열어 두는 기본 시간.</summary>
    public const int FullscreenDefaultSeconds = 30;

    /// <summary>처음 5초는 CPU 사용률 계산에서 빼므로 그보다 넉넉히 길어야 한다.</summary>
    public const int MinSeconds = 10;

    public const int MaxSeconds = 3600;

    /// <summary>
    /// check 뒤에 온 인자를 읽는다. 모르는 옵션, 값이 빠진 옵션, 범위를 벗어난 시간이 있으면 null이다.
    /// defaultOutPath와 fullscreenOutPath는 --out이 없을 때 쓰는 결과 파일이다(오버레이, 전체 화면).
    /// </summary>
    public static CheckOptions? Parse(IReadOnlyList<string> args, string defaultOutPath, string fullscreenOutPath)
    {
        int? seconds = null;
        string? outPath = null;
        var smoke = false;
        var fullscreen = false;
        for (var index = 0; index < args.Count; index++)
        {
            switch (args[index])
            {
                case "--smoke":
                    smoke = true;
                    break;
                case "--fullscreen":
                    fullscreen = true;
                    break;
                case "--seconds" when index + 1 < args.Count
                    && int.TryParse(args[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var given)
                    && given is >= MinSeconds and <= MaxSeconds:
                    seconds = given;
                    index++;
                    break;
                case "--out" when index + 1 < args.Count && args[index + 1].Length > 0:
                    outPath = args[index + 1];
                    index++;
                    break;
                default:
                    return null;
            }
        }

        // 시간과 결과 파일의 기본값은 무엇을 보는지에 따라 다르다.
        return new CheckOptions(
            seconds ?? (fullscreen ? FullscreenDefaultSeconds : DefaultSeconds),
            outPath ?? (fullscreen ? fullscreenOutPath : defaultOutPath),
            smoke,
            fullscreen);
    }
}
