using WinHud.Core.Online;

namespace WinHud.Core.Display;

/// <summary>타임라인 위의 일정 하나. Start와 End는 하루(0시~24시)에서의 자리(0~1)다.</summary>
public readonly record struct TimeBlock(double Start, double End);

/// <summary>
/// 오늘 하루의 가로 타임라인(06 문서 5절). Blocks는 시각이 있는 일정이고 시작 순이다.
/// Now는 지금 시각의 자리(0~1)다. AllDay는 오늘에 걸친 종일 일정의 제목이다.
/// </summary>
public sealed record AgendaTimeline(ViewList<TimeBlock> Blocks, double Now, ViewList<string> AllDay)
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    /// <summary>
    /// now의 날짜를 하루로 본다. 자정을 넘는 일정은 오늘에 걸친 부분만 남기고, 오늘과 겹치지 않는 일정은 뺀다.
    /// 일정을 받은 뒤 날짜가 바뀌었으면 어제의 일정이 남아 있을 수 있다.
    /// </summary>
    public static AgendaTimeline Build(IReadOnlyList<AgendaItem> items, DateTimeOffset now)
    {
        var dayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
        var dayEnd = dayStart + Day;
        var today = items.Where(item => item.Start < dayEnd && item.End > dayStart).ToList();

        var blocks = today
            .Where(item => !item.IsAllDay)
            .OrderBy(item => item.Start)
            .Select(item => new TimeBlock(Place(item.Start, dayStart), Place(item.End, dayStart)));
        var allDay = today.Where(item => item.IsAllDay).Select(item => item.Title);

        return new AgendaTimeline(new ViewList<TimeBlock>(blocks), Place(now, dayStart), new ViewList<string>(allDay));
    }

    private static double Place(DateTimeOffset time, DateTimeOffset dayStart) =>
        Math.Clamp((time - dayStart) / Day, 0, 1);
}
