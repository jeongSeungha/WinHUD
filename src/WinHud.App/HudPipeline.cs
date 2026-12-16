using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Net.Http;
using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;
using WinHud.Sources.Windows;

namespace WinHud.App;

/// <summary>
/// 설정 하나로 만든 수집 한 벌: 수집기, 주기 관리자, 센서 도우미와의 연결(05 문서 4절).
/// 오버레이가 보이는 동안에만 읽는다. 설정이 바뀌면 이것을 닫고 새로 만든다. 저장소는 밖에서 받아 쓰므로 값이 이어진다.
/// 메서드는 한 번에 하나씩만 부른다. 앱은 화면 스레드에서 차례로 부른다.
/// </summary>
internal sealed class HudPipeline : IAsyncDisposable
{
    /// <summary>오버레이가 보일 때 읽는 수집기. 일정 수집기는 일정 주소가 있을 때만 있고, 있으면 함께 읽는다.</summary>
    public static readonly IReadOnlyList<string> OverlaySources = new[]
    {
        MetricKeys.CpuTotal.Name,
        MetricKeys.Memory.Name,
        MetricKeys.Gpu.Name,
        MetricKeys.Network.Name,
    };

    /// <summary>
    /// 수집을 시작할 때의 첫 연결을 되풀이해 보는 횟수와 간격(3초). 도우미는 한 번에 한 연결만 받고,
    /// 앞의 연결이 끊긴 것을 다음에 보낼 때(최대 2초 뒤)에야 안다. 그동안은 파이프가 바쁘다고 나온다.
    /// </summary>
    public const int FirstConnectAttempts = 7;
    public static readonly TimeSpan FirstConnectGap = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan AgendaTimeout = TimeSpan.FromSeconds(30);

    // 닫을 때 읽는 중인 수집기를 기다리는 한도.
    private static readonly TimeSpan DrainLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DrainGap = TimeSpan.FromMilliseconds(20);

    private readonly List<LoggedSource> _sources;
    private readonly PollScheduler _scheduler;
    private readonly SensorFeed _feed;
    private readonly Func<CancellationToken, Task<Stream>> _connectSensors;
    private readonly TimeProvider _time;
    private readonly IDisposable[] _owned;
    private readonly List<string> _subscribed = new();
    private readonly List<IDisposable> _subscriptions = new();
    private CancellationTokenSource? _collecting;
    private Task _loops = Task.CompletedTask;
    private int _firstConnect;
    private int _sensorServerId;
    private volatile bool _sensorsConnected;

    /// <summary>owned는 이 한 벌이 닫힐 때 함께 닫을 것이다.</summary>
    public HudPipeline(
        IEnumerable<IMetricSource> sources,
        Func<CancellationToken, Task<Stream>> connectSensors,
        SensorSettings sensorSettings,
        SnapshotStore store,
        TimeProvider time,
        Action<string> log,
        params IDisposable[] owned)
    {
        _sources = sources.Select(source => new LoggedSource(source, log)).ToList();
        _scheduler = new PollScheduler(_sources, time);
        _connectSensors = connectSensors;
        _time = time;
        _owned = owned;

        _feed = new SensorFeed(ConnectSensorsAsync, new SensorSelector(sensorSettings), store, time);
        _feed.Connected += () =>
        {
            _sensorsConnected = true;
            log("sensors: connected");
        };
        _feed.Disconnected += error =>
        {
            _sensorsConnected = false;
            log(error is null ? "sensors: disconnected" : $"sensors: disconnected ({ErrorText.Kind(error)})");
        };

        var intervals = _sources.ToDictionary(source => source.Name, source => source.Interval);
        intervals[MetricKeys.Sensors.Name] = SensorPipe.SendInterval;
        Intervals = intervals;
        AgendaConfigured = intervals.ContainsKey(MetricKeys.Agenda.Name);
    }

    /// <summary>항목 이름별 주기. 화면이 오래된 값을 가리는 데 쓴다.</summary>
    public IReadOnlyDictionary<string, TimeSpan> Intervals { get; }

    /// <summary>일정 수집기가 있는지. 일정 주소가 있을 때만 있다.</summary>
    public bool AgendaConfigured { get; }

    public bool IsCollecting => _collecting is not null;

    /// <summary>지금 읽고 있는 수집기의 이름.</summary>
    public IReadOnlyList<string> Subscribed => _subscribed.ToArray();

    /// <summary>센서 도우미와 연결되어 있는지.</summary>
    public bool SensorsConnected => _sensorsConnected;

    /// <summary>마지막으로 연결한 도우미의 프로세스 번호. 알 수 없으면 null이다. check 명령이 도우미의 CPU 시간을 재는 데 쓴다.</summary>
    public int? SensorServerProcessId
    {
        get
        {
            var id = Volatile.Read(ref _sensorServerId);
            return id == 0 ? null : id;
        }
    }

    /// <summary>이 PC에서 쓰는 한 벌. 일정 주소가 없으면 일정 수집기를 만들지 않는다.</summary>
    public static HudPipeline Create(HudSettings settings, Uri? calendarAddress, SnapshotStore store, TimeProvider time, Action<string> log)
    {
        var windows = new WindowsSources(store, time, settings.PingHost);
        var sources = new List<IMetricSource>(windows.All);
        var owned = new List<IDisposable> { windows };
        if (calendarAddress is not null)
        {
            // 요청에 헤더를 더하지 않는다. 실험과 같은 조건이다.
            var http = new HttpClient { Timeout = AgendaTimeout };
            owned.Add(http);
            sources.Add(new AgendaSource(new CalendarClient(http), calendarAddress, TimeZoneInfo.Local, store, time));
        }

        var helper = SensorPipe.InstalledExecutable(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        return new HudPipeline(
            sources,
            async cancellation => await SensorPipeClient.ConnectAsync(SensorPipe.Name, helper, cancellation).ConfigureAwait(false),
            settings.Sensor,
            store,
            time,
            log,
            owned.ToArray());
    }

    /// <summary>오버레이가 보인다. 오버레이의 항목을 읽기 시작하고 도우미에 연결한다.</summary>
    public void StartCollecting()
    {
        if (_collecting is not null)
        {
            return;
        }

        var stop = new CancellationTokenSource();
        _collecting = stop;
        foreach (var name in OverlaySources.Append(MetricKeys.Agenda.Name))
        {
            if (Intervals.ContainsKey(name))
            {
                _subscriptions.Add(_scheduler.Subscribe(name));
                _subscribed.Add(name);
            }
        }

        Volatile.Write(ref _firstConnect, 1);

        // 화면 스레드에서 읽지 않도록 스레드 풀에서 돌린다.
        _loops = Task.WhenAll(
            Task.Run(() => _scheduler.RunAsync(stop.Token)),
            Task.Run(() => _feed.RunAsync(stop.Token)));
    }

    /// <summary>
    /// 오버레이가 숨었다. 아무것도 읽지 않고 도우미와의 연결도 끊는다. 도우미는 연결이 없으면 센서를 읽지 않는다.
    /// 읽는 중이던 것이 끝난 뒤에 돌아온다.
    /// </summary>
    public async Task StopCollectingAsync()
    {
        var stop = _collecting;
        if (stop is null)
        {
            return;
        }

        _collecting = null;
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
        _subscribed.Clear();

        stop.Cancel();
        await _loops.ConfigureAwait(false);
        for (var waited = TimeSpan.Zero; waited < DrainLimit && _sources.Any(source => source.IsPolling); waited += DrainGap)
        {
            await Task.Delay(DrainGap).ConfigureAwait(false);
        }

        _sensorsConnected = false;
        stop.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await StopCollectingAsync().ConfigureAwait(false);
        foreach (var resource in _owned)
        {
            resource.Dispose();
        }
    }

    private async Task<Stream> ConnectSensorsAsync(CancellationToken cancellation)
    {
        var stream = await ConnectOrWaitAsync(cancellation).ConfigureAwait(false);
        Volatile.Write(ref _sensorServerId, ServerProcessId(stream));
        return stream;
    }

    // 연결의 상대가 이름 있는 파이프의 서버일 때만 알 수 있다. 모르면 0이다.
    private static int ServerProcessId(Stream stream)
    {
        if (stream is not NamedPipeClientStream pipe)
        {
            return 0;
        }

        try
        {
            return PipeServerProcess.Id(pipe.SafePipeHandle);
        }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidOperationException or ObjectDisposedException)
        {
            return 0;
        }
    }

    private async Task<Stream> ConnectOrWaitAsync(CancellationToken cancellation)
    {
        if (Interlocked.Exchange(ref _firstConnect, 0) == 0)
        {
            return await _connectSensors(cancellation).ConfigureAwait(false);
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await _connectSensors(cancellation).ConfigureAwait(false);
            }
            catch (TimeoutException) when (attempt < FirstConnectAttempts)
            {
                await Task.Delay(FirstConnectGap, _time, cancellation).ConfigureAwait(false);
            }
        }
    }
}
