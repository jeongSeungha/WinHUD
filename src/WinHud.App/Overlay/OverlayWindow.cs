using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using WinHud.App.Checks;
using WinHud.App.Shell;
using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.App.Overlay;

/// <summary>
/// 오버레이 창(05 문서 5절). 클릭이 통과하고, 포커스를 받지 않고, Alt+Tab과 작업 표시줄에 나오지 않고, 항상 위에 있다.
/// 자리는 주 모니터의 작업 영역 끝에서 marginX만큼 안쪽이고 화면의 실제 픽셀로 맞춘다.
/// 형식(05 문서 14절)에 따라 짧은 패널(내용 높이)이나 긴 패널(작업 영역 높이)을 담는다.
/// </summary>
internal sealed class OverlayWindow : Window
{
    /// <summary>창 핸들이 생긴 직후에 거는 확장 스타일: 클릭 통과, 포커스 안 받음, Alt+Tab 제외.</summary>
    public const long RequiredStyles = User32.ExTransparent | User32.ExNoActivate | User32.ExToolWindow;

    private readonly OverlayPanel _compact = new();
    private TallPanel? _tall;
    private OverlaySettings _settings;
    private IntPtr _handle;

    public OverlayWindow(OverlaySettings settings)
    {
        _settings = settings;

        Title = "WinHUD";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Width = OverlayPlacement.Width;

        // 처음 뜰 자리. 창 핸들이 생긴 뒤에 Place가 픽셀로 다시 맞춘다.
        var area = SystemParameters.WorkArea;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = settings.Edge == OverlayEdge.Left ? area.Left + settings.MarginX : area.Right - settings.MarginX - Width;
        Top = area.Top + settings.OffsetY;
        UseLayout(settings);

        // 내용의 높이가 바뀌면 아래로 넘칠 수 있다. 배치가 끝난 뒤에 자리를 다시 잡는다.
        SizeChanged += (_, _) => Dispatcher.InvokeAsync(Place);
    }

    /// <summary>창 핸들. 창이 한 번도 뜨지 않았으면 0이다.</summary>
    public IntPtr Handle => _handle;

    public OverlaySettings Settings => _settings;

    /// <summary>지금 담고 있는 형식.</summary>
    public OverlayLayout Layout => _settings.Layout;

    /// <summary>긴 형식의 일정 칸에 들어가는 줄 수. 짧은 형식이면 0이다.</summary>
    public int AgendaCapacity => _settings.Layout == OverlayLayout.Tall ? _tall?.AgendaCapacity ?? 0 : 0;

    public void Draw(OverlayView view) => _compact.Draw(view);

    public void Draw(TallView view) => Tall().Draw(view);

    /// <summary>설정이 바뀌었다. 형식, 바탕, 자리를 다시 적용한다.</summary>
    public void Apply(OverlaySettings settings)
    {
        var layoutChanged = settings.Layout != _settings.Layout;
        _settings = settings;
        if (layoutChanged)
        {
            UseLayout(settings);
        }
        else
        {
            SetBackdropOpacity(settings.Opacity);
        }

        Place();
    }

    /// <summary>보이거나 숨긴다. 다시 보일 때는 항상 위와 자리를 다시 건다.</summary>
    public void SetShown(bool shown)
    {
        if (shown == IsVisible)
        {
            return;
        }

        if (!shown)
        {
            Hide();
            return;
        }

        Show();
        User32.RaiseTopmost(_handle);
        Place();
    }

    /// <summary>항상 위가 풀려 있으면 다시 건다.</summary>
    public void KeepOnTop()
    {
        if (_handle != IntPtr.Zero && (User32.ExStyle(_handle) & User32.ExTopmost) == 0)
        {
            User32.RaiseTopmost(_handle);
        }
    }

    /// <summary>
    /// 창을 제자리에 둔다. 해상도, 배율, 작업 영역, 내용의 높이, 설정 가운데 무엇이 바뀌었든 같은 계산이다.
    /// 긴 형식은 높이도 맞춘다. 이미 제자리에 있으면 아무것도 하지 않는다.
    /// </summary>
    public void Place()
    {
        if (_handle == IntPtr.Zero
            || User32.PrimaryWorkArea() is not { } workArea
            || User32.WindowRect(_handle) is not { } window)
        {
            return;
        }

        // 폭은 언제나 WPF 단위로 200이다. 긴 형식에서 창의 크기를 직접 바꾸면 WPF가 그 크기를 새 Width로 받아들이므로,
        // 배율이 바뀌는 사이에 예전 픽셀 폭이 굳지 않게 다시 건다.
        Width = OverlayPlacement.Width;

        var scale = User32.Scale(_handle);
        var (left, top, width, height) = OverlayGeometry.Target(workArea, window, scale, _settings);
        if (height is { } tall && (window.Bottom - window.Top != tall || window.Right - window.Left != width))
        {
            // WPF가 다음 배치에서 예전 높이로 되돌리지 않게 WPF의 높이도 같이 맞춘다.
            Height = tall / scale;
            User32.MoveSizeTopmost(_handle, left, top, width, tall);
            return;
        }

        if (window.Left != left || window.Top != top)
        {
            User32.MoveTopmost(_handle, left, top);
        }
    }

    /// <summary>실제 창에서 다시 읽은 상태. check 명령이 본다. 창이 한 번도 뜨지 않았으면 null이다.</summary>
    public WindowLook? Look()
    {
        if (_handle == IntPtr.Zero
            || User32.PrimaryWorkArea() is not { } workArea
            || User32.WindowRect(_handle) is not { } window)
        {
            return null;
        }

        var scale = User32.Scale(_handle);
        var (left, top, width, height) = OverlayGeometry.Target(workArea, window, scale, _settings);
        return new WindowLook(
            User32.IsVisible(_handle),
            User32.ExStyle(_handle),
            window,
            workArea,
            left,
            top,
            width,
            height,
            scale,
            _settings.Layout,
            _settings.MarginX);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        User32.AddExStyle(_handle, RequiredStyles);
    }

    // 형식에 맞는 패널을 담는다. 짧은 형식은 높이를 내용에 맞추고, 긴 형식은 Place가 높이를 정한다.
    private void UseLayout(OverlaySettings settings)
    {
        if (settings.Layout == OverlayLayout.Tall)
        {
            SizeToContent = SizeToContent.Manual;
            Height = TallPanel.MinimumHeight;
            Content = Tall();
        }
        else
        {
            Content = _compact;
            SizeToContent = SizeToContent.Height;
        }

        SetBackdropOpacity(settings.Opacity);
    }

    private TallPanel Tall() => _tall ??= new TallPanel();

    private void SetBackdropOpacity(double opacity)
    {
        _compact.SetBackdropOpacity(opacity);
        _tall?.SetBackdropOpacity(opacity);
    }
}
