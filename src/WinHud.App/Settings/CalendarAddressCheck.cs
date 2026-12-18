using System.IO;
using System.Net.Http;
using WinHud.Core.Online;

namespace WinHud.App.Settings;

/// <summary>일정 주소에서 일정을 한 번 받아 본 결과. Items가 null이면 받지 못한 것이고 주소를 저장하지 않는다.</summary>
internal sealed record CalendarAddressResult(IReadOnlyList<AgendaItem>? Items, string Message)
{
    public bool Accepted => Items is not null;
}

/// <summary>
/// 일정 주소를 저장하기 전에 그 주소에서 일정을 한 번 받아 본다(05 문서 7절).
/// 받지 못하면 이유의 종류만 알린다. 예외의 메시지에는 접속한 곳이 들어갈 수 있어서 쓰지 않는다.
/// </summary>
internal static class CalendarAddressCheck
{
    public const string WrongForm = "https://로 시작하는 주소만 저장합니다(2,048자까지).";
    public const string NoConnection = "연결하지 못했습니다. 저장하지 않았습니다.";
    public const string NoResponse = "응답이 없습니다. 저장하지 않았습니다.";
    public const string NotCalendar = "일정 형식이 아닙니다. 저장하지 않았습니다.";
    public const string NotSaved = "저장하지 못했습니다.";
    public const string Removed = "지웠습니다.";
    public const string Checking = "주소에서 일정을 받아 보는 중…";

    public static string Saved(int items) => $"저장했습니다. 오늘 일정 {items}개.";

    public static string HttpFailed(int status) => $"주소에서 일정을 받지 못했습니다(HTTP {status}). 저장하지 않았습니다.";

    /// <summary>fetch는 주소에서 오늘 일정을 받는 일이다. 창이 닫혀서 취소된 것이면 취소 예외를 그대로 던진다.</summary>
    public static async Task<CalendarAddressResult> RunAsync(
        Func<CancellationToken, Task<IReadOnlyList<AgendaItem>>> fetch,
        CancellationToken cancellation)
    {
        try
        {
            var items = await fetch(cancellation).ConfigureAwait(false);
            return new CalendarAddressResult(items, Saved(items.Count));
        }
        catch (HttpRequestException error)
        {
            return Rejected(error.StatusCode is { } status ? HttpFailed((int)status) : NoConnection);
        }
        catch (IOException)
        {
            // 받는 도중에 연결이 끊겼다.
            return Rejected(NoConnection);
        }
        catch (FormatException)
        {
            return Rejected(NotCalendar);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            // 취소를 청하지 않았는데 취소됐으면 HttpClient의 시간 한도가 지난 것이다.
            return Rejected(NoResponse);
        }
    }

    private static CalendarAddressResult Rejected(string message) => new(null, message);
}
