using System.Globalization;
using WinHud.Core.Display;
using WinHud.Core.Metrics;

namespace WinHud.Experiments.CollectProbe;

/// <summary>수집한 값을 결과 줄로 바꾼다. 파일에 쓰는 줄과 화면에만 찍는 줄을 나눈다.</summary>
public static class CollectLines
{
    public const string None = "none";

    private const double GiB = 1024.0 * 1024 * 1024;

    /// <summary>결과 파일에 쓰는 줄. 창 제목, 프로세스 이름, 미디어 제목과 가수, IP 주소는 넣지 않고 있는지와 길이만 적는다.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Public(CollectValues values) => new[]
    {
        Line("cpu.total", values.CpuTotal is { } total ? One(total) : None),
        Line("cpu.cores", values.CpuCores is { } cores ? cores.Count + " | " + Join(cores) : None),
        Line("memory", values.Memory is { } memory ? Sizes(memory.UsedBytes, memory.TotalBytes) : None),
        Line("gpu", values.Gpu is { } gpu ? Gpu(gpu) : None),
        Line("disks", values.Disks is { } disks ? string.Join(" | ", disks.Select(Disk)) : None),
        Line("network", values.Network is { } network ? Network(network) : None),
        Line("ping", values.Ping is { } ping ? One(ping) + " ms" : None),
        Line("processes", values.Processes is { } processes ? processes.Count + " | " + Join(processes.Select(process => process.CpuPercent)) : None),
        Line("activeWindow", values.ActiveWindow is { } window ? Lengths(window) : None),
        Line("media", values.Media is { } media ? Media(media) : None),
    };

    /// <summary>화면에만 찍는 줄. 사용자가 자기 터미널에서 --show-private로 돌릴 때만 쓴다. 파일에 쓰지 않는다.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Private(CollectValues values) => new[]
    {
        Line("private.network.address", values.Network is { } network && network.Address.Length > 0 ? network.Address : None),
        Line("private.processes", values.Processes is { } processes ? string.Join(" | ", processes.Select(process => process.Name + " " + One(process.CpuPercent))) : None),
        Line("private.activeWindow", values.ActiveWindow is { } window ? window.ProcessName + " | " + window.Title : None),
        Line("private.media", values.Media is { } media ? media.Title + " | " + media.Artist : None),
    };

    private static KeyValuePair<string, string> Line(string key, string value) => new(key, value);

    private static string One(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Join(IEnumerable<double> values) => string.Join(" ", values.Select(One));

    private static string Sizes(double usedBytes, double totalBytes) => One(usedBytes / GiB) + " / " + One(totalBytes / GiB) + " GiB";

    private static string Gpu(GpuUsage gpu) =>
        gpu.Name + " | " + One(gpu.UsagePercent) + " % | " + Sizes(gpu.VramUsedBytes, gpu.VramTotalBytes);

    private static string Disk(DiskUsage disk) => disk.Name + " " + Sizes(disk.UsedBytes, disk.TotalBytes);

    private static string Network(NetworkState network)
    {
        if (!network.IsConnected)
        {
            return "disconnected";
        }

        var address = network.Address.Length > 0 ? "set" : "missing";
        return "connected | " + network.InterfaceName + " | address " + address
            + " | down " + DisplayFormat.Rate(network.DownBytesPerSecond)
            + " | up " + DisplayFormat.Rate(network.UpBytesPerSecond);
    }

    private static string Lengths(ActiveWindow window) =>
        "title " + Count(window.Title) + " chars | process " + Count(window.ProcessName) + " chars";

    private static string Media(MediaInfo media)
    {
        if (media == MediaInfo.None)
        {
            return "nothing playing";
        }

        var state = media.IsPlaying ? "playing" : "paused";
        return state + " | title " + Count(media.Title) + " chars | artist " + Count(media.Artist) + " chars";
    }

    private static string Count(string text) => text.Length.ToString(CultureInfo.InvariantCulture);
}
