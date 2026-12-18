namespace WinHud.Core.Display;

/// <summary>값이 주기의 3배 넘게 갱신되지 않았는지 판정한다. 오래된 값은 화면에서 흐리게 보인다.</summary>
public static class Freshness
{
    public const int StaleFactor = 3;

    public static bool IsStale(DateTimeOffset readingTime, TimeSpan interval, DateTimeOffset now) =>
        now - readingTime > interval * StaleFactor;
}
