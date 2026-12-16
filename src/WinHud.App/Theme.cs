using System.Windows.Media;
using WinHud.Core.Display;

namespace WinHud.App;

/// <summary>오버레이의 색과 글꼴. 어두운 바탕에 청록 선이다(05 문서 6절). 색은 개요의 그림과 같다.</summary>
internal static class Theme
{
    /// <summary>오래된 값을 흐리게 보일 때의 불투명도.</summary>
    public const double StaleOpacity = 0.4;

    public static readonly Brush Backdrop = Frozen(0xFF, 0x0A, 0x11, 0x1C);
    public static readonly Brush Line = Frozen(0xFF, 0x4F, 0xD8, 0xF0);
    public static readonly Brush Divider = Frozen(0x4D, 0x4F, 0xD8, 0xF0);
    public static readonly Brush Track = Frozen(0xFF, 0x1F, 0x3A, 0x4D);
    public static readonly Brush Value = Frozen(0xFF, 0xE6, 0xF7, 0xFC);
    public static readonly Brush Label = Frozen(0xFF, 0x9F, 0xB6, 0xC3);
    public static readonly Brush Warn = Frozen(0xFF, 0xFF, 0xB0, 0x40);
    public static readonly Brush Critical = Frozen(0xFF, 0xFF, 0x5A, 0x5A);

    /// <summary>긴 형식의 네트워크 그래프에서 보내는 속도의 선. 받는 속도는 Line이다.</summary>
    public static readonly Brush Upload = Frozen(0xFF, 0xB4, 0x8C, 0xF0);

    /// <summary>숫자에 쓰는 고정폭 글꼴.</summary>
    public static readonly FontFamily Mono = new("Consolas");

    /// <summary>한글에 쓰는 글꼴.</summary>
    public static readonly FontFamily Korean = new("Malgun Gothic");

    /// <summary>게이지의 색. 경고 단계가 아니면 선의 색이다.</summary>
    public static Brush Gauge(ThresholdLevel level) => Level(level, Line);

    /// <summary>사용률 숫자의 색. 경고 단계가 아니면 값의 색이다.</summary>
    public static Brush Number(ThresholdLevel level) => Level(level, Value);

    private static Brush Level(ThresholdLevel level, Brush normal) => level switch
    {
        ThresholdLevel.Critical => Critical,
        ThresholdLevel.Warn => Warn,
        _ => normal,
    };

    private static SolidColorBrush Frozen(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }
}
