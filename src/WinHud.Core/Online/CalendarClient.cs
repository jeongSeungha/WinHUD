using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace WinHud.Core.Online;

/// <summary>
/// 게시된 ICS 주소에서 일정을 받아 하루치를 뽑는다.
/// 주소와 일정 내용은 비밀이므로 예외 메시지에 넣지 않는다.
/// </summary>
public sealed class CalendarClient
{
    /// <summary>
    /// 찾는 범위를 앞뒤로 넓히는 폭. Ical.Net은 시간대 없는 시각을 시간대를 무시하고 비교하므로,
    /// 넉넉히 찾은 뒤 하루와 겹치는지는 여기서 직접 판정한다.
    /// </summary>
    private static readonly TimeSpan SearchSlack = TimeSpan.FromDays(2);

    private readonly HttpClient _http;

    public CalendarClient(HttpClient http) => _http = http;

    public async Task<IReadOnlyList<AgendaItem>> FetchDayAsync(Uri icsUri, DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(icsUri, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var ics = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ParseDay(ics, day, zone);
    }

    public static IReadOnlyList<AgendaItem> ParseDay(string ics, DateOnly day, TimeZoneInfo zone)
    {
        if (!ics.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("The content is not an iCalendar document.");
        }

        try
        {
            var calendar = Ical.Net.Calendar.Load(ics);
            if (calendar is null)
            {
                throw new FormatException("The content is not an iCalendar document.");
            }

            return ReadDay(calendar, day, zone);
        }
        catch (Exception ex) when (ex is not FormatException && ex is not OutOfMemoryException)
        {
            // 원래 예외의 메시지에는 일정 내용이 섞일 수 있어서 예외의 종류만 남긴다.
            throw new FormatException($"The iCalendar document could not be read ({ex.GetType().Name}).");
        }
    }

    public static AgendaItem? Next(IReadOnlyList<AgendaItem> items, DateTimeOffset now) =>
        items
            .Where(item => !item.IsAllDay && item.End > now)
            .OrderBy(item => item.Start)
            .FirstOrDefault();

    private static List<AgendaItem> ReadDay(Ical.Net.Calendar calendar, DateOnly day, TimeZoneInfo zone)
    {
        var dayStart = StartOfDay(day, zone);
        var dayEnd = StartOfDay(day.AddDays(1), zone);
        var searchFrom = new CalDateTime((dayStart - SearchSlack).UtcDateTime, CalDateTime.UtcTzId);
        var stopAt = dayEnd + SearchSlack;

        var items = new List<AgendaItem>();
        foreach (var occurrence in calendar.GetOccurrences<CalendarEvent>(searchFrom))
        {
            var start = ToOffset(occurrence.Period.StartTime, zone);
            if (start >= stopAt)
            {
                break;
            }

            if (occurrence.Source is not CalendarEvent source || !source.IsActive)
            {
                continue;
            }

            var endTime = occurrence.Period.EffectiveEndTime;
            var end = endTime is null ? start : ToOffset(endTime, zone);
            var overlapsDay = start < dayEnd && (end > dayStart || (end == start && start >= dayStart));
            if (!overlapsDay)
            {
                continue;
            }

            var isAllDay = !occurrence.Period.StartTime.HasTime;
            items.Add(new AgendaItem(source.Summary ?? string.Empty, start, end, isAllDay));
        }

        return items
            .OrderBy(item => item.IsAllDay ? 0 : 1)
            .ThenBy(item => item.Start)
            .ToList();
    }

    private static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private static DateTimeOffset ToOffset(CalDateTime time, TimeZoneInfo zone)
    {
        if (time.IsFloating)
        {
            // 시간대 없는 시각(종일 일정 포함)은 화면의 시간대에서의 시각으로 본다.
            var local = DateTime.SpecifyKind(time.Value, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        var utc = DateTime.SpecifyKind(time.AsUtc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(utc), zone);
    }
}
