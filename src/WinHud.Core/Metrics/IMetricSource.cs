namespace WinHud.Core.Metrics;

/// <summary>수집기의 공통 모양. 한 수집기는 항목 하나를 맡는다.</summary>
public interface IMetricSource
{
    string Name { get; }

    TimeSpan Interval { get; }

    /// <summary>값을 읽어 저장소에 넣는다. 읽지 못하면 예외를 던지고, 이 환경에서 지원되지 않으면 NotSupportedException을 던진다.</summary>
    Task PollAsync(CancellationToken cancellationToken);

    void PublishFailed();

    void PublishUnsupported();
}
