using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class ProcessSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_two_seconds()
    {
        var source = new ProcessSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("processes", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(2), source.Interval);
    }

    /// <summary>Assert.Contains는 실패하면 목록을 통째로 찍는다. 프로세스 이름이 출력에 남지 않게 Assert.True로 본다.</summary>
    [Fact]
    public void Capture_includes_this_process()
    {
        var snapshot = ProcessSource.Capture(new SystemProcessList(), TimeProvider.System);

        Assert.True(snapshot.Items.Any(sample => sample.Id == Environment.ProcessId));
    }

    /// <summary>관리자 권한이 없으면 열 수 없는 프로세스다. 작업 관리자처럼 열지 않고 읽으므로 잡힌다(06 문서 13.4절).</summary>
    [Fact]
    public void Capture_includes_the_system_process_and_leaves_out_idle()
    {
        var snapshot = ProcessSource.Capture(new SystemProcessList(), TimeProvider.System);

        // 실패해도 목록이 출력에 남지 않게 참·거짓만 본다.
        var hasSystem = snapshot.Items.Any(sample => sample.Id == 4 && sample.CpuTime > TimeSpan.Zero);
        var hasIdle = snapshot.Items.Any(sample => sample.Id == 0);
        Assert.True(hasSystem);
        Assert.False(hasIdle);
    }

    /// <summary>Windows가 아는 프로세스를 거의 다 읽는다. 그 사이에 끝난 것만큼은 빠질 수 있다. 개수만 비교한다.</summary>
    [Fact]
    public void Capture_skips_no_process_for_lack_of_rights()
    {
        var listed = System.Diagnostics.Process.GetProcesses();
        var ids = listed.Select(process => process.Id).Where(id => id != 0).ToHashSet();
        foreach (var process in listed)
        {
            process.Dispose();
        }

        var captured = ProcessSource.Capture(new SystemProcessList(), TimeProvider.System).Items.Select(sample => sample.Id).ToHashSet();
        var missing = ids.Count(id => !captured.Contains(id));

        Assert.True(missing <= Math.Max(5, ids.Count / 20), $"{missing} of {ids.Count} processes were not read");
    }

    [Fact]
    public async Task Lists_at_most_five_processes_busiest_first()
    {
        var store = new SnapshotStore();
        var source = new ProcessSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Processes, out var reading));
        Assert.True(reading.IsOk);
        var usages = reading.Value!.Select(usage => usage.CpuPercent).ToArray();
        Assert.InRange(usages.Length, 1, ProcessCpu.TopCount);
        Assert.All(usages, usage => Assert.InRange(usage, 0.0, 100.0));
        Assert.Equal(usages.OrderByDescending(usage => usage), usages);
    }
}
