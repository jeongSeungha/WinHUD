using WinHud.Core.Metrics;

namespace WinHud.Core.Sensors;

/// <summary>
/// 센서 도우미에 연결해 받은 값을 저장소에 넣는다. 받은 줄은 믿지 않는 입력으로 다룬다.
/// 연결이 없으면 저장소에 실패를 넣어 화면이 "—"를 보이게 하고 RetryDelay마다 다시 연결한다(설계 7절).
/// </summary>
public sealed class SensorFeed
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly Func<CancellationToken, Task<Stream>> _connect;
    private readonly SensorSelector _selector;
    private readonly SnapshotStore _store;
    private readonly TimeProvider _time;
    private long _messages;
    private long _invalidLines;

    public SensorFeed(Func<CancellationToken, Task<Stream>> connect, SensorSelector selector, SnapshotStore store, TimeProvider time)
    {
        _connect = connect;
        _selector = selector;
        _store = store;
        _time = time;
    }

    /// <summary>연결됐을 때 불린다.</summary>
    public event Action? Connected;

    /// <summary>
    /// 연결이 없는 상태가 됐을 때 한 번 불린다. 상대가 연결을 닫은 것이면 null을, 오류였으면 그 예외를 준다.
    /// 다시 연결될 때까지 이어지는 실패에는 불리지 않는다.
    /// </summary>
    public event Action<Exception?>? Disconnected;

    /// <summary>올바른 메시지를 저장소에 넣은 뒤에 불린다.</summary>
    public event Action<SensorMessage>? MessageReceived;

    /// <summary>받은 올바른 메시지의 수.</summary>
    public long Messages => Interlocked.Read(ref _messages);

    /// <summary>버린 줄의 수. 형식이 틀린 줄과 길이 한도를 넘은 줄이다.</summary>
    public long InvalidLines => Interlocked.Read(ref _invalidLines);

    public async Task RunAsync(CancellationToken cancellation)
    {
        var down = false;
        try
        {
            while (true)
            {
                Exception? error = null;
                try
                {
                    var stream = await _connect(cancellation).ConfigureAwait(false);
                    await using (stream.ConfigureAwait(false))
                    {
                        down = false;
                        Connected?.Invoke();
                        await ReadAsync(stream, cancellation).ConfigureAwait(false);
                    }
                }
                catch (Exception caught) when (!cancellation.IsCancellationRequested)
                {
                    error = caught;
                }

                if (!down)
                {
                    down = true;
                    _store.Publish(MetricKeys.Sensors, MetricReading<SensorPanel>.Failed(_time.GetUtcNow()));
                    Disconnected?.Invoke(error);
                }

                await Task.Delay(RetryDelay, _time, cancellation).ConfigureAwait(false);
            }
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        {
            // 멈추라는 요청으로 끝났다.
        }
    }

    // 연결 하나에서 줄을 읽는다. 상대가 연결을 닫으면 돌아온다.
    private async Task ReadAsync(Stream stream, CancellationToken cancellation)
    {
        var reader = new BoundedLineReader(stream, SensorMessage.MaxLineLength);
        long discarded = 0;
        while (true)
        {
            var line = await reader.ReadLineAsync(cancellation).ConfigureAwait(false);
            Interlocked.Add(ref _invalidLines, reader.DiscardedLines - discarded);
            discarded = reader.DiscardedLines;
            if (line is null)
            {
                return;
            }

            if (!SensorMessage.TryParse(line, out var message))
            {
                Interlocked.Increment(ref _invalidLines);
                continue;
            }

            Interlocked.Increment(ref _messages);
            var panel = _selector.Select(message);
            _store.Publish(MetricKeys.Sensors, MetricReading<SensorPanel>.Ok(panel, _time.GetUtcNow()));
            MessageReceived?.Invoke(message);
        }
    }
}
