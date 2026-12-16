using System.IO;
using System.Windows;
using System.Windows.Threading;
using WinHud.Core.Display;
using WinHud.Core.Metrics;
using WinHud.Core.Settings;

namespace WinHud.App;

/// <summary>
/// 돌고 있는 HUD 하나(05 문서 2절). 설정 감시, 수집 한 벌, 오버레이 창을 잇는다.
/// 창과 이 클래스의 상태는 화면 스레드에서만 다룬다. 값을 읽는 일은 수집 한 벌이 스레드 풀에서 한다.
/// </summary>
internal sealed class HudHost
{
    /// <summary>화면을 다시 그리고 활성 창을 확인하는 간격(05 문서 5절, 6절).</summary>
    public static readonly TimeSpan RedrawInterval = TimeSpan.FromSeconds(1);

    private readonly string _settingsPath;
    private readonly SecretStore _secrets;
    private readonly TimeProvider _time;
    private readonly Action<string> _log;
    private readonly SnapshotStore _store = new();
    private readonly Application _app;

    private SettingsState _state = new(HudSettings.Default, false);
    private OverlayWindow? _window;
    private SettingsWatcher? _watcher;
    private DispatcherTimer? _timer;

    // 수집 한 벌. 설정이나 일정 주소가 바뀌면 _wanted를 올리고, 맞추는 일(ReconcileAsync)이 새로 만든다.
    private HudPipeline? _pipeline;
    private IReadOnlyDictionary<string, TimeSpan> _intervals = new Dictionary<string, TimeSpan>();
    private bool _agendaConfigured;
    private Task _reconcile = Task.CompletedTask;
    private int _wanted;
    private int _built = -1;
    private bool _collect;

    private bool _closing;
    private ExitCode _exitCode = ExitCode.Ok;

    public HudHost(string settingsPath, SecretStore secrets, TimeProvider time, Action<string> log)
    {
        _settingsPath = settingsPath;
        _secrets = secrets;
        _time = time;
        _log = log;
        _app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    }

    /// <summary>HUD를 띄우고 끝날 때까지 돌린다. exitRequested가 켜지면 끝낸다.</summary>
    public ExitCode Run(WaitHandle exitRequested)
    {
        _app.DispatcherUnhandledException += (_, unhandled) =>
        {
            unhandled.Handled = true;
            Crash(unhandled.Exception);
        };
        _app.Startup += (_, _) => Start();

        // 다른 프로세스의 stop, install, uninstall이 끝내라고 알리면 화면 스레드에서 끝낸다.
        var waiting = ThreadPool.RegisterWaitForSingleObject(
            exitRequested,
            (_, _) => _app.Dispatcher.InvokeAsync(RequestExit),
            null,
            Timeout.Infinite,
            executeOnlyOnce: true);
        try
        {
            _app.Run();
        }
        finally
        {
            waiting.Unregister(null);
        }

        return _exitCode;
    }

    /// <summary>HUD를 끝낸다. 읽는 중인 것이 끝나기를 기다렸다가 닫는다.</summary>
    public void RequestExit() => _ = CloseAsync();

    private void Start()
    {
        var loaded = SettingsLoader.LoadFile(_settingsPath);
        _state = SettingsState.AtStartup(loaded);
        _log("hud: started");
        LogSettings(loaded);

        _window = new OverlayWindow(_state.Settings.Overlay);
        _watcher = new SettingsWatcher(_settingsPath, _time, () => _app.Dispatcher.InvokeAsync(ReloadSettings));
        _timer = new DispatcherTimer(RedrawInterval, DispatcherPriority.Normal, (_, _) => Tick(), _app.Dispatcher);
        Tick();
    }

    // 1초마다: 다른 앱이 전체 화면인지 보고, 창을 제자리에 두고, 저장소를 읽어 다시 그린다.
    private void Tick()
    {
        if (_closing || _window is null)
        {
            return;
        }

        var overlay = _state.Settings.Overlay;
        var hidden = overlay.HideOnFullscreenApp && FullscreenRule.IsFullscreenApp(User32.Foreground());
        _collect = !hidden;
        Reconcile();
        if (hidden)
        {
            _window.SetShown(false);
            return;
        }

        var options = new OverlayOptions(_state.Settings.Thresholds, _intervals, _agendaConfigured, _state.Unreadable);
        _window.Draw(OverlayPresenter.Build(_store, options, _time.GetLocalNow()));
        _window.SetShown(true);
        _window.KeepOnTop();
        _window.Place();
    }

    // 설정 파일이 바뀌었다(05 문서 4절). 같으면 아무것도 하지 않고, 다르면 수집 한 벌을 다시 만들고 창에 다시 적용한다.
    private void ReloadSettings()
    {
        if (_closing || _window is null)
        {
            return;
        }

        var loaded = SettingsLoader.LoadFile(_settingsPath);
        var next = _state.Reloaded(loaded);
        if (next == _state)
        {
            return;
        }

        var changed = next.Settings != _state.Settings;
        _state = next;
        _log("settings: reloaded");
        LogSettings(loaded);
        if (changed)
        {
            _wanted++;
            _window.Apply(next.Settings.Overlay);
        }

        Tick();
    }

    // 항목의 이름만 남긴다. 값은 남기지 않는다.
    private void LogSettings(SettingsLoadResult loaded)
    {
        if (loaded.FileUnreadable)
        {
            _log("settings: the file could not be read");
        }
        else if (loaded.InvalidKeys.Count > 0)
        {
            _log("settings: defaults used for " + string.Join(", ", loaded.InvalidKeys));
        }
    }

    private void Reconcile()
    {
        if (_reconcile.IsCompleted)
        {
            _reconcile = ReconcileAsync();
        }
    }

    // 수집 한 벌을 지금 바라는 상태(_wanted, _collect)에 맞춘다. 한 번에 하나만 돌고, 도는 동안 바뀐 것은 다음 바퀴에서 본다.
    private async Task ReconcileAsync()
    {
        try
        {
            while (!_closing)
            {
                var pipeline = _pipeline;
                if (pipeline is null || _built != _wanted)
                {
                    _pipeline = null;
                    if (pipeline is not null)
                    {
                        await Task.Run(() => pipeline.DisposeAsync().AsTask());
                    }

                    var version = _wanted;
                    var settings = _state.Settings;
                    var address = ReadCalendarAddress();

                    // 수집기는 화면 스레드 밖에서 만든다. 읽는 것도 닫는 것도 스레드 풀에서 한다.
                    var created = await Task.Run(() => HudPipeline.Create(settings, address, _store, _time, _log));
                    _pipeline = created;
                    _built = version;
                    _intervals = created.Intervals;
                    _agendaConfigured = created.AgendaConfigured;
                }
                else if (_collect && !pipeline.IsCollecting)
                {
                    pipeline.StartCollecting();
                }
                else if (!_collect && pipeline.IsCollecting)
                {
                    await pipeline.StopCollectingAsync();
                }
                else
                {
                    return;
                }
            }
        }
        catch (Exception error)
        {
            Crash(error);
        }
    }

    // 일정 주소가 없으면 null이다. 주소는 비밀이라 어디에도 적지 않는다.
    private Uri? ReadCalendarAddress()
    {
        try
        {
            return CalendarAddress.TryParse(_secrets.Read(SecretStore.CalendarAddressName), out var address) ? address : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log($"calendar: the saved address could not be read ({ErrorText.Kind(error)})");
            return null;
        }
    }

    private async Task CloseAsync()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _timer?.Stop();
        _watcher?.Dispose();
        try
        {
            await _reconcile;
            if (_pipeline is { } pipeline)
            {
                _pipeline = null;
                await Task.Run(() => pipeline.DisposeAsync().AsTask());
            }

            _log("hud: stopped");
        }
        catch (Exception error)
        {
            Crash(error);
        }

        _window?.Close();
        _app.Shutdown();
    }

    // 개요 7절: 처리하지 못한 예외는 로그를 남기고 끝낸다. 스스로 다시 시작하지 않는다.
    private void Crash(Exception error)
    {
        if (_exitCode == ExitCode.Crashed)
        {
            return;
        }

        _exitCode = ExitCode.Crashed;
        _closing = true;
        _log("hud: stopped by " + ErrorText.Crash(error));
        _timer?.Stop();
        _app.Shutdown();
    }
}
