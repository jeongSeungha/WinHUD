using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>Windows 미디어 세션이 알려 준 값으로 재생 위치를 만든다(06 문서 4절). 다른 프로그램이 준 값이라 범위를 본다.</summary>
internal static class MediaTimelines
{
    /// <summary>이보다 긴 것은 길이로 보지 않는다.</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromDays(7);

    // 프로그램이 위치를 알린 적이 없으면 시각이 1601년으로 온다.
    private static readonly DateTimeOffset EarliestUpdate = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// 길이를 알려 주지 않았거나(생방송 등) 값이 말이 안 되면 null이다.
    /// 위치와 길이는 곡의 처음(start)부터 잰 것으로 바꾼다. 속도를 모르면 1이다.
    /// </summary>
    public static MediaTimeline? From(TimeSpan start, TimeSpan end, TimeSpan position, DateTimeOffset lastUpdated, double? rate)
    {
        if (start < TimeSpan.Zero || end <= start || end > MaxLength || lastUpdated < EarliestUpdate)
        {
            return null;
        }

        var inside = position < start ? start : position > end ? end : position;
        return new MediaTimeline(inside - start, end - start, lastUpdated, rate ?? 1);
    }
}
