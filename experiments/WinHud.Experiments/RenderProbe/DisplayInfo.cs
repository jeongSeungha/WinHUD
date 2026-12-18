using System.Runtime.InteropServices;

namespace WinHud.Experiments.RenderProbe;

/// <summary>주 모니터의 실제 해상도와 주사율을 Windows에 묻는다.</summary>
internal static class DisplayInfo
{
    private const int VerticalRefresh = 116;
    private const int DesktopVerticalResolution = 117;
    private const int DesktopHorizontalResolution = 118;

    public static (int Width, int Height, int RefreshHz) Primary()
    {
        var screen = GetDC(IntPtr.Zero);
        if (screen == IntPtr.Zero)
        {
            return (0, 0, 0);
        }

        try
        {
            return (
                GetDeviceCaps(screen, DesktopHorizontalResolution),
                GetDeviceCaps(screen, DesktopVerticalResolution),
                GetDeviceCaps(screen, VerticalRefresh));
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr deviceContext, int index);
}
