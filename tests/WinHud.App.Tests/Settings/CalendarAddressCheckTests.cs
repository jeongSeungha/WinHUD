using System.Net;
using WinHud.App.Settings;
using WinHud.Core.Online;

namespace WinHud.App.Tests.Settings;

public class CalendarAddressCheckTests
{
    private const string Secret = "https://calendar.example.test/secret-token/calendar.ics";

    private static readonly DateTimeOffset Noon = new(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(9));

    private static readonly IReadOnlyList<AgendaItem> Two = new[]
    {
        new AgendaItem("first", Noon, Noon.AddHours(1), false),
        new AgendaItem("second", Noon.AddHours(2), Noon.AddHours(3), false),
    };

    private static Task<CalendarAddressResult> Run(Func<CancellationToken, Task<IReadOnlyList<AgendaItem>>> fetch) =>
        CalendarAddressCheck.RunAsync(fetch, CancellationToken.None);

    private static Func<CancellationToken, Task<IReadOnlyList<AgendaItem>>> Failing(Exception error) =>
        _ => Task.FromException<IReadOnlyList<AgendaItem>>(error);

    [Fact]
    public async Task An_address_that_gives_a_calendar_is_accepted_with_the_number_of_items()
    {
        var result = await Run(_ => Task.FromResult(Two));

        Assert.True(result.Accepted);
        Assert.Same(Two, result.Items);
        Assert.Equal(CalendarAddressCheck.Saved(2), result.Message);
        Assert.Contains("2", result.Message);
    }

    [Fact]
    public async Task A_calendar_with_nothing_today_is_still_accepted()
    {
        var result = await Run(_ => Task.FromResult<IReadOnlyList<AgendaItem>>(Array.Empty<AgendaItem>()));

        Assert.True(result.Accepted);
        Assert.Equal(CalendarAddressCheck.Saved(0), result.Message);
    }

    [Fact]
    public async Task A_failed_response_is_refused_with_its_status_number()
    {
        var result = await Run(Failing(new HttpRequestException(Secret, null, HttpStatusCode.NotFound)));

        Assert.False(result.Accepted);
        Assert.Null(result.Items);
        Assert.Equal(CalendarAddressCheck.HttpFailed(404), result.Message);
        Assert.Contains("404", result.Message);
    }

    [Fact]
    public async Task A_failed_connection_is_refused()
    {
        var result = await Run(Failing(new HttpRequestException(Secret)));

        Assert.False(result.Accepted);
        Assert.Equal(CalendarAddressCheck.NoConnection, result.Message);
    }

    [Fact]
    public async Task A_connection_lost_while_reading_is_refused()
    {
        var result = await Run(Failing(new IOException(Secret)));

        Assert.False(result.Accepted);
        Assert.Equal(CalendarAddressCheck.NoConnection, result.Message);
    }

    [Fact]
    public async Task Content_that_is_not_a_calendar_is_refused()
    {
        var result = await Run(Failing(new FormatException(Secret)));

        Assert.False(result.Accepted);
        Assert.Equal(CalendarAddressCheck.NotCalendar, result.Message);
    }

    [Fact]
    public async Task No_answer_in_time_is_refused()
    {
        // HttpClient는 시간 한도가 지나면 취소 예외를 던진다.
        var result = await Run(Failing(new TaskCanceledException(Secret)));

        Assert.False(result.Accepted);
        Assert.Equal(CalendarAddressCheck.NoResponse, result.Message);
    }

    [Fact]
    public async Task Closing_the_window_while_waiting_cancels_instead_of_answering()
    {
        using var closed = new CancellationTokenSource();
        var waiting = CalendarAddressCheck.RunAsync(
            async cancellation =>
            {
                await Task.Delay(Timeout.Infinite, cancellation);
                return Two;
            },
            closed.Token);

        closed.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task The_reason_never_carries_the_message_of_the_error(int which)
    {
        Exception error = which switch
        {
            0 => new HttpRequestException(Secret, null, HttpStatusCode.Forbidden),
            1 => new HttpRequestException(Secret),
            2 => new IOException(Secret),
            3 => new FormatException(Secret),
            _ => new TaskCanceledException(Secret),
        };

        var result = await Run(Failing(error));

        Assert.DoesNotContain("example", result.Message);
        Assert.DoesNotContain("secret", result.Message);
    }

    [Fact]
    public async Task Other_errors_are_not_hidden()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run(Failing(new InvalidOperationException())));
    }
}
