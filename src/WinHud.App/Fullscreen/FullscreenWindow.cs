using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using WinHud.App.Checks;
using WinHud.App.Drawing;
using WinHud.App.Shell;
using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.App.Fullscreen;

/// <summary>
/// 전체 화면 HUD의 창(06 문서 3절, 5절). 주 모니터 전체를 덮고, 포커스를 받고, 항상 위에 있고, Alt+Tab과 작업 표시줄에 나오지 않는다.
/// 처음 열 때 만들고 닫을 때는 숨기기만 한다. Esc를 누르거나 다른 창으로 포커스가 넘어가면 닫아 달라고 알린다.
/// 바탕은 어두운 색에 fullscreen.opacity를 적용한 것이고, 내용은 기준 배치를 화면 크기에 맞춰 줄이거나 늘려 가운데에 둔다.
/// 열려 있는 동안에만 프레임 알림을 듣는다. fullscreen.maxFps가 있으면 1초에 그리는 횟수를 그 값에 맞추고, 없으면 차례마다 그린다(06 문서 6절).
/// </summary>
internal sealed class FullscreenWindow : Window
{
    private readonly Rectangle _backdrop = new() { Fill = Theme.ScreenBackdrop };
    private readonly FullscreenScene _scene = new();
    private readonly ScaleTransform _scale = new();
    private IntPtr _handle;

    // 프레임 상한과 그린 프레임의 통계. 통계는 열 때마다 새로 센다.
    private FramePacer _pacer;
    private FrameStats _stats;
    private bool _listening;
    private TimeSpan? _lastRendering;
    private TimeSpan? _frameTime;
    private int _second = -1;

    public FullscreenWindow(FullscreenSettings settings)
    {
        Title = "WinHUD";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;

        // 처음 뜰 자리. 창 핸들이 생긴 뒤에 Place가 픽셀로 다시 맞춘다.
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        _scene.RenderTransform = _scale;
        var board = new Canvas { ClipToBounds = true };
        board.Children.Add(_scene);
        var root = new Grid();
        root.Children.Add(_backdrop);
        root.Children.Add(board);
        Content = root;
        _pacer = new FramePacer(settings.MaxFps);
        _stats = new FrameStats(FrameStats.TargetFor(settings.MaxFps));
        Apply(settings);

        SizeChanged += (_, _) => Fit();
        PreviewKeyDown += OnKey;
        Deactivated += (_, _) => CloseRequested?.Invoke();
    }

    /// <summary>Esc를 눌렀거나 다른 창으로 포커스가 넘어갔다. 닫는 일은 받은 쪽이 한다.</summary>
    public event Action? CloseRequested;

    /// <summary>초가 바뀌었다. 시계와 진행 막대를 이때 바꾼다. 열려 있는 동안에만 불린다.</summary>
    public event Action? SecondChanged;

    /// <summary>창 핸들. 창이 한 번도 뜨지 않았으면 0이다.</summary>
    public IntPtr Handle => _handle;

    /// <summary>1초에 그리는 횟수의 상한. null이면 상한이 없다.</summary>
    public int? MaxFps => _pacer.MaxFps;

    /// <summary>마지막으로 연 뒤로 그린 프레임의 통계.</summary>
    public FrameSummary Frames => _stats.Summarize();

    /// <summary>지금의 창. check 명령이 본다. 창이 한 번도 뜨지 않았으면 null이다.</summary>
    public FullscreenWindowLook? Look()
    {
        if (_handle == IntPtr.Zero
            || User32.PrimaryMonitor() is not { } monitor
            || User32.WindowRect(_handle) is not { } window)
        {
            return null;
        }

        return new FullscreenWindowLook(
            User32.IsVisible(_handle),
            window,
            monitor,
            (User32.ExStyle(_handle) & User32.ExTopmost) != 0,
            User32.IsForeground(_handle));
    }

    /// <summary>설정이 바뀌었다. 바탕의 불투명도와 프레임 상한을 다시 적용한다.</summary>
    public void Apply(FullscreenSettings settings)
    {
        _backdrop.Opacity = Math.Clamp(settings.Opacity, 0, 1);
        if (settings.MaxFps != _pacer.MaxFps)
        {
            _pacer = new FramePacer(settings.MaxFps);
            _stats = new FrameStats(FrameStats.TargetFor(settings.MaxFps));
        }
    }

    /// <summary>
    /// view를 그린다. 앞에 그린 것과 같은 부분은 건드리지 않는다. 열려 있으면 링과 막대가 0.2초 동안 새 값으로 움직인다.
    /// </summary>
    public void Draw(FullscreenView view) => _scene.Draw(view, _listening ? _frameTime : null);

    /// <summary>창을 띄우고 포커스를 주고 등장 효과를 돌린다.</summary>
    public void Open()
    {
        _scene.BeginEntrance();
        _pacer.Reset();
        _stats = new FrameStats(FrameStats.TargetFor(_pacer.MaxFps));
        _lastRendering = null;
        _frameTime = null;
        _second = DateTime.UtcNow.Second;
        Listen(true);

        Show();
        Place();
        Fit();
        Activate();
        User32.BringToFront(_handle);

        // Esc를 받으려면 키보드 포커스가 창 안에 있어야 한다.
        Focus();
    }

    /// <summary>창을 숨긴다. 효과 없이 바로 사라진다. 닫혀 있는 동안에는 프레임 알림을 듣지 않는다.</summary>
    public void CloseView()
    {
        Listen(false);
        Hide();
    }

    /// <summary>
    /// 창을 주 모니터 전체에 맞추고 항상 위로 올린다. 해상도나 배율이 바뀌었어도 같은 계산이다.
    /// 이미 그 자리에 있으면 아무것도 하지 않는다.
    /// </summary>
    public void Place()
    {
        if (_handle == IntPtr.Zero || User32.PrimaryMonitor() is not { } monitor)
        {
            return;
        }

        if (User32.WindowRect(_handle) is { } window
            && window == monitor
            && (User32.ExStyle(_handle) & User32.ExTopmost) != 0)
        {
            return;
        }

        User32.MoveSizeTopmost(_handle, monitor.Left, monitor.Top, monitor.Right - monitor.Left, monitor.Bottom - monitor.Top);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        User32.AddExStyle(_handle, User32.ExToolWindow);
    }

    protected override void OnClosed(EventArgs e)
    {
        Listen(false);
        base.OnClosed(e);
    }

    private void Listen(bool on)
    {
        if (on == _listening)
        {
            return;
        }

        _listening = on;
        if (on)
        {
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    // WPF가 프레임을 그릴 차례를 알려 왔다. 다음에 그릴 시각이 아직 안 됐으면 이 차례는 건너뛴다.
    // 움직이는 값은 여기서만 바꾸므로, 화면의 주사율이 높아도 상한보다 자주 그리지 않는다.
    private void OnRendering(object? sender, EventArgs e)
    {
        // 한 프레임에 두 번 불리는 경우가 있어서 프레임의 시각이 바뀌었을 때만 본다.
        var time = ((RenderingEventArgs)e).RenderingTime;
        if (time == _lastRendering)
        {
            return;
        }

        _lastRendering = time;
        if (!_pacer.ShouldRender(time))
        {
            return;
        }

        _frameTime = time;
        _stats.Add(time);
        _scene.Frame(time);

        // 초의 경계는 시간대와 관계없이 같다.
        var second = DateTime.UtcNow.Second;
        if (second != _second)
        {
            _second = second;
            SecondChanged?.Invoke();
        }
    }

    // 기준 배치(2560×1440)를 창의 크기에 맞춘다. 창의 크기는 WPF 단위라서, 배율이 125%여도 화면에서 보이는 크기는 같다.
    private void Fit()
    {
        var fit = ScreenFit.For(ActualWidth, ActualHeight);
        _scale.ScaleX = fit.Scale;
        _scale.ScaleY = fit.Scale;
        Canvas.SetLeft(_scene, fit.OffsetX);
        Canvas.SetTop(_scene, fit.OffsetY);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke();
        }
    }
}
