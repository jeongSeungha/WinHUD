using System.Windows.Media;
using WinHud.Core.Display;

namespace WinHud.App.Drawing;

/// <summary>
/// 오버레이와 전체 화면 HUD의 색과 글꼴. 어두운 바탕에 청록 선이다(05 문서 6절, 06 문서 5절). 색은 개요의 그림과 같다.
/// </summary>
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

    /// <summary>전체 화면 HUD의 바탕색. 창이 이 색에 fullscreen.opacity를 적용한다.</summary>
    public static readonly Brush ScreenBackdrop = Frozen(0xFF, 0x05, 0x09, 0x0F);

    /// <summary>전체 화면 HUD의 패널 바탕. 불투명도가 0.75다.</summary>
    public static readonly Brush PanelBackdrop = Frozen(0xBF, 0x08, 0x12, 0x1D);

    /// <summary>패널의 가는 테두리.</summary>
    public static readonly Brush PanelBorder = Frozen(0x8C, 0x4F, 0xD8, 0xF0);

    /// <summary>머리글의 색.</summary>
    public static readonly Brush Header = Frozen(0xFF, 0x7F, 0xE3, 0xF7);

    /// <summary>장식에 쓰는 옅은 선.</summary>
    public static readonly Brush Faint = Frozen(0x59, 0x4F, 0xD8, 0xF0);

    /// <summary>패널 밖의 글자에 두르는 어두운 테두리.</summary>
    public static readonly Brush TextOutline = Frozen(0xB3, 0x05, 0x09, 0x0F);

    /// <summary>코어 뒤에 옅게 까는 원.</summary>
    public static readonly Brush CoreBackdrop = Frozen(0x6B, 0x08, 0x12, 0x1D);

    /// <summary>코어의 안쪽 원.</summary>
    public static readonly Brush CoreDisc = Frozen(0xCC, 0x08, 0x12, 0x1D);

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
