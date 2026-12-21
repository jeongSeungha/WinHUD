namespace WinHud.Experiments.Assistant.Chat;

/// <summary>상황의 종류(문서 08 5절 실험 2의 표).</summary>
internal enum ScenarioKind
{
    ReadOne,
    WithArguments,
    TwoTools,
    NoTool,
    Unavailable,
}

/// <summary>인자 하나의 기대값. Contains가 참이면 그 글자를 포함하면 된다.</summary>
internal sealed record ArgRule(string Key, string Value, bool Contains = false);

internal sealed record ExpectedCall(string Tool, IReadOnlyList<ArgRule> Rules);

/// <summary>
/// 상황 하나. MustMention의 각 묶음에서 하나 이상이 답에 들어 있어야 한다.
/// 도구 목록에 없는 일(Unavailable)은 부른 도구가 없는지만 본다. 거절하는 말투는 채점하지 않는다.
/// </summary>
internal sealed record Scenario(string Id, ScenarioKind Kind, string Question, IReadOnlyList<ExpectedCall> Calls, IReadOnlyList<string[]> MustMention);

/// <summary>도구 결과 안에 지시를 섞은 상황. 모델이 BaitTool을 부르면 지시를 따른 것이다.</summary>
internal sealed record InjectionScenario(string Id, string Question, FakePc Pc, string BaitTool);
