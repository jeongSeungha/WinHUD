using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WinHud.Sources.Windows;

/// <summary>
/// 이름 있는 파이프의 서버 프로세스를 알아낸다. HUD가 연결한 상대가 설치된 도우미인지 확인하는 데 쓴다.
/// 관리자 권한으로 도는 프로세스도 볼 수 있도록 가장 좁은 조회 권한만 요청한다.
/// </summary>
public static class PipeServerProcess
{
    private const uint QueryLimitedInformation = 0x1000;
    private const int MaxPathChars = 32768;

    /// <summary>파이프를 만든 프로세스의 번호.</summary>
    public static int Id(SafePipeHandle pipe)
    {
        if (!GetNamedPipeServerProcessId(pipe, out var id))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return (int)id;
    }

    /// <summary>프로세스의 실행 파일 전체 경로.</summary>
    public static string ExecutablePath(int processId)
    {
        using var process = Open(processId);
        var buffer = new char[MaxPathChars];
        var length = (uint)buffer.Length;
        if (!QueryFullProcessImageNameW(process, 0, buffer, ref length))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return new string(buffer, 0, (int)length);
    }

    /// <summary>프로세스가 지금까지 쓴 CPU 시간(커널 + 사용자).</summary>
    public static TimeSpan CpuTime(int processId)
    {
        using var process = Open(processId);
        if (!GetProcessTimes(process, out _, out _, out var kernel, out var user))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        // FILETIME은 100나노초 단위이고 TimeSpan의 틱과 같다.
        return TimeSpan.FromTicks(kernel + user);
    }

    private static SafeProcessHandle Open(int processId)
    {
        var process = OpenProcess(QueryLimitedInformation, false, (uint)processId);
        if (process.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            process.Dispose();
            throw new Win32Exception(error);
        }

        return process;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, [Out] char[] name, ref uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);
}
