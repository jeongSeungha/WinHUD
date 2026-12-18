using System.Net.Http;

namespace WinHud.Experiments.CalendarProbe;

public sealed record WatchResult(bool Found, TimeSpan Elapsed, int Polls, int FailedPolls)
{
    public bool WithinLimit(TimeSpan limit) => Found && Elapsed <= limit;
}

/// <summary>무언가가 나타날 때까지 일정한 간격으로 확인하고, 걸린 시간을 돌려준다.</summary>
public static class PublishWatch
{
    public static async Task<WatchResult> RunAsync(
        Func<CancellationToken, Task<bool>> probe,
        Func<TimeSpan, CancellationToken, Task> delay,
        TimeProvider time,
        TimeSpan interval,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var start = time.GetUtcNow();
        var polls = 0;
        var failedPolls = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            polls++;
            try
            {
                if (await probe(cancellationToken).ConfigureAwait(false))
                {
                    return new WatchResult(true, time.GetUtcNow() - start, polls, failedPolls);
                }
            }
            catch (Exception ex) when (IsFailedPoll(ex, cancellationToken))
            {
                failedPolls++;
            }

            var elapsed = time.GetUtcNow() - start;
            if (elapsed >= timeout)
            {
                return new WatchResult(false, elapsed, polls, failedPolls);
            }

            await delay(interval, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>받지 못했거나 해석하지 못한 확인은 실패로 세고 계속한다. 사용자가 취소한 것은 실패가 아니다.</summary>
    private static bool IsFailedPoll(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or FormatException
        || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
