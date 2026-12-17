using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Net.Http;
using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;
using WinHud.Sources.Windows;

namespace WinHud.App.Pipeline;

/// <summary>수집 한 벌이 읽는 범위(06 문서 4절). 화면에 보이는 항목만 읽는다.</summary>
internal enum CollectMode
{
    /// <summary>아무것도 읽지 않는다. 전체 화면 HUD는 닫혀 있고, 다른 앱이 전체 화면이라 오버레이도 숨었다.</summary>
    Idle,

    /// <summary>오버레이의 항목을 읽는다.</summary>
    Overlay,

    /// <summary>전체 화면 HUD가 열려 있다. 오버레이의 항목에 전체 화면의 항목을 더해 읽는다.</summary>
    Full,
}

/// <summary>
/// 설정 하나로 만든 수집 한 벌: 수집기, 주기 관리자, 센서 도우미와의 연결(05 문서 4절, 06 문서 4절).
/// 화면에 보이는 것만 읽는다. 설정이 바뀌면 이것을 닫고 새로 만든다. 저장소는 밖에서 받아 쓰므로 값이 이어진다.
/// 메서드는 한 번에 하나씩만 부른다. 앱은 화면 스레드에서 차례로 부른다.
/// </summary>
internal sealed class HudPipeline : IAsyncDisposable
{
    /// <summary>
    /// 오버레이가 보일 때 읽는 수집기. 활성 창은 오버레이에 보이지 않지만, 전체 화면 HUD를 트레이 메뉴로 열 때
    /// "열기 직전에 쓰던 창"을 보여주려고 미리 읽어 둔다. 일정 수집기는 일정 주소가 있을 때만 있다.
    /// </summary>
    public static readonly IReadOnlyList<string> OverlaySources = new[]
    {
        MetricKeys.CpuTotal.Name,
        MetricKeys.Memory.Name,
        MetricKeys.Gpu.Name,
        MetricKeys.Network.Name,
        MetricKeys.ActiveWindow.Name,
        MetricKeys.Agenda.Name,
    };

    /// <summary>전체 화면 HUD가 열려 있을 때만 더 읽는 수집기. 날씨 수집기는 설정에 좌표가 있을 때만 있다.</summary>
    public static readonly IReadOnlyList<string> FullOnlySources = new[]
    {
        MetricKeys.CpuCores.Name,
        MetricKeys.Disks.Name,
        MetricKeys.Ping.Name,
        MetricKeys.Processes.Name,
        MetricKeys.Media.Name,
        MetricKeys.Weather.Name,
    };

    private static readonly IReadOnlyList<string> FullSources = OverlaySources.Concat(FullOnlySources).ToArray();

    /// <summary>
    /// 수집을 시작할 때의 첫 연결을 되풀이해 보는 횟수와 간격(3초). 도우미는 한 번에 한 연결만 받고,
    /// 앞의 연결이 끊긴 것을 다음에 보낼 때(최대 2초 뒤)에야 안다. 그동안은 파이프가 바쁘다고 나온다.
    /// </summary>
    public const int FirstConnectAttempts = 7;
    public static readonly TimeSpan FirstConnectGap = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(30);

    // 닫을 때 읽는 중인 수집기를 기다리는 한도.
    private static readonly TimeSpan DrainLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DrainGap = TimeSpan.FromMilliseconds(20);

    private readonly List<LoggedSource> _sources;
    private readonly PollScheduler _scheduler;
    private readonly SensorFeed _feed;
    private readonly Func<CancellationToken, Task<Stream>> _connectSensors;
    private readonly TimeProvider _time;
    private readonly IDisposable[] _owned;
    private readonly Dictionary<string, IDisposable> _subscriptions = new();
    private IReadOnlyList<string> _subscribed = Array.Empty<string>();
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
        WeatherConfigured = intervals.ContainsKey(MetricKeys.Weather.Name);
    }

    /// <summary>항목 이름별 주기. 화면이 오래된 값을 가리는 데 쓴다.</summary>
    public IReadOnlyDictionary<string, TimeSpan> Intervals { get; }

    /// <summary>일정 수집기가 있는지. 일정 주소가 있을 때만 있다.</summary>
    public bool AgendaConfigured { get; }

    /// <summary>날씨 수집기가 있는지. 설정에 좌표가 있을 때만 있다.</summary>
    public bool WeatherConfigured { get; }

    /// <summary>지금 읽는 범위.</summary>
    public CollectMode Mode { get; private set; } = CollectMode.Idle;

    public bool IsCollecting => _collecting is not null;

    /// <summary>지금 읽고 있는 수집기의 이름. 순서는 SourcesFor와 같다.</summary>
    public IReadOnlyList<string> Subscribed => _subscribed;

    /// <summary>그 범위에서 읽는 수집기의 이름. 이 가운데 일정과 날씨는 수집기가 있을 때만 읽는다.</summary>
    public static IReadOnlyList<string> SourcesFor(CollectMode mode) => mode switch
    {
        CollectMode.Overlay => OverlaySources,
        CollectMode.Full => FullSources,
        _ => Array.Empty<string>(),
    };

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

    /// <summary>이 PC에서 쓰는 한 벌. 일정 주소가 없으면 일정 수집기를, 좌표가 없으면 날씨 수집기를 만들지 않는다.</summary>
    public static HudPipeline Create(HudSettings settings, Uri? calendarAddress, SnapshotStore store, TimeProvider time, Action<string> log)
    {
        var windows = new WindowsSources(store, time, settings.PingHost);
        var sources = new List<IMetricSource>(windows.All);
        var owned = new List<IDisposable> { windows };
        if (calendarAddress is not null)
        {
            // 요청에 헤더를 더하지 않는다. 실험과 같은 조건이다.
            var http = new HttpClient { Timeout = DownloadTimeout };
            owned.Add(http);
            sources.Add(new AgendaSource(new CalendarClient(http), calendarAddress, TimeZoneInfo.Local, store, time));
        }

        if (settings.Weather is { } location)
        {
            // 접속하는 주소에 좌표가 들어간다. 실패는 예외의 종류와 상태 번호만 로그에 남는다(LoggedSource).
            var http = new HttpClient { Timeout = DownloadTimeout };
            owned.Add(http);
            sources.Add(new WeatherSource(new WeatherClient(http), location, store, time));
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

    /// <summary>
    /// 읽는 범위를 mode(Overlay나 Full)에 맞춘다. 쉬고 있었으면 읽기 시작하고 도우미에 연결한다.
    /// 이미 읽고 있었으면 읽는 항목만 바꾼다. 더한 항목은 제 주기를 기다리지 않고 주기 관리자의 다음 확인(0.25초 안)에 읽고,
    /// 뺀 항목은 더 읽지 않는다. 읽기와 도우미 연결은 끊기지 않는다.
    /// </summary>
    public void StartCollecting(CollectMode mode = CollectMode.Overlay)
    {
        if (mode == CollectMode.Idle)
        {
            throw new ArgumentOutOfRangeException(nameof(mode), "Use StopCollectingAsync to stop reading.");
        }

        Subscribe(mode);
        Mode = mode;
        if (_collecting is not null)
        {
            return;
        }

        var stop = new CancellationTokenSource();
        _collecting = stop;
        Volatile.Write(ref _firstConnect, 1);

        // 화면 스레드에서 읽지 않도록 스레드 풀에서 돌린다.
        _loops = Task.WhenAll(
            Task.Run(() => _scheduler.RunAsync(stop.Token)),
            Task.Run(() => _feed.RunAsync(stop.Token)));
    }

    /// <summary>
    /// 수집기 하나를 주기와 관계없이 지금 한 번 읽는다. 읽고 있지 않을 때도 읽는다. 그런 수집기가 없으면 아무것도 하지 않는다.
    /// 전체 화면 HUD를 띄우기 직전에 활성 창을 읽는 데 쓴다(06 문서 3절). 활성 창 수집기는 읽기가 바로 끝나서,
    /// 이 메서드가 돌아왔을 때 값이 저장소에 들어가 있다.
    /// </summary>
    public async Task PollNowAsync(string name)
    {
        var source = _sources.FirstOrDefault(candidate => candidate.Name == name);
        if (source is null)
        {
            return;
        }

        try
        {
            await source.PollAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // 실패는 LoggedSource가 로그에 남겼다. 화면에는 앞의 값이 남는다.
        }
    }

    /// <summary>
    /// 보이는 것이 없다. 아무것도 읽지 않고 도우미와의 연결도 끊는다. 도우미는 연결이 없으면 센서를 읽지 않는다.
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
        Mode = CollectMode.Idle;
        foreach (var subscription in _subscriptions.Values)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
        _subscribed = Array.Empty<string>();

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

    // 구독을 mode의 항목에 맞춘다. 없는 수집기(일정 주소나 좌표가 없을 때)는 건너뛴다.
    private void Subscribe(CollectMode mode)
    {
        var wanted = SourcesFor(mode).Where(name => _sources.Any(source => source.Name == name)).ToArray();
        foreach (var name in _subscriptions.Keys.Except(wanted).ToArray())
        {
            _subscriptions[name].Dispose();
            _subscriptions.Remove(name);
        }

        foreach (var name in wanted)
        {
            if (!_subscriptions.ContainsKey(name))
            {
                _subscriptions[name] = _scheduler.Subscribe(name);
            }
        }

        _subscribed = wanted;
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
