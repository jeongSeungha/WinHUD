namespace WinHud.Sources.Windows;

/// <summary>GPU 성능 카운터의 값에서 어댑터 하나의 사용률과 메모리 사용량을 낸다.</summary>
internal static class GpuLoad
{
    /// <summary>그 어댑터의 엔진 인스턴스가 하나라도 있는지. 드라이버가 다시 뜨면 어댑터 번호가 바뀌어 없어진다.</summary>
    public static bool HasEngines(IEnumerable<string> instances, long luid)
    {
        foreach (var instance in instances)
        {
            if (GpuCounterNames.TryParseEngine(instance, out var owner, out _) && owner == luid)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>어댑터의 사용률(%). 엔진마다 프로세스들의 값을 더하고 가장 바쁜 엔진의 값을 쓴다. 작업 관리자가 쓰는 방식이다.</summary>
    public static double Busiest(IReadOnlyDictionary<string, double> rates, long luid)
    {
        var perEngine = new Dictionary<int, double>();
        foreach (var (instance, rate) in rates)
        {
            if (double.IsFinite(rate)
                && GpuCounterNames.TryParseEngine(instance, out var owner, out var engine)
                && owner == luid)
            {
                perEngine[engine] = perEngine.GetValueOrDefault(engine) + rate;
            }
        }

        return perEngine.Count == 0 ? 0.0 : Percent.Clamp(perEngine.Values.Max());
    }

    /// <summary>어댑터가 쓰고 있는 전용 메모리(바이트).</summary>
    public static ulong DedicatedBytes(IReadOnlyDictionary<string, long> rawValues, long luid)
    {
        long total = 0;
        foreach (var (instance, value) in rawValues)
        {
            if (value > 0 && GpuCounterNames.TryParseLuid(instance, out var owner) && owner == luid)
            {
                total += value;
            }
        }

        return (ulong)total;
    }
}
