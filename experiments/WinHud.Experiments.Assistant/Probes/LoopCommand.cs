using System.Globalization;
using System.IO;
using Microsoft.Extensions.AI;
using WinHud.Experiments.Assistant.Chat;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 실험 4의 시험 실행: 가짜 모델로 대화 순서를 한 바퀴 돌린다. 자동 빌드에서 돈다.
/// 첫 응답의 호출은 식별자가 비어 있다. Gemini처럼 식별자 없이 오는 호출을 흉내 낸다.
/// </summary>
internal static class LoopCommand
{
    public static int Run(string[] args) => RunAsync(args).GetAwaiter().GetResult();

    private static async Task<int> RunAsync(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "assistant-loop.txt");
        var scenario = Scenarios.All.Single(s => s.Id == "read-cpu-temp");
        using var client = new ScriptedChatClient(
            ScriptedChatClient.Calls(new FunctionCallContent("", FakeTools.ReadMetrics)),
            ScriptedChatClient.Text("CPU 온도는 71도입니다."));

        var result = await ToolLoop.RunAsync(
            client,
            Prompts.System,
            scenario.Question,
            new ChatOptions { Tools = FakeTools.AsTools() },
            (name, arguments) => FakeTools.Run(name, arguments, FakePc.Normal));
        var grade = ScenarioGrader.Check(scenario, result);

        var report = new ProbeReport("assistant-loop", DateTimeOffset.Now);
        report.Add("rounds", result.Rounds.ToString(CultureInfo.InvariantCulture));
        report.Add("calls", string.Join(",", result.Calls.Select(call => call.Name)));
        report.Add("filledCallIds", result.FilledIds.ToString(CultureInfo.InvariantCulture));
        report.Add("grade", grade.Reason);
        report.Add("verdict", grade.Passed ? "PASS" : "FAIL");
        report.Save(outPath);
        Console.Write(report.ToText());
        return grade.Passed ? Commands.Ok : Commands.NotMet;
    }
}
