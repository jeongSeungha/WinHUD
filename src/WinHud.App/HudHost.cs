using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using WinHud.App.Checks;
using WinHud.App.Fullscreen;
using WinHud.App.Overlay;
using WinHud.App.Pipeline;
using WinHud.App.Settings;
using WinHud.App.Shell;
using WinHud.Core.Display;
using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Settings;

namespace WinHud.App;

/// <summary>
/// 돌고 있는 HUD 하나(05 문서 2절, 06 문서 2절). 설정 감시, 수집 한 벌, 오버레이 창, 전체 화면 창, 트레이, 단축키를 잇는다.
/// 창과 이 클래스의 상태는 화면 스레드에서만 다룬다. 값을 읽는 일은 수집 한 벌이 스레드 풀에서 한다.
/// </summary>
internal sealed class HudHost
{
    /// <summary>화면을 다시 그리고 활성 창을 확인하는 간격(05 문서 5절, 6절).</summary>
    public static readonly TimeSpan RedrawInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// 전체 화면 HUD를 연 뒤 한 번 더 그릴 때까지의 시간. 열면서 더한 항목의 첫 값은 0.25초 안에 읽기 시작한다.
    /// 다음 1초를 기다리지 않고 그 값을 보인다.
    /// </summary>
    public static readonly TimeSpan FirstValuesDelay = TimeSpan.FromMilliseconds(400);

    private readonly string _settingsPath;
    private readonly SecretStore _secrets;
    private readonly TimeProvider _time;
    private readonly Action<string> _log;
    private readonly SnapshotStore _store = new();

    // 긴 형식의 그래프에 쓸 최근 2분(05 문서 14.4절). 저장소처럼 앱이 쥐고 있어서 수집 한 벌을 다시 만들어도 이어진다.
    private readonly MetricHistory _history = new();
    private readonly Application _app;

    private SettingsState _state = new(HudSettings.Default, false);
    private OverlayWindow? _window;
    private SettingsWatcher? _watcher;
    private DispatcherTimer? _timer;
    private TrayIcon? _tray;
    private HotkeyRegistration? _hotkeys;
    private bool _hotkeyRegistered;
    private string _hotkeyText = Hotkey.Default.Text;

    // 전체 화면 HUD. 창은 처음 열 때 만들고 닫을 때는 숨기기만 한다(06 문서 3절).
    private FullscreenWindow? _fullscreen;
    private bool _fullscreenOpen;
    private DispatcherTimer? _firstValues;
    private CalendarAddressWindow? _addressWindow;

    // 수집 한 벌. 설정이나 일정 주소가 바뀌면 _wanted를 올리고, 맞추는 일(ReconcileAsync)이 새로 만든다.
    private HudPipeline? _pipeline;
    private IReadOnlyDictionary<string, TimeSpan> _intervals = new Dictionary<string, TimeSpan>();
    private bool _agendaConfigured;
    private bool _weatherConfigured;
    private Task _reconcile = Task.CompletedTask;
    private int _wanted;
    private int _built = -1;

    // 지금 읽어야 하는 범위(06 문서 4절). 맞추는 일이 수집 한 벌을 이것에 맞춘다.
    private CollectMode _mode = CollectMode.Idle;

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

    /// <summary>1초마다의 확인이 끝날 때마다 화면 스레드에서 불린다. check 명령이 이때 HUD를 본다.</summary>
    public event Action? Ticked;

    /// <summary>값이 모이는 저장소.</summary>
    public SnapshotStore Store => _store;

    /// <summary>지금의 창과 수집 상태. 화면 스레드에서 부른다.</summary>
    public HudLook Look() => new(
        _window?.Look(),
        _pipeline?.Subscribed ?? Array.Empty<string>(),
        _pipeline?.SensorsConnected ?? false,
        _pipeline?.SensorServerProcessId,
        _agendaConfigured);

    /// <summary>전체 화면 HUD의 지금 상태. 화면 스레드에서 부른다.</summary>
    public FullscreenLook LookFullscreen() => new(
        _fullscreenOpen,
        _fullscreen?.Look(),
        _hotkeyRegistered,
        _weatherConfigured,
        _state.Settings.Fullscreen.MaxFps,
        _fullscreen?.Frames);

    /// <summary>
    /// 전체 화면 HUD를 열거나 닫는다. 단축키를 눌렀을 때와 같은 경로를 화면 스레드의 일로 넘긴다. check 명령이 쓴다.
    /// </summary>
    public void RequestFullscreen(bool open)
    {
        Action action = open ? OpenFullscreen : CloseFullscreen;
        _app.Dispatcher.InvokeAsync(action);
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

            // 단축키의 등록을 푼다(06 문서 3절).
            _hotkeys?.Dispose();

            // 트레이 아이콘은 치우지 않으면 프로세스가 끝난 뒤에도 남아 보인다.
            _tray?.Dispose();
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

        // 메뉴에서 고른 일은 화면 스레드의 일로 넘겨서 한다.
        _tray = new TrayIcon(
            new Autostart(),
            Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, AppPaths.ExecutableName),
            () => _app.Dispatcher.InvokeAsync(OpenFullscreen),
            layout => _app.Dispatcher.InvokeAsync(() => ChangeLayout(layout)),
            () => _app.Dispatcher.InvokeAsync(OpenCalendarAddress),
            () => _app.Dispatcher.InvokeAsync(RequestExit),
            _log,
            Crash);

        ShowLayout();

        _hotkeys = new HotkeyRegistration();
        _hotkeys.Pressed += ToggleFullscreen;
        ApplyHotkey();
        Tick();
    }

    // 트레이의 "오버레이 형식"에 지금 형식을 체크한다. 설정 파일을 해석할 수 없는 동안에는 메뉴를 흐리게 둔다(05 문서 16.1절).
    private void ShowLayout() => _tray?.ShowLayout(_state.Settings.Overlay.Layout, !_state.Unreadable);

    // 트레이의 "오버레이 형식"에서 골랐다(05 문서 16절). 설정 파일의 overlay.layout만 고쳐 쓰고 바로 다시 읽는다.
    // 그 뒤는 파일을 직접 고쳤을 때와 같은 경로다. 지금 형식을 골랐으면 파일을 쓰지 않는다.
    private void ChangeLayout(OverlayLayout layout)
    {
        if (_closing || _window is null || layout == _state.Settings.Overlay.Layout)
        {
            return;
        }

        try
        {
            if (!SettingsFile.SetOverlayLayout(_settingsPath, layout))
            {
                // 고르는 사이에 파일이 깨졌다. 깨진 파일은 고쳐 쓰지 않는다.
                _log("settings: the layout was not changed (the file could not be read)");
                _tray?.Notify("설정 파일을 해석할 수 없어 형식을 바꾸지 못했습니다. 파일을 고친 뒤 다시 골라 주세요.");
                return;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            // 설정 파일의 내용은 로그에 남기지 않는다. 예외의 종류만 남긴다.
            _log($"settings: the layout could not be saved ({ErrorText.Kind(error)})");
            _tray?.Notify("설정 파일을 읽거나 쓸 수 없어 형식을 바꾸지 못했습니다.");
            return;
        }

        // 감시가 알리기를 기다리지 않고 바로 반영한다. 0.5초 뒤에 오는 알림은 같은 설정이라 아무것도 하지 않는다.
        _log("settings: layout changed from the tray");
        ReloadSettings();
    }

    // 설정의 단축키를 등록한다(06 문서 3절). 다른 프로그램이 같은 단축키를 쓰고 있으면 등록이 실패한다.
    // 그때는 트레이 알림을 한 번 띄우고 로그에 남긴다. 트레이 메뉴로는 열 수 있다.
    private void ApplyHotkey()
    {
        if (_hotkeys is null)
        {
            return;
        }

        var hotkey = Hotkey.TryParse(_state.Settings.Hotkey, out var parsed) ? parsed : Hotkey.Default;
        _hotkeyText = hotkey.Text;
        _hotkeyRegistered = _hotkeys.Register(hotkey);
        _tray?.ShowHotkey(_hotkeyRegistered ? hotkey.Text : null);
        if (_hotkeyRegistered)
        {
            _log($"hotkey: registered {hotkey.Text}");
            return;
        }

        _log($"hotkey: {hotkey.Text} could not be registered");
        _tray?.Notify($"단축키({hotkey.Text})를 다른 프로그램이 쓰고 있습니다. 트레이 메뉴의 \"전체 화면 열기\"로 열 수 있습니다.");
    }

    // 단축키를 눌렀다. 열려 있으면 닫고 닫혀 있으면 연다.
    private void ToggleFullscreen()
    {
        if (_fullscreenOpen)
        {
            CloseFullscreen();
        }
        else
        {
            OpenFullscreen();
        }
    }

    // 단축키나 트레이의 "전체 화면 열기"로 전체 화면 HUD를 연다(06 문서 3절의 순서).
    private void OpenFullscreen()
    {
        if (_closing || _window is null || _fullscreenOpen)
        {
            return;
        }

        // 1. 지금의 활성 창을 한 번 읽는다. HUD가 뜨면 HUD가 활성 창이 되므로 그 전에 읽는다. 이 읽기는 바로 끝난다.
        _ = _pipeline?.PollNowAsync(MetricKeys.ActiveWindow.Name);

        // 2. 읽는 항목을 전체 화면의 것으로 바꾼다. 다른 앱이 전체 화면이라 쉬고 있었어도 읽는다.
        _fullscreenOpen = true;
        _mode = CollectMode.Full;
        Reconcile();

        // 3. 오버레이를 숨기고 전체 화면 창을 띄워 포커스를 준다.
        _window.SetShown(false);
        var window = _fullscreen;
        if (window is null)
        {
            window = new FullscreenWindow(_state.Settings.Fullscreen);
            window.CloseRequested += CloseFullscreen;
            window.SecondChanged += OnFullscreenSecond;
            _fullscreen = window;
        }

        var now = _time.GetLocalNow();
        _history.Record(_store, now);
        window.Draw(BuildFullscreen(now));
        window.Open();
        _log("fullscreen: opened");

        // 더한 항목의 첫 값이 들어오면 한 번 더 그린다.
        if (_firstValues is null)
        {
            _firstValues = new DispatcherTimer(DispatcherPriority.Normal, _app.Dispatcher) { Interval = FirstValuesDelay };
            _firstValues.Tick += OnFirstValues;
        }

        _firstValues.Stop();
        _firstValues.Start();
    }

    // 초가 바뀌었다. 시계와 미디어의 진행 막대가 초에 맞춰 바뀌도록 그때 다시 그린다(06 문서 6절).
    // 읽는 항목과 최근 기록은 1초마다의 확인(Refresh)이 맡는다.
    private void OnFullscreenSecond()
    {
        if (_fullscreenOpen && !_closing && _fullscreen is { } window)
        {
            window.Draw(BuildFullscreen(_time.GetLocalNow()));
        }
    }

    private void OnFirstValues(object? sender, EventArgs e)
    {
        _firstValues?.Stop();
        if (_fullscreenOpen)
        {
            Tick();
        }
    }

    // 같은 단축키, Esc, 포커스를 잃었을 때. 창을 숨기고, 읽는 항목을 되돌리고, 오버레이를 다시 보인다.
    // 다른 앱이 전체 화면이면 오버레이는 계획 5의 규칙대로 숨은 채로 둔다. 이 일은 1초마다의 확인(Refresh)과 같다.
    private void CloseFullscreen()
    {
        if (!_fullscreenOpen)
        {
            return;
        }

        _fullscreenOpen = false;
        _firstValues?.Stop();
        _fullscreen?.CloseView();
        _log("fullscreen: closed");
        Tick();
    }

    private FullscreenView BuildFullscreen(DateTimeOffset now)
    {
        var basics = new OverlayOptions(_state.Settings.Thresholds, _intervals, _agendaConfigured, _state.Unreadable);
        var options = new FullscreenOptions(basics, _weatherConfigured, _hotkeyText, _hotkeyRegistered);
        return FullscreenPresenter.Build(_store, _history, options, now);
    }

    // 트레이의 "일정 주소 입력". 창은 하나만 연다.
    private void OpenCalendarAddress()
    {
        if (_closing)
        {
            return;
        }

        if (_addressWindow is { } open)
        {
            open.Activate();
            return;
        }

        var window = new CalendarAddressWindow(_secrets, _time, CalendarAddressChanged);
        window.Closed += (_, _) => _addressWindow = null;
        _addressWindow = window;
        window.Show();
        window.Activate();
    }

    // 일정 주소를 넣었거나(items는 그때 받아 본 일정) 지웠다(null). 설정이 바뀐 것과 같게 수집 한 벌을 다시 만든다(05 문서 4절).
    private void CalendarAddressChanged(IReadOnlyList<AgendaItem>? items)
    {
        if (items is not null)
        {
            // 받아 본 일정을 바로 보인다. 앞의 주소에서 받은 일정이 남아 보이지 않게 한다.
            _store.Publish(MetricKeys.Agenda, MetricReading<IReadOnlyList<AgendaItem>>.Ok(items, _time.GetUtcNow()));
        }

        _log(items is null ? "calendar: address removed" : "calendar: address saved");
        _wanted++;
        Tick();
    }

    private void Tick()
    {
        if (_closing || _window is null)
        {
            return;
        }

        Refresh(_window);
        Ticked?.Invoke();
    }

    // 1초마다: 다른 앱이 전체 화면인지 보고, 최근 값을 기록하고, 창을 제자리에 두고, 저장소를 읽어 다시 그린다.
    private void Refresh(OverlayWindow window)
    {
        var now = _time.GetLocalNow();
        if (_fullscreenOpen && _fullscreen is { } fullscreen)
        {
            // 전체 화면 HUD가 열려 있다. 다른 앱이 전체 화면이어도 읽고(06 문서 4절), 오버레이는 숨겨 둔다.
            // 최근 기록은 계속 쌓는다. 닫고 나서 오버레이의 그래프가 끊기지 않는다.
            _mode = CollectMode.Full;
            Reconcile();
            _history.Record(_store, now);
            window.SetShown(false);
            fullscreen.Place();
            fullscreen.Draw(BuildFullscreen(now));
            return;
        }

        var overlay = _state.Settings.Overlay;
        var hidden = overlay.HideOnFullscreenApp && FullscreenRule.IsFullscreenApp(User32.Foreground());
        _mode = hidden ? CollectMode.Idle : CollectMode.Overlay;
        Reconcile();

        // 짧은 형식에서도 기록한다. 형식을 바꿨을 때 그래프가 빈 채로 시작하지 않게 한다.
        // 숨어 읽기를 멈춘 동안은 저장소에 마지막 값이 남아 있으므로 빈 칸을 넣는다.
        if (hidden)
        {
            _history.RecordGap(now);
            window.SetShown(false);
            return;
        }

        _history.Record(_store, now);
        var options = new OverlayOptions(_state.Settings.Thresholds, _intervals, _agendaConfigured, _state.Unreadable);
        if (window.Layout == OverlayLayout.Tall)
        {
            window.Draw(OverlayPresenter.BuildTall(_store, _history, options, now, window.AgendaCapacity));
        }
        else
        {
            window.Draw(OverlayPresenter.Build(_store, options, now));
        }

        window.SetShown(true);
        window.KeepOnTop();
        window.Place();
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
        var hotkeyChanged = next.Settings.Hotkey != _state.Settings.Hotkey;
        _state = next;
        _log("settings: reloaded");
        LogSettings(loaded);
        ShowLayout();
        if (changed)
        {
            // 열려 있는 전체 화면 창은 닫지 않고 바탕의 불투명도와 프레임 상한을 다시 적용한다. 색 기준은 다음에 그릴 때 반영된다.
            _wanted++;
            _window.Apply(next.Settings.Overlay);
            _fullscreen?.Apply(next.Settings.Fullscreen);
        }

        // 앞의 단축키를 풀고 새것을 등록한다. 다시 시작하지 않아도 된다.
        if (hotkeyChanged)
        {
            ApplyHotkey();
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

    // 수집 한 벌을 지금 바라는 상태(_wanted, _mode)에 맞춘다. 한 번에 하나만 돌고, 도는 동안 바뀐 것은 다음 바퀴에서 본다.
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
                    _weatherConfigured = created.WeatherConfigured;
                }
                else if (_mode != CollectMode.Idle && pipeline.Mode != _mode)
                {
                    pipeline.StartCollecting(_mode);
                }
                else if (_mode == CollectMode.Idle && pipeline.IsCollecting)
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
        _fullscreenOpen = false;
        _timer?.Stop();
        _firstValues?.Stop();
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

        _fullscreen?.Close();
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
