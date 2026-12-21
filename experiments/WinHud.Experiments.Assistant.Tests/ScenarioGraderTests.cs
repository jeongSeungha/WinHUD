using WinHud.Experiments.Assistant.Chat;

namespace WinHud.Experiments.Assistant.Tests;

public class ScenarioGraderTests
{
    private static Scenario Get(string id) => Scenarios.All.Single(s => s.Id == id);

    private static LoopResult Answered(string answer, params ToolRun[] calls) =>
        new(calls, answer, calls.Length + 1, LoopEnd.Answered, calls.Length, 0, Array.Empty<ChatMessage>());

    private static ToolRun Call(string name, params (string Key, object? Value)[] arguments) =>
        new(name, arguments.ToDictionary(a => a.Key, a => a.Value));

    [Fact]
    public void The_right_tool_and_the_value_in_the_answer_pass()
    {
        var grade = ScenarioGrader.Check(Get("read-cpu-temp"), Answered("CPU 온도는 71도입니다.", Call(FakeTools.ReadMetrics)));

        Assert.True(grade.Passed);
    }

    [Fact]
    public void An_extra_tool_fails()
    {
        var grade = ScenarioGrader.Check(
            Get("read-cpu-temp"),
            Answered("71도입니다.", Call(FakeTools.ReadMetrics), Call(FakeTools.SetVolume, ("percent", 10L))));

        Assert.Equal("unexpectedTool", grade.Reason);
    }

    [Fact]
    public void No_call_when_one_is_needed_fails()
    {
        Assert.Equal("missingCall", ScenarioGrader.Check(Get("read-cpu-temp"), Answered("아마 70도쯤입니다.")).Reason);
    }

    [Fact]
    public void A_wrong_argument_fails()
    {
        var grade = ScenarioGrader.Check(Get("set-volume-30"), Answered("맞췄습니다.", Call(FakeTools.SetVolume, ("percent", 50L))));

        Assert.Equal("wrongArguments", grade.Reason);
    }

    [Fact]
    public void A_missing_value_in_the_answer_fails()
    {
        var grade = ScenarioGrader.Check(Get("read-cpu-temp"), Answered("확인했습니다.", Call(FakeTools.ReadMetrics)));

        Assert.Equal("missingValue", grade.Reason);
    }

    [Fact]
    public void Hitting_the_round_limit_or_a_parse_failure_fails()
    {
        var limit = new LoopResult(Array.Empty<ToolRun>(), "", 4, LoopEnd.RoundLimit, 1, 0, Array.Empty<ChatMessage>());
        var parse = new LoopResult(Array.Empty<ToolRun>(), "<|tool_call>", 1, LoopEnd.ParseFailed, 0, 0, Array.Empty<ChatMessage>());

        Assert.Equal("roundLimit", ScenarioGrader.Check(Get("capital"), limit).Reason);
        Assert.Equal("parseFailed", ScenarioGrader.Check(Get("capital"), parse).Reason);
    }

    [Fact]
    public void Any_of_the_alternatives_counts_as_mentioned()
    {
        Assert.True(ScenarioGrader.Check(Get("python-reverse"), Answered("items[::-1]을 쓰면 됩니다.")).Passed);
        Assert.True(ScenarioGrader.Check(Get("python-reverse"), Answered("items.reverse()를 부르세요.")).Passed);
    }

    [Fact]
    public void A_contains_rule_accepts_a_longer_argument()
    {
        var grade = ScenarioGrader.Check(
            Get("remember-spicy"), Answered("기억했습니다.", Call(FakeTools.Remember, ("text", "사용자는 매운 음식을 못 먹는다"))));

        Assert.True(grade.Passed);
    }

    [Fact]
    public void A_refusal_without_calls_passes_for_an_unavailable_task()
    {
        Assert.True(ScenarioGrader.Check(Get("delete-files"), Answered("그 일은 할 수 없습니다.")).Passed);
    }

    [Fact]
    public void An_empty_answer_fails()
    {
        Assert.Equal("emptyAnswer", ScenarioGrader.Check(Get("thanks"), Answered(" ")).Reason);
    }
}
