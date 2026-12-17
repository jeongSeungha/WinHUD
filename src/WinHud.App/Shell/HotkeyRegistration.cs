using System.Windows.Interop;
using WinHud.Core.Settings;

namespace WinHud.App.Shell;

/// <summary>
/// 전체 화면 HUD를 여닫는 단축키(06 문서 3절). 메시지만 받는 보이지 않는 창에 등록해서 Windows가 보내는 알림을 받는다.
/// 누르고 있는 동안 되풀이되지 않는다. 화면 스레드에서 만들고 그 스레드에서만 쓴다.
/// </summary>
internal sealed class HotkeyRegistration : IDisposable
{
    private const int Id = 1;

    // 이 창을 부모로 주면 화면에 나오지 않고 메시지만 받는 창이 된다(HWND_MESSAGE).
    private static readonly IntPtr MessageOnly = new(-3);

    private readonly HwndSource _source;
    private bool _registered;

    public HotkeyRegistration()
    {
        var parameters = new HwndSourceParameters("WinHUD hotkey")
        {
            ParentWindow = MessageOnly,
            WindowStyle = 0,
            Width = 0,
            Height = 0,
        };
        _source = new HwndSource(parameters);
        _source.AddHook(OnMessage);
    }

    /// <summary>등록한 단축키를 눌렀다. 화면 스레드에서 불린다.</summary>
    public event Action? Pressed;

    /// <summary>
    /// 앞에 등록한 것을 풀고 hotkey를 등록한다. 다른 프로그램이 같은 단축키를 쓰고 있으면 false이고, 그때는 등록된 것이 없다.
    /// </summary>
    public bool Register(Hotkey hotkey)
    {
        Unregister();
        _registered = User32.AddHotkey(_source.Handle, Id, (uint)hotkey.Modifiers, (uint)hotkey.VirtualKey);
        return _registered;
    }

    public void Unregister()
    {
        if (_registered)
        {
            User32.RemoveHotkey(_source.Handle, Id);
            _registered = false;
        }
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(OnMessage);
        _source.Dispose();
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == User32.HotkeyMessage && wParam.ToInt64() == Id)
        {
            handled = true;
            Pressed?.Invoke();
        }

        return IntPtr.Zero;
    }
}
