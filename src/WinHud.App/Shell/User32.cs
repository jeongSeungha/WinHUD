using System.Runtime.InteropServices;
using WinHud.Core.Display;

namespace WinHud.App.Shell;

/// <summary>창에 대해 Windows에 묻고 시키는 것. 좌표는 모두 화면의 실제 픽셀이다.</summary>
internal static class User32
{
    /// <summary>항상 위.</summary>
    public const long ExTopmost = 0x00000008;

    /// <summary>클릭이 뒤의 창으로 통과한다.</summary>
    public const long ExTransparent = 0x00000020;

    /// <summary>Alt+Tab 목록과 작업 표시줄에 나오지 않는다.</summary>
    public const long ExToolWindow = 0x00000080;

    /// <summary>포커스를 받지 않는다.</summary>
    public const long ExNoActivate = 0x08000000;

    /// <summary>등록한 단축키를 눌렀을 때 창이 받는 메시지(WM_HOTKEY).</summary>
    public const int HotkeyMessage = 0x0312;

    private const int ExStyleIndex = -20;
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoActivate = 0x0010;
    private const uint DefaultToPrimary = 1;
    private const uint DefaultToNearest = 2;
    private const int RemoteSessionMetric = 0x1000;
    private const int MaxClassName = 256;
    private const uint HotkeyNoRepeat = 0x4000;

    private static readonly IntPtr Topmost = new(-1);

    /// <summary>원격 데스크톱 세션인지. 원격에서는 WPF가 그래픽카드를 쓰지 못한다.</summary>
    public static bool IsRemoteSession => GetSystemMetrics(RemoteSessionMetric) != 0;

    public static long ExStyle(IntPtr window) => GetWindowLongPtrW(window, ExStyleIndex).ToInt64();

    public static void AddExStyle(IntPtr window, long styles) =>
        SetWindowLongPtrW(window, ExStyleIndex, new IntPtr(ExStyle(window) | styles));

    public static bool IsVisible(IntPtr window) => IsWindowVisible(window);

    public static PixelRect? WindowRect(IntPtr window) =>
        GetWindowRect(window, out var rect) ? ToPixelRect(rect) : null;

    /// <summary>창의 배율. 100%가 1이다.</summary>
    public static double Scale(IntPtr window)
    {
        var dpi = GetDpiForWindow(window);
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    /// <summary>주 모니터 전체. 작업 표시줄이 있는 자리도 들어간다.</summary>
    public static PixelRect? PrimaryMonitor()
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfoW(MonitorFromPoint(default, DefaultToPrimary), ref info) ? ToPixelRect(info.Monitor) : null;
    }

    /// <summary>창이 지금 활성 창인지.</summary>
    public static bool IsForeground(IntPtr window) => window != IntPtr.Zero && GetForegroundWindow() == window;

    /// <summary>창을 활성 창으로 만든다. Windows가 허락하지 않으면 아무 일도 일어나지 않는다.</summary>
    public static void BringToFront(IntPtr window) => SetForegroundWindow(window);

    /// <summary>주 모니터에서 작업 표시줄을 뺀 영역.</summary>
    public static PixelRect? PrimaryWorkArea()
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfoW(MonitorFromPoint(default, DefaultToPrimary), ref info) ? ToPixelRect(info.Work) : null;
    }

    /// <summary>창을 옮기고 항상 위로 올린다. 크기는 그대로 두고 포커스를 가져오지 않는다.</summary>
    public static void MoveTopmost(IntPtr window, int left, int top) =>
        SetWindowPos(window, Topmost, left, top, 0, 0, NoSize | NoActivate);

    /// <summary>창을 옮기고 크기를 바꾸고 항상 위로 올린다. 포커스를 가져오지 않는다.</summary>
    public static void MoveSizeTopmost(IntPtr window, int left, int top, int width, int height) =>
        SetWindowPos(window, Topmost, left, top, width, height, NoActivate);

    /// <summary>자리는 그대로 두고 항상 위로만 올린다.</summary>
    public static void RaiseTopmost(IntPtr window) =>
        SetWindowPos(window, Topmost, 0, 0, 0, 0, NoMove | NoSize | NoActivate);

    /// <summary>활성 창에 대해 전체 화면 판정에 쓰는 것. 창 제목은 읽지 않는다. 활성 창이 없으면 null이다.</summary>
    public static ForegroundWindowInfo? Foreground()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || !GetWindowRect(window, out var rect))
        {
            return null;
        }

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(window, DefaultToNearest), ref info))
        {
            return null;
        }

        var className = new char[MaxClassName];
        var length = GetClassNameW(window, className, className.Length);
        GetWindowThreadProcessId(window, out var processId);
        return new ForegroundWindowInfo(
            ToPixelRect(rect),
            ToPixelRect(info.Monitor),
            new string(className, 0, Math.Max(0, length)),
            processId == (uint)Environment.ProcessId);
    }

    /// <summary>
    /// 단축키를 창에 등록한다. modifiers는 Alt 1, Ctrl 2, Shift 4, Win 8을 더한 값이다. 누르고 있는 동안 되풀이되지 않는다.
    /// 다른 프로그램이 같은 단축키를 쓰고 있으면 false다.
    /// </summary>
    public static bool AddHotkey(IntPtr window, int id, uint modifiers, uint virtualKey) =>
        RegisterHotKey(window, id, modifiers | HotkeyNoRepeat, virtualKey);

    public static void RemoveHotkey(IntPtr window, int id) => UnregisterHotKey(window, id);

    /// <summary>비트맵에서 만든 아이콘 핸들을 지운다.</summary>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyIcon(IntPtr icon);

    private static PixelRect ToPixelRect(NativeRect rect) => new(rect.Left, rect.Top, rect.Right, rect.Bottom);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetWindowLongPtrW(IntPtr window, int index);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SetWindowLongPtrW(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(IntPtr window, [Out] char[] className, int capacity);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }
}
