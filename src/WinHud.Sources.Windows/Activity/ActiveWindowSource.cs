using System.Diagnostics;
using System.Runtime.InteropServices;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>사용자가 쓰고 있는 창의 제목과 프로세스 이름을 읽는다. 둘 다 로그나 예외 메시지에 넣지 않는다.</summary>
public sealed class ActiveWindowSource : MetricSource<ActiveWindow>
{
    // 주기 관리자의 읽기와 전체 화면 HUD를 열기 직전의 읽기(06 문서 3절)가 겹칠 수 있어서 잠근다.
    private readonly object _gate = new();
    private ActiveWindow _last = ActiveWindow.None;
    private uint _namedProcessId;
    private string _processName = "";

    public ActiveWindowSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.ActiveWindow, TimeSpan.FromSeconds(1), store, time)
    {
    }

    /// <summary>
    /// HUD 자신의 창이 활성이면 그 직전의 창을 유지한다. 전체 화면 HUD를 열면 HUD가 활성 창이 되기 때문이다.
    /// 활성 창이 아예 없으면 None이다.
    /// </summary>
    internal static ActiveWindow Choose(ActiveWindow? foreground, bool isOwnWindow, ActiveWindow last) =>
        isOwnWindow ? last : foreground ?? ActiveWindow.None;

    protected override Task<ActiveWindow> ReadAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            ActiveWindow? foreground = null;
            var isOwnWindow = false;
            var window = GetForegroundWindow();
            if (window != IntPtr.Zero)
            {
                GetWindowThreadProcessId(window, out var processId);
                isOwnWindow = processId == (uint)Environment.ProcessId;
                if (!isOwnWindow)
                {
                    foreground = new ActiveWindow(Title(window), ProcessName(processId));
                }
            }

            _last = Choose(foreground, isOwnWindow, _last);
            return Task.FromResult(_last);
        }
    }

    private static string Title(IntPtr window)
    {
        var buffer = new char[GetWindowTextLengthW(window) + 1];
        var copied = GetWindowTextW(window, buffer, buffer.Length);
        return copied > 0 ? new string(buffer, 0, copied) : "";
    }

    /// <summary>프로세스 이름은 활성 창의 프로세스가 바뀔 때만 다시 찾는다. 이 항목은 오버레이 상태에서도 매초 읽기 때문이다.</summary>
    private string ProcessName(uint processId)
    {
        if (processId != _namedProcessId || _processName.Length == 0)
        {
            _processName = FindProcessName(processId);
            _namedProcessId = processId;
        }

        return _processName;
    }

    private static string FindProcessName(uint processId)
    {
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            // 그 사이에 끝난 프로세스.
            return "";
        }
        catch (InvalidOperationException)
        {
            return "";
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextLengthW(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextW(IntPtr window, [Out] char[] text, int maxCount);
}
