using System.ComponentModel;
using System.Runtime.InteropServices;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>물리 메모리의 전체 크기와 사용량을 읽는다.</summary>
public sealed class MemorySource : MetricSource<MemoryUsage>
{
    public MemorySource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Memory, TimeSpan.FromSeconds(1), store, time)
    {
    }

    protected override Task<MemoryUsage> ReadAsync(CancellationToken cancellationToken)
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return Task.FromResult(new MemoryUsage(status.TotalPhysical, status.TotalPhysical - status.AvailablePhysical));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    /// <summary>Windows의 MEMORYSTATUSEX. 필드 순서와 크기를 그대로 맞춘다.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
