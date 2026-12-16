namespace WinHud.Experiments.CollectProbe;

/// <summary>수집한 값이 실제 PC에서 나올 만한 값인지 본다. 문제가 하나도 없어야 통과다.</summary>
public static class CollectChecks
{
    public static IReadOnlyList<string> Problems(CollectValues values, int processorCount)
    {
        var problems = new List<string>();

        if (values.CpuTotal is not { } total)
        {
            problems.Add("cpu.total: no value");
        }
        else if (total is < 0 or > 100)
        {
            problems.Add("cpu.total: out of range");
        }

        if (values.CpuCores is not { } cores)
        {
            problems.Add("cpu.cores: no value");
        }
        else if (cores.Count != processorCount)
        {
            problems.Add($"cpu.cores: {cores.Count} values for {processorCount} processors");
        }

        if (values.Memory is not { } memory)
        {
            problems.Add("memory: no value");
        }
        else if (memory.TotalBytes == 0 || memory.UsedBytes > memory.TotalBytes)
        {
            problems.Add("memory: implausible sizes");
        }

        if (values.Gpu is not { } gpu)
        {
            problems.Add("gpu: no value");
        }
        else if (gpu.Name.Length == 0 || gpu.VramTotalBytes == 0)
        {
            problems.Add("gpu: no name or no memory size");
        }

        if (values.Disks is not { } disks)
        {
            problems.Add("disks: no value");
        }
        else if (disks.Count == 0)
        {
            problems.Add("disks: no drive");
        }

        if (values.Network is not { } network)
        {
            problems.Add("network: no value");
        }
        else if (!network.IsConnected || network.Address.Length == 0)
        {
            problems.Add("network: not connected");
        }

        if (values.Ping is null)
        {
            problems.Add("ping: no value");
        }

        if (values.Processes is not { } processes)
        {
            problems.Add("processes: no value");
        }
        else if (processes.Count == 0)
        {
            problems.Add("processes: empty");
        }

        if (values.ActiveWindow is null)
        {
            problems.Add("activeWindow: no value");
        }

        if (values.Media is null)
        {
            problems.Add("media: no value");
        }

        return problems;
    }
}
