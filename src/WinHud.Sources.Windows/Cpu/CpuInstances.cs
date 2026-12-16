using System.Globalization;

namespace WinHud.Sources.Windows;

/// <summary>"Processor Information" 카테고리의 인스턴스 이름을 다룬다. 전체는 "_Total", 코어는 "0,3"처럼 "그룹,번호"다.</summary>
internal static class CpuInstances
{
    public const string Category = "Processor Information";

    /// <summary>작업 관리자가 보여주는 값과 같은 카운터. 순간 가속 때 100을 넘을 수 있어서 읽은 뒤 자른다.</summary>
    public const string Counter = "% Processor Utility";

    public const string Total = "_Total";

    public static bool TryParseCore(string instance, out int group, out int index)
    {
        group = 0;
        index = 0;
        var comma = instance.IndexOf(',');
        return comma > 0
            && int.TryParse(instance.AsSpan(0, comma), NumberStyles.None, CultureInfo.InvariantCulture, out group)
            && int.TryParse(instance.AsSpan(comma + 1), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    /// <summary>전체 사용률. "_Total" 인스턴스가 없으면 null이다.</summary>
    public static double? TotalUsage(IReadOnlyDictionary<string, double> rates) =>
        rates.TryGetValue(Total, out var value) ? Percent.Clamp(value) : null;

    /// <summary>코어별 사용률을 그룹, 번호 순으로 돌려준다.</summary>
    public static IReadOnlyList<double> CoreUsages(IReadOnlyDictionary<string, double> rates)
    {
        var cores = new List<(int Group, int Index, double Value)>();
        foreach (var (instance, value) in rates)
        {
            if (TryParseCore(instance, out var group, out var index))
            {
                cores.Add((group, index, Percent.Clamp(value)));
            }
        }

        cores.Sort((a, b) => a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.Index.CompareTo(b.Index));
        return cores.Select(core => core.Value).ToList();
    }
}
