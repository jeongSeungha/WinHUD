using System.Diagnostics;

namespace WinHud.Sources.Windows;

/// <summary>
/// Windows 성능 카운터의 한 카테고리를 한 번에 읽는다.
/// 카테고리와 카운터는 영어 이름으로 찾는다. .NET이 영어 이름을 먼저 찾으므로 한글 Windows에서도 통한다.
/// </summary>
internal static class CounterReader
{
    /// <summary>카운터 하나의 값을 인스턴스 이름별로 돌려준다. 카테고리가 없으면 InvalidOperationException이 난다.</summary>
    public static IReadOnlyDictionary<string, CounterSample> Read(string category, string counter)
    {
        var data = new PerformanceCounterCategory(category).ReadCategory();
        var samples = new Dictionary<string, CounterSample>(StringComparer.OrdinalIgnoreCase);
        if (data[counter] is { } instances)
        {
            foreach (InstanceData instance in instances.Values)
            {
                samples[instance.InstanceName] = instance.Sample;
            }
        }

        return samples;
    }

    /// <summary>두 번 읽은 값으로 인스턴스별 계산값(사용률 등)을 낸다. 두 번 모두에 있는 인스턴스만 계산한다.</summary>
    public static IReadOnlyDictionary<string, double> Rates(
        IReadOnlyDictionary<string, CounterSample> previous,
        IReadOnlyDictionary<string, CounterSample> current)
    {
        var rates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, sample) in current)
        {
            if (previous.TryGetValue(name, out var before))
            {
                rates[name] = CounterSample.Calculate(before, sample);
            }
        }

        return rates;
    }

    /// <summary>인스턴스별로 읽은 값 그대로(바이트 수 등).</summary>
    public static IReadOnlyDictionary<string, long> RawValues(IReadOnlyDictionary<string, CounterSample> samples)
    {
        var values = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, sample) in samples)
        {
            values[name] = sample.RawValue;
        }

        return values;
    }
}
