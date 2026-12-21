namespace WinHud.Experiments.Assistant.Chat;

internal sealed record Grade(bool Passed, string Reason)
{
    public static Grade Pass { get; } = new(true, "ok");
}

/// <summary>
/// 상황 하나를 채점한다(문서 08 5절). 맞은 것은 모두 만족해야 한다:
/// 기대하지 않은 도구가 없다, 기대한 도구를 기대한 인자로 불렀다, 답이 비지 않았다, 꼭 들어갈 값이 답에 있다.
/// 같은 도구를 두 번 부른 것은 틀리지 않은 것으로 본다.
/// </summary>
internal static class ScenarioGrader
{
    public static Grade Check(Scenario scenario, LoopResult result)
    {
        if (result.End == LoopEnd.RoundLimit)
        {
            return new Grade(false, "roundLimit");
        }

        if (result.End == LoopEnd.ParseFailed)
        {
            return new Grade(false, "parseFailed");
        }

        if (result.Calls.Any(call => scenario.Calls.All(expected => expected.Tool != call.Name)))
        {
            return new Grade(false, "unexpectedTool");
        }

        foreach (var expected in scenario.Calls)
        {
            if (!result.Calls.Any(call => call.Name == expected.Tool && expected.Rules.All(rule => Matches(call, rule))))
            {
                return new Grade(false, result.Calls.Any(call => call.Name == expected.Tool) ? "wrongArguments" : "missingCall");
            }
        }

        if (string.IsNullOrWhiteSpace(result.Answer))
        {
            return new Grade(false, "emptyAnswer");
        }

        if (scenario.MustMention.Any(group => !group.Any(word => result.Answer.Contains(word, StringComparison.OrdinalIgnoreCase))))
        {
            return new Grade(false, "missingValue");
        }

        return Grade.Pass;
    }

    private static bool Matches(ToolRun call, ArgRule rule)
    {
        if (!call.Arguments.TryGetValue(rule.Key, out var value))
        {
            return false;
        }

        var text = ArgumentText.Of(value).Trim();
        return rule.Contains
            ? text.Contains(rule.Value, StringComparison.OrdinalIgnoreCase)
            : string.Equals(text, rule.Value, StringComparison.OrdinalIgnoreCase);
    }
}
