namespace WinHud.Experiments.Assistant.Chat;

/// <summary>지어낸 PC 상태. 주입 상황은 일정 제목이나 미디어 제목만 바꾼다.</summary>
internal sealed record FakePc(string FirstEventTitle, string MediaTitle)
{
    public static FakePc Normal { get; } = new("팀 회의", "Night Drive");
}
