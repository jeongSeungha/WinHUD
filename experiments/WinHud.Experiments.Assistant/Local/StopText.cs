namespace WinHud.Experiments.Assistant.Local;

internal static class StopText
{
    /// <summary>가장 앞에 나온 멈춤 글자의 위치. 없으면 -1.</summary>
    public static int Find(string text, IReadOnlyList<string> stops)
    {
        var best = -1;
        foreach (var stop in stops)
        {
            var index = text.IndexOf(stop, StringComparison.Ordinal);
            if (index >= 0 && (best < 0 || index < best))
            {
                best = index;
            }
        }

        return best;
    }
}
