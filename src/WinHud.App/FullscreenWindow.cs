using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.App;

/// <summary>
/// 전체 화면 HUD의 창(06 문서 3절, 5절). 주 모니터 전체를 덮고, 포커스를 받고, 항상 위에 있고, Alt+Tab과 작업 표시줄에 나오지 않는다.
/// 처음 열 때 만들고 닫을 때는 숨기기만 한다. Esc를 누르거나 다른 창으로 포커스가 넘어가면 닫아 달라고 알린다.
/// 바탕은 어두운 색에 fullscreen.opacity를 적용한 것이고, 내용은 기준 배치를 화면 크기에 맞춰 줄이거나 늘려 가운데에 둔다.
/// </summary>
internal sealed class FullscreenWindow : Window
{
    private readonly Rectangle _backdrop = new() { Fill = Theme.ScreenBackdrop };
    private readonly FullscreenScene _scene = new();
    private readonly ScaleTransform _scale = new();
    private IntPtr _handle;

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
        Apply(settings);

        SizeChanged += (_, _) => Fit();
        PreviewKeyDown += OnKey;
        Deactivated += (_, _) => CloseRequested?.Invoke();
    }

    /// <summary>Esc를 눌렀거나 다른 창으로 포커스가 넘어갔다. 닫는 일은 받은 쪽이 한다.</summary>
    public event Action? CloseRequested;

    /// <summary>창 핸들. 창이 한 번도 뜨지 않았으면 0이다.</summary>
    public IntPtr Handle => _handle;

    /// <summary>설정이 바뀌었다. 바탕의 불투명도를 다시 적용한다.</summary>
    public void Apply(FullscreenSettings settings) => _backdrop.Opacity = Math.Clamp(settings.Opacity, 0, 1);

    /// <summary>view를 그린다. 앞에 그린 것과 같은 부분은 건드리지 않는다.</summary>
    public void Draw(FullscreenView view) => _scene.Draw(view, null);

    /// <summary>창을 띄우고 포커스를 준다.</summary>
    public void Open()
    {
        Show();
        Place();
        Fit();
        Activate();
        User32.BringToFront(_handle);

        // Esc를 받으려면 키보드 포커스가 창 안에 있어야 한다.
        Focus();
    }

    /// <summary>창을 숨긴다. 효과 없이 바로 사라진다.</summary>
    public void CloseView() => Hide();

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
