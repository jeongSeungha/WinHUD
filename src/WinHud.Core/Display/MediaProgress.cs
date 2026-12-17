using System.Globalization;
using WinHud.Core.Metrics;

namespace WinHud.Core.Display;

/// <summary>지금의 재생 위치와 전체 길이.</summary>
public readonly record struct MediaPosition(TimeSpan Position, TimeSpan Duration)
{
    /// <summary>진행 막대가 찬 비율(0~1).</summary>
    public double Fraction => Duration <= TimeSpan.Zero ? 0 : Math.Clamp(Position / Duration, 0, 1);
}

/// <summary>
/// 미디어의 지금 위치를 계산한다(06 문서 4절). Windows 미디어 세션은 위치를 계속 알려 주지 않는다.
/// 그래서 "마지막으로 알려 준 위치 + 그 뒤로 흐른 시간 × 재생 속도"로 계산한다.
/// </summary>
public static class MediaProgress
{
    /// <summary>이보다 큰 재생 속도는 이 값으로 본다.</summary>
    public const double MaxRate = 16;

    /// <summary>전체 길이를 모르면 null이다. 멈춰 있으면 흐른 시간을 더하지 않고, 전체 길이를 넘지 않는다.</summary>
    public static MediaPosition? At(MediaInfo media, DateTimeOffset now)
    {
        if (media.Timeline is not { } timeline || timeline.Duration <= TimeSpan.Zero)
        {
            return null;
        }

        var seconds = timeline.Position.TotalSeconds;
        var elapsed = (now - timeline.UpdatedAt).TotalSeconds;

        // 시계가 알려 준 시각보다 뒤에 있으면(elapsed가 음수) 더하지 않는다.
        if (media.IsPlaying && elapsed > 0)
        {
            seconds += elapsed * Rate(timeline.Rate);
        }

        seconds = Math.Clamp(seconds, 0, timeline.Duration.TotalSeconds);
        return new MediaPosition(TimeSpan.FromSeconds(seconds), timeline.Duration);
    }

    /// <summary>"1:24"나 "1:02:03" 모양. 초 아래는 버린다.</summary>
    public static string Format(TimeSpan time)
    {
        var total = time <= TimeSpan.Zero ? 0 : (long)Math.Floor(time.TotalSeconds);
        var hours = total / 3600;
        var minutes = total / 60 % 60;
        var seconds = total % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes}:{seconds:00}");
    }

    // 다른 프로그램이 준 값이다. 숫자가 아니거나 음수면 1로 본다.
    private static double Rate(double rate) => double.IsFinite(rate) && rate >= 0 ? Math.Min(rate, MaxRate) : 1;
}
