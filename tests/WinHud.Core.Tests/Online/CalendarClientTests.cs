using System.Net;
using WinHud.Core.Online;

namespace WinHud.Core.Tests.Online;

public class CalendarClientTests
{
    private static readonly TimeSpan KstOffset = TimeSpan.FromHours(9);
    private static readonly TimeZoneInfo Kst = TimeZoneInfo.CreateCustomTimeZone("KST", KstOffset, "KST", "KST");
    private static readonly DateOnly Day = new(2026, 12, 15);
    private static readonly Uri Address = new("https://calendar.example.test/published/calendar.ics");

    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 12, day, hour, minute, 0, KstOffset);

    private static List<AgendaItem> Fixture() =>
        CalendarClient.ParseDay(StubHandler.Fixture("outlook-calendar.ics"), Day, Kst).ToList();

    [Fact]
    public void Day_lists_overlapping_events_all_day_first_then_by_start()
    {
        var expected = new List<AgendaItem>
        {
            new AgendaItem("휴가", At(15, 0), At(16, 0), true),
            new AgendaItem("밤샘 배포", At(14, 23), At(15, 1), false),
            new AgendaItem("주간 점검", At(15, 10), At(15, 10, 30), false),
            new AgendaItem("회의", At(15, 14), At(15, 15), false),
            new AgendaItem("UTC 일정", At(15, 17), At(15, 18), false),
        };

        Assert.Equal(expected, Fixture());
    }

    [Fact]
    public void Cancelled_and_other_day_events_are_left_out()
    {
        var titles = Fixture().Select(item => item.Title).ToList();

        Assert.DoesNotContain("취소된 일정", titles);
        Assert.DoesNotContain("내일 일정", titles);
    }

    [Fact]
    public void A_day_without_events_is_empty()
    {
        var items = CalendarClient.ParseDay(StubHandler.Fixture("outlook-calendar.ics"), new DateOnly(2026, 12, 17), Kst);

        Assert.Empty(items);
    }

    [Theory]
    [InlineData("<html><body>Sign in</body></html>")]
    [InlineData("")]
    public void Content_that_is_not_a_calendar_is_a_format_error(string content)
    {
        Assert.Throws<FormatException>(() => CalendarClient.ParseDay(content, Day, Kst));
    }

    [Fact]
    public void A_document_with_two_calendars_is_a_format_error()
    {
        const string one = "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:test\r\nEND:VCALENDAR\r\n";

        Assert.Throws<FormatException>(() => CalendarClient.ParseDay(one + one, Day, Kst));
    }

    [Theory]
    [InlineData(9, 0, "주간 점검")]
    [InlineData(10, 15, "주간 점검")]
    [InlineData(10, 30, "회의")]
    [InlineData(14, 30, "회의")]
    [InlineData(15, 0, "UTC 일정")]
    public void Next_is_the_first_timed_event_that_has_not_ended(int hour, int minute, string expectedTitle)
    {
        var next = CalendarClient.Next(Fixture(), At(15, hour, minute));

        Assert.Equal(expectedTitle, next?.Title);
    }

    [Fact]
    public void Next_is_missing_after_the_last_event_and_never_an_all_day_event()
    {
        Assert.Null(CalendarClient.Next(Fixture(), At(15, 18, 30)));
    }

    [Fact]
    public async Task Fetch_downloads_the_address_and_returns_the_day()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(StubHandler.Fixture("outlook-calendar.ics")),
        });
        var client = new CalendarClient(new HttpClient(handler));

        var items = await client.FetchDayAsync(Address, Day, Kst, CancellationToken.None);

        Assert.Equal(5, items.Count);
        Assert.Equal(Address, Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task Fetch_surfaces_http_errors()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var client = new CalendarClient(new HttpClient(handler));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.FetchDayAsync(Address, Day, Kst, CancellationToken.None));
    }
}
