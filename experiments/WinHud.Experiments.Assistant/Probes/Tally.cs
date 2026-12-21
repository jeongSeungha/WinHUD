namespace WinHud.Experiments.Assistant.Probes;

/// <summary>실패 이유를 센다. 결과 파일에는 "이유=개수" 목록으로 적는다.</summary>
internal sealed class Tally
{
    private readonly SortedDictionary<string, int> _counts = new(StringComparer.Ordinal);

    public void Add(string reason) => _counts[reason] = _counts.GetValueOrDefault(reason) + 1;

    public override string ToString() =>
        _counts.Count == 0 ? "none" : string.Join(", ", _counts.Select(pair => $"{pair.Key}={pair.Value}"));
}
