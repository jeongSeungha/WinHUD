using System.Globalization;

namespace WinHud.App;

/// <summary>check 명령의 옵션(05 문서 9절).</summary>
internal sealed record CheckOptions(int Seconds, string OutPath, bool Smoke)
{
    public const int DefaultSeconds = 60;

    /// <summary>처음 5초는 CPU 사용률 계산에서 빼므로 그보다 넉넉히 길어야 한다.</summary>
    public const int MinSeconds = 10;

    public const int MaxSeconds = 3600;

    /// <summary>
    /// check 뒤에 온 인자를 읽는다. 모르는 옵션, 값이 빠진 옵션, 범위를 벗어난 시간이 있으면 null이다.
    /// defaultOutPath는 --out이 없을 때 쓰는 결과 파일이다.
    /// </summary>
    public static CheckOptions? Parse(IReadOnlyList<string> args, string defaultOutPath)
    {
        var seconds = DefaultSeconds;
        var outPath = defaultOutPath;
        var smoke = false;
        for (var index = 0; index < args.Count; index++)
        {
            switch (args[index])
            {
                case "--smoke":
                    smoke = true;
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

        return new CheckOptions(seconds, outPath, smoke);
    }
}
