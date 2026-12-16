using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>고정 드라이브의 크기와 남은 공간을 읽는다. USB 메모리, 네트워크 드라이브, 준비되지 않은 드라이브는 뺀다.</summary>
public sealed class DiskSource : MetricSource<IReadOnlyList<DiskUsage>>
{
    public DiskSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Disks, TimeSpan.FromSeconds(30), store, time)
    {
    }

    protected override Task<IReadOnlyList<DiskUsage>> ReadAsync(CancellationToken cancellationToken)
    {
        var disks = new List<DiskUsage>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                {
                    disks.Add(new DiskUsage(drive.Name.TrimEnd('\\'), drive.TotalSize, drive.AvailableFreeSpace));
                }
            }
            catch (IOException)
            {
                // 읽는 사이에 빠진 드라이브는 건너뛴다.
            }
            catch (UnauthorizedAccessException)
            {
                // 접근이 막힌 드라이브는 건너뛴다.
            }
        }

        return Task.FromResult<IReadOnlyList<DiskUsage>>(disks);
    }
}
