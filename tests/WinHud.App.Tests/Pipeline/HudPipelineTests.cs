using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using WinHud.App.Pipeline;
using WinHud.Core.Metrics;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.App.Tests.Pipeline;

public class HudPipelineTests
{
    private const string Agenda = "agenda";
    private const string Weather = "weather";

    // 일반 권한 수집기 열 개의 이름.
    private static readonly string[] WindowsNames =
    {
        "cpu.total", "cpu.cores", "memory", "gpu", "disks", "network", "ping", "processes", "activeWindow", "media",
    };

    // 오버레이가 보일 때 읽는 것. 활성 창은 전체 화면 HUD를 열 때 보여주려고 미리 읽어 둔다(06 문서 4절).
    private static readonly string[] OverlayNames = { "cpu.total", "memory", "gpu", "network", "activeWindow" };

    // 전체 화면 HUD가 열려 있을 때만 더 읽는 것.
    private static readonly string[] FullOnlyNames = { "cpu.cores", "disks", "ping", "processes", "media" };

    private static readonly SensorMessage Message = new(
        new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(9)),
        new[] { new SensorSample("/cpu/0/temperature/0", SensorKind.Temperature, SensorSource.Cpu, "CPU", "Core", 48) });

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 3, 0, 0, TimeSpan.Zero));
    private readonly SnapshotStore _store = new();
    private readonly ConcurrentQueue<string> _log = new();
    private readonly FakeHelper _helper = new();

    private Dictionary<string, FakeSource> NewSources(bool withAgenda, bool withWeather = false) =>
        WindowsNames
            .Concat(withAgenda ? new[] { Agenda } : Array.Empty<string>())
            .Concat(withWeather ? new[] { Weather } : Array.Empty<string>())
            .ToDictionary(name => name, name => new FakeSource(name, _store, _time));

    private HudPipeline NewPipeline(IEnumerable<FakeSource> sources, params IDisposable[] owned) =>
        new(sources, _helper.ConnectAsync, SensorSettings.None, _store, _time, _log.Enqueue, owned);

    // 읽기와 연결은 다른 스레드에서 돈다. 기대한 상태가 될 때까지 기다린다. step을 주면 기다리는 동안 시계를 민다.
    private async Task Until(Func<bool> condition, TimeSpan? step = null)
    {
        for (var attempt = 0; attempt < 500; attempt++)
        {
            if (condition())
            {
                return;
            }

            if (step is { } advance)
            {
                _time.Advance(advance);
            }

            await Task.Delay(20);
        }

        Assert.Fail("The expected state was not reached within ten seconds.");
    }

    [Fact]
    public void Each_mode_has_its_own_list_of_sources()
    {
        Assert.Equal(
            new[]
            {
                MetricKeys.CpuTotal.Name, MetricKeys.Memory.Name, MetricKeys.Gpu.Name, MetricKeys.Network.Name,
                MetricKeys.ActiveWindow.Name, MetricKeys.Agenda.Name,
            },
            HudPipeline.OverlaySources);
        Assert.Equal(OverlayNames.Append(Agenda), HudPipeline.OverlaySources);
        Assert.Equal(FullOnlyNames.Append(Weather), HudPipeline.FullOnlySources);

        Assert.Empty(HudPipeline.SourcesFor(CollectMode.Idle));
        Assert.Equal(HudPipeline.OverlaySources, HudPipeline.SourcesFor(CollectMode.Overlay));
        Assert.Equal(HudPipeline.OverlaySources.Concat(HudPipeline.FullOnlySources), HudPipeline.SourcesFor(CollectMode.Full));
    }

    [Fact]
    public async Task A_new_pipeline_is_idle()
    {
        await using var pipeline = NewPipeline(NewSources(withAgenda: true, withWeather: true).Values);

        Assert.Equal(CollectMode.Idle, pipeline.Mode);
        Assert.False(pipeline.IsCollecting);
        Assert.Empty(pipeline.Subscribed);
    }

    [Fact]
    public async Task An_open_full_screen_hud_reads_everything()
    {
        var sources = NewSources(withAgenda: true, withWeather: true);
        var all = OverlayNames.Append(Agenda).Concat(FullOnlyNames).Append(Weather).ToArray();
        await using var pipeline = NewPipeline(sources.Values);

        pipeline.StartCollecting(CollectMode.Full);
        await Until(() => sources.Values.All(source => source.Polls > 0) && pipeline.SensorsConnected);

        Assert.Equal(CollectMode.Full, pipeline.Mode);
        Assert.True(pipeline.IsCollecting);
        Assert.Equal(all, pipeline.Subscribed);
        Assert.Equal(sources.Count, all.Length);
    }

    [Fact]
    public async Task Without_coordinates_there_is_no_weather_to_read()
    {
        await using var plain = NewPipeline(NewSources(withAgenda: false).Values);
        await using var located = NewPipeline(NewSources(withAgenda: false, withWeather: true).Values);

        plain.StartCollecting(CollectMode.Full);

        Assert.False(plain.WeatherConfigured);
        Assert.True(located.WeatherConfigured);
        Assert.Equal(OverlayNames.Concat(FullOnlyNames), plain.Subscribed);
    }

    [Fact]
    public async Task Opening_the_full_screen_hud_adds_to_what_the_overlay_reads()
    {
        var sources = NewSources(withAgenda: false, withWeather: true);
        await using var pipeline = NewPipeline(sources.Values);
        pipeline.StartCollecting();
        await Until(() => sources["cpu.total"].Polls > 0 && pipeline.SensorsConnected);
        Assert.Equal(CollectMode.Overlay, pipeline.Mode);
        Assert.Equal(0, sources["disks"].Polls);
        Assert.Equal(0, sources[Weather].Polls);

        // 더한 항목은 주기 관리자의 다음 확인 때 읽는다.
        pipeline.StartCollecting(CollectMode.Full);
        await Until(() => FullOnlyNames.Append(Weather).All(name => sources[name].Polls > 0), PollScheduler.TickPeriod);

        Assert.Equal(CollectMode.Full, pipeline.Mode);
        Assert.Equal(OverlayNames.Concat(FullOnlyNames).Append(Weather), pipeline.Subscribed);

        // 읽기와 도우미 연결은 끊기지 않고 이어진다.
        Assert.Equal(1, _helper.Connects);
        Assert.True(pipeline.SensorsConnected);
    }

    [Fact]
    public async Task Closing_the_full_screen_hud_stops_what_it_added()
    {
        var sources = NewSources(withAgenda: true, withWeather: true);
        await using var pipeline = NewPipeline(sources.Values);
        pipeline.StartCollecting(CollectMode.Full);
        await Until(() => sources.Values.All(source => source.Polls > 0) && pipeline.SensorsConnected);

        pipeline.StartCollecting(CollectMode.Overlay);

        Assert.Equal(CollectMode.Overlay, pipeline.Mode);
        Assert.Equal(OverlayNames.Append(Agenda), pipeline.Subscribed);

        // 읽는 중이던 것이 끝나기를 잠깐 기다린 뒤, 더했던 항목은 더 읽지 않고 오버레이의 항목은 계속 읽는지 본다.
        await Task.Delay(100);
        var added = FullOnlyNames.Append(Weather).ToDictionary(name => name, name => sources[name].Polls);
        var cpu = sources["cpu.total"].Polls;
        await Until(() => sources["cpu.total"].Polls >= cpu + 3, TimeSpan.FromSeconds(1));

        Assert.All(added, entry => Assert.Equal(entry.Value, sources[entry.Key].Polls));
        Assert.Equal(1, _helper.Connects);
        Assert.True(pipeline.SensorsConnected);
    }

    [Fact]
    public async Task Opening_it_again_reads_the_added_sources_again()
    {
        var sources = NewSources(withAgenda: false);
        await using var pipeline = NewPipeline(sources.Values);
        pipeline.StartCollecting(CollectMode.Full);
        await Until(() => FullOnlyNames.All(name => sources[name].Polls > 0));
        pipeline.StartCollecting(CollectMode.Overlay);
        await Task.Delay(100);
        var before = FullOnlyNames.ToDictionary(name => name, name => sources[name].Polls);

        pipeline.StartCollecting(CollectMode.Full);
        await Until(() => FullOnlyNames.All(name => sources[name].Polls > before[name]), PollScheduler.TickPeriod);

        Assert.Equal(OverlayNames.Concat(FullOnlyNames), pipeline.Subscribed);
    }

    [Fact]
    public async Task The_full_screen_hud_opens_while_nothing_is_being_read()
    {
        // 다른 앱이 전체 화면이라 쉬고 있었다. 단축키로 부르면 쉼에서 바로 전체 화면 상태가 된다.
        var sources = NewSources(withAgenda: false);
        await using var pipeline = NewPipeline(sources.Values);
        pipeline.StartCollecting();
        await Until(() => sources["cpu.total"].Polls > 0 && pipeline.SensorsConnected);
        await pipeline.StopCollectingAsync();
        Assert.Equal(CollectMode.Idle, pipeline.Mode);

        pipeline.StartCollecting(CollectMode.Full);
        await Until(() => sources["processes"].Polls > 0 && pipeline.SensorsConnected);

        Assert.Equal(CollectMode.Full, pipeline.Mode);
        Assert.Equal(OverlayNames.Concat(FullOnlyNames), pipeline.Subscribed);
        Assert.Equal(2, _helper.Connects);
    }

    [Fact]
    public async Task Stopping_while_the_full_screen_hud_is_open_reads_nothing()
    {
        var sources = NewSources(withAgenda: true, withWeather: true);
        await using var pipeline = NewPipeline(sources.Values);
        pipeline.StartCollecting(CollectMode.Full);
        await Until(() => sources.Values.All(source => source.Polls > 0) && pipeline.SensorsConnected);

        await pipeline.StopCollectingAsync();

        Assert.Equal(CollectMode.Idle, pipeline.Mode);
        Assert.Empty(pipeline.Subscribed);
        Assert.False(pipeline.SensorsConnected);
        var polls = sources.Values.Sum(source => source.Polls);
        _time.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(200);
        Assert.Equal(polls, sources.Values.Sum(source => source.Polls));
    }

    [Fact]
    public async Task Asking_for_the_same_mode_twice_changes_nothing()
    {
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        pipeline.StartCollecting(CollectMode.Full);
        pipeline.StartCollecting(CollectMode.Full);

        Assert.Equal(OverlayNames.Concat(FullOnlyNames), pipeline.Subscribed);
    }

    [Fact]
    public async Task Idle_is_reached_by_stopping_not_by_starting()
    {
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        Assert.Throws<ArgumentOutOfRangeException>(() => pipeline.StartCollecting(CollectMode.Idle));
        Assert.False(pipeline.IsCollecting);
    }

    [Fact]
    public async Task A_source_can_be_read_once_without_collecting()
    {
        // 전체 화면 HUD를 띄우기 직전에 활성 창을 한 번 읽는 데 쓴다(06 문서 3절).
        var sources = NewSources(withAgenda: false);
        await using var pipeline = NewPipeline(sources.Values);

        var read = pipeline.PollNowAsync("activeWindow");

        // 읽기가 바로 끝나는 수집기는 돌아왔을 때 이미 읽혀 있다. 창을 띄우기 전에 값이 들어가 있어야 한다.
        Assert.True(read.IsCompletedSuccessfully);
        Assert.Equal(1, sources["activeWindow"].Polls);
        Assert.True(_store.TryGetLatest(new MetricKey<double>("activeWindow"), out var reading));
        Assert.True(reading.IsOk);
        Assert.False(pipeline.IsCollecting);
        Assert.All(sources.Values.Where(source => source.Name != "activeWindow"), source => Assert.Equal(0, source.Polls));
        await read;
    }

    [Fact]
    public async Task Reading_once_a_source_that_does_not_exist_does_nothing()
    {
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        await pipeline.PollNowAsync(Weather);

        Assert.Empty(_log);
    }

    [Fact]
    public async Task A_single_read_that_fails_is_logged_without_its_message()
    {
        var sources = NewSources(withAgenda: false);
        sources["activeWindow"].Failure = _ => new InvalidOperationException("secret detail");
        await using var pipeline = NewPipeline(sources.Values);

        await pipeline.PollNowAsync("activeWindow");

        Assert.Contains("source activeWindow: failed (InvalidOperationException)", _log);
        Assert.DoesNotContain(_log, line => line.Contains("secret"));
    }

    [Fact]
    public async Task A_visible_overlay_reads_what_it_shows_and_nothing_else()
    {
        var sources = NewSources(withAgenda: true);
        var shown = OverlayNames.Append(Agenda).ToArray();
        await using var pipeline = NewPipeline(sources.Values);

        pipeline.StartCollecting();
        await Until(() => shown.All(name => sources[name].Polls > 0));

        Assert.True(pipeline.IsCollecting);
        Assert.Equal(shown, pipeline.Subscribed);
        Assert.All(
            sources.Values.Where(source => !shown.Contains(source.Name)),
            source => Assert.Equal(0, source.Polls));
    }

    [Fact]
    public async Task Without_a_calendar_address_there_is_no_agenda_to_read()
    {
        await using var plain = NewPipeline(NewSources(withAgenda: false).Values);
        await using var scheduled = NewPipeline(NewSources(withAgenda: true).Values);

        plain.StartCollecting();

        Assert.False(plain.AgendaConfigured);
        Assert.True(scheduled.AgendaConfigured);
        Assert.Equal(OverlayNames, plain.Subscribed);
    }

    [Fact]
    public async Task Starting_twice_is_the_same_as_starting_once()
    {
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        pipeline.StartCollecting();
        pipeline.StartCollecting();

        Assert.Equal(OverlayNames, pipeline.Subscribed);
    }

    [Fact]
    public async Task A_hidden_overlay_reads_nothing_and_leaves_the_helper()
    {
        var sources = NewSources(withAgenda: true);
        await using var pipeline = NewPipeline(sources.Values);
        pipeline.StartCollecting();
        await Until(() => sources["cpu.total"].Polls > 0 && pipeline.SensorsConnected);

        await pipeline.StopCollectingAsync();

        Assert.False(pipeline.IsCollecting);
        Assert.Empty(pipeline.Subscribed);
        Assert.False(pipeline.SensorsConnected);
        Assert.All(_helper.Streams, stream => Assert.True(stream.Closed));

        var polls = sources.Values.Sum(source => source.Polls);
        var connects = _helper.Connects;
        _time.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(200);
        Assert.Equal(polls, sources.Values.Sum(source => source.Polls));
        Assert.Equal(connects, _helper.Connects);
    }

    [Fact]
    public async Task Showing_the_overlay_again_reads_again()
    {
        var sources = NewSources(withAgenda: false);
        await using var pipeline = NewPipeline(sources.Values);
        pipeline.StartCollecting();
        await Until(() => sources["cpu.total"].Polls > 0 && pipeline.SensorsConnected);
        await pipeline.StopCollectingAsync();
        var before = sources["cpu.total"].Polls;

        pipeline.StartCollecting();
        await Until(() => sources["cpu.total"].Polls > before && pipeline.SensorsConnected);

        Assert.Equal(2, _helper.Connects);
        Assert.Equal(OverlayNames, pipeline.Subscribed);
    }

    [Fact]
    public async Task Values_from_the_helper_reach_the_store()
    {
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        pipeline.StartCollecting();

        await Until(() => _store.TryGetLastOk(MetricKeys.Sensors, out var reading) && reading.Value?.CpuTemperature == 48);
        Assert.Contains("sensors: connected", _log);
    }

    [Fact]
    public async Task The_first_connection_waits_for_a_pipe_that_is_still_busy()
    {
        // 앞의 연결을 방금 끊었으면 도우미가 그것을 알아차릴 때까지 파이프가 바쁘다.
        _helper.Failure = connect => connect <= 2 ? new TimeoutException() : null;
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        pipeline.StartCollecting();
        await Until(() => pipeline.SensorsConnected, HudPipeline.FirstConnectGap);

        Assert.Equal(3, _helper.Connects);
        Assert.DoesNotContain(_log, line => line.StartsWith("sensors: disconnected"));
        Assert.All(_store.History(MetricKeys.Sensors), reading => Assert.True(reading.IsOk));
    }

    [Fact]
    public async Task A_pipe_that_stays_busy_is_given_up_after_three_seconds()
    {
        _helper.Failure = _ => new TimeoutException();
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        pipeline.StartCollecting();
        await Until(() => _log.Any(line => line.StartsWith("sensors: disconnected")), HudPipeline.FirstConnectGap);

        Assert.Equal(7, HudPipeline.FirstConnectAttempts);
        Assert.Equal(TimeSpan.FromMilliseconds(500), HudPipeline.FirstConnectGap);
        Assert.Equal(HudPipeline.FirstConnectAttempts, _helper.Connects);
        Assert.Contains("sensors: disconnected (TimeoutException)", _log);
    }

    [Fact]
    public async Task A_missing_helper_is_logged_once_and_shows_as_a_failed_reading()
    {
        _helper.Failure = _ => new IOException("secret detail");
        await using var pipeline = NewPipeline(NewSources(withAgenda: false).Values);

        pipeline.StartCollecting();
        await Until(() => _helper.Connects >= 3, TimeSpan.FromSeconds(1));

        Assert.Single(_log, line => line.StartsWith("sensors: disconnected"));
        Assert.Contains("sensors: disconnected (IOException)", _log);
        Assert.False(pipeline.SensorsConnected);
        Assert.True(_store.TryGetLatest(MetricKeys.Sensors, out var latest));
        Assert.False(latest.IsOk);
    }

    [Fact]
    public async Task A_failing_source_is_logged_when_it_fails_and_when_it_recovers_and_not_in_between()
    {
        var sources = NewSources(withAgenda: false);
        sources["cpu.total"].Failure = poll => poll <= 2 ? new InvalidOperationException("secret detail") : null;
        await using var pipeline = NewPipeline(sources.Values);

        pipeline.StartCollecting();
        await Until(() => _log.Contains("source cpu.total: recovered"), TimeSpan.FromSeconds(1));

        Assert.Single(_log, line => line == "source cpu.total: failed (InvalidOperationException)");
        Assert.Single(_log, line => line == "source cpu.total: recovered");
        Assert.DoesNotContain(_log, line => line.Contains("secret"));
    }

    [Fact]
    public async Task A_failed_download_is_logged_with_its_status_and_without_its_message()
    {
        var sources = NewSources(withAgenda: true);
        sources[Agenda].Failure = _ => new HttpRequestException("https://secret.example.test/token", null, HttpStatusCode.NotFound);
        await using var pipeline = NewPipeline(sources.Values);

        pipeline.StartCollecting();
        await Until(() => _log.Any(line => line.StartsWith("source agenda")));

        Assert.Contains("source agenda: failed (HttpRequestException 404)", _log);
        Assert.DoesNotContain(_log, line => line.Contains("secret"));
    }

    [Fact]
    public async Task A_source_this_pc_cannot_read_is_logged_once_and_left_alone()
    {
        var sources = NewSources(withAgenda: false);
        sources["gpu"].Failure = _ => new NotSupportedException();
        await using var pipeline = NewPipeline(sources.Values);

        pipeline.StartCollecting();
        await Until(() => _log.Contains("source gpu: not supported here"));
        for (var second = 0; second < 10; second++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(20);
        }

        Assert.Equal(1, sources["gpu"].Polls);
        Assert.Single(_log, line => line.StartsWith("source gpu"));
    }

    [Fact]
    public async Task Building_it_again_keeps_the_values_already_in_the_store()
    {
        var key = new MetricKey<double>("cpu.total");
        var first = NewPipeline(NewSources(withAgenda: false).Values);
        first.StartCollecting();
        await Until(() => _store.TryGetLatest(key, out _));
        await first.DisposeAsync();
        var before = _store.History(key);

        await using var second = NewPipeline(NewSources(withAgenda: false).Values);
        Assert.Equal(before, _store.History(key));

        second.StartCollecting();
        await Until(() => _store.History(key).Count > before.Count);

        Assert.Equal(before, _store.History(key).Take(before.Count));
    }

    [Fact]
    public async Task Closing_waits_for_a_reading_in_progress_and_then_releases_what_it_owns()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sources = NewSources(withAgenda: false);
        sources["cpu.total"].Gate = gate.Task;
        var owned = new Resource();
        var pipeline = NewPipeline(sources.Values, owned);
        pipeline.StartCollecting();
        await Until(() => sources["cpu.total"].Polls == 1);

        var closing = pipeline.DisposeAsync().AsTask();
        await Task.Delay(300);
        Assert.False(closing.IsCompleted);
        Assert.False(owned.Disposed);

        gate.SetResult();
        await closing;

        Assert.True(owned.Disposed);
        Assert.False(pipeline.IsCollecting);
        Assert.All(_helper.Streams, stream => Assert.True(stream.Closed));
    }

    [Fact]
    public async Task Intervals_cover_every_source_and_the_helper()
    {
        await using var pipeline = NewPipeline(NewSources(withAgenda: true).Values);

        await using var located = NewPipeline(NewSources(withAgenda: true, withWeather: true).Values);

        Assert.Equal(WindowsNames.Length + 2, pipeline.Intervals.Count);
        Assert.Equal(WindowsNames.Length + 3, located.Intervals.Count);
        Assert.Equal(TimeSpan.FromSeconds(1), pipeline.Intervals["cpu.total"]);
        Assert.Equal(TimeSpan.FromSeconds(1), pipeline.Intervals[Agenda]);
        Assert.Equal(TimeSpan.FromSeconds(1), located.Intervals[Weather]);
        Assert.Equal(SensorPipe.SendInterval, pipeline.Intervals[MetricKeys.Sensors.Name]);
    }

    /// <summary>값 하나를 읽는 가짜 수집기. 읽은 횟수를 값으로 넣는다.</summary>
    private sealed class FakeSource : IMetricSource
    {
        private readonly MetricKey<double> _key;
        private readonly SnapshotStore _store;
        private readonly TimeProvider _time;
        private int _polls;

        public FakeSource(string name, SnapshotStore store, TimeProvider time)
        {
            _key = new MetricKey<double>(name);
            _store = store;
            _time = time;
        }

        public string Name => _key.Name;

        public TimeSpan Interval { get; } = TimeSpan.FromSeconds(1);

        public int Polls => Volatile.Read(ref _polls);

        /// <summary>읽기의 번호(1부터)를 받아 던질 예외를 준다. null이면 읽기에 성공한다.</summary>
        public Func<int, Exception?> Failure { get; set; } = _ => null;

        /// <summary>읽기는 이것이 끝난 뒤에 끝난다.</summary>
        public Task Gate { get; set; } = Task.CompletedTask;

        public async Task PollAsync(CancellationToken cancellationToken)
        {
            var poll = Interlocked.Increment(ref _polls);
            await Gate.ConfigureAwait(false);
            if (Failure(poll) is { } error)
            {
                throw error;
            }

            _store.Publish(_key, MetricReading<double>.Ok(poll, _time.GetUtcNow()));
        }

        public void PublishFailed() => _store.Publish(_key, MetricReading<double>.Failed(_time.GetUtcNow()));

        public void PublishUnsupported() => _store.Publish(_key, MetricReading<double>.Unsupported(_time.GetUtcNow()));
    }

    /// <summary>센서 도우미의 파이프를 흉내 낸다. 연결되면 메시지 하나를 보내고 연결을 쥐고 있는다.</summary>
    private sealed class FakeHelper
    {
        private int _connects;

        public int Connects => Volatile.Read(ref _connects);

        public ConcurrentQueue<HeldStream> Streams { get; } = new();

        /// <summary>연결의 번호(1부터)를 받아 던질 예외를 준다. null이면 연결된다.</summary>
        public Func<int, Exception?> Failure { get; set; } = _ => null;

        public Task<Stream> ConnectAsync(CancellationToken cancellation)
        {
            var connect = Interlocked.Increment(ref _connects);
            if (Failure(connect) is { } error)
            {
                return Task.FromException<Stream>(error);
            }

            var stream = new HeldStream(Encoding.UTF8.GetBytes(Message.ToLine() + "\n"));
            Streams.Enqueue(stream);
            return Task.FromResult<Stream>(stream);
        }
    }

    /// <summary>가진 바이트를 다 준 뒤에는 읽기가 취소될 때까지 기다리는 스트림.</summary>
    private sealed class HeldStream : Stream
    {
        private readonly byte[] _data;
        private int _position;
        private volatile bool _closed;

        public HeldStream(byte[] data) => _data = data;

        public bool Closed => _closed;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_position < _data.Length)
            {
                var count = Math.Min(buffer.Length, _data.Length - _position);
                _data.AsMemory(_position, count).CopyTo(buffer);
                _position += count;
                return count;
            }

            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            _closed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class Resource : IDisposable
    {
        private volatile bool _disposed;

        public bool Disposed => _disposed;

        public void Dispose() => _disposed = true;
    }
}
