using WinHud.Core.Metrics;

namespace WinHud.App.Pipeline;

/// <summary>
/// 수집기를 감싸서 실패로 바뀐 때와 돌아온 때만 로그에 남긴다(05 문서 8절). 되풀이되는 같은 실패는 남기지 않는다.
/// 읽는 중인지도 알려 준다. 수집기를 닫기 전에 읽기가 끝나기를 기다리는 데 쓴다.
/// </summary>
internal sealed class LoggedSource : IMetricSource
{
    private readonly IMetricSource _inner;
    private readonly Action<string> _log;
    private int _polling;

    // 주기 관리자는 한 수집기를 한 번에 하나씩만 읽는다. 그래서 잠그지 않는다.
    private bool _failing;

    public LoggedSource(IMetricSource inner, Action<string> log)
    {
        _inner = inner;
        _log = log;
    }

    public string Name => _inner.Name;

    public TimeSpan Interval => _inner.Interval;

    public bool IsPolling => Volatile.Read(ref _polling) > 0;

    public async Task PollAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _polling);
        try
        {
            await _inner.PollAsync(cancellationToken).ConfigureAwait(false);
            if (_failing)
            {
                _failing = false;
                _log($"source {Name}: recovered");
            }
        }
        catch (NotSupportedException)
        {
            // 주기 관리자가 이 수집기를 다시 읽지 않으므로 한 번만 남는다.
            _log($"source {Name}: not supported here");
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 멈추라는 요청이다. 실패가 아니다.
            throw;
        }
        catch (Exception error)
        {
            if (!_failing)
            {
                _failing = true;
                _log($"source {Name}: failed ({ErrorText.Kind(error)})");
            }

            throw;
        }
        finally
        {
            Interlocked.Decrement(ref _polling);
        }
    }

    public void PublishFailed() => _inner.PublishFailed();

    public void PublishUnsupported() => _inner.PublishUnsupported();
}
