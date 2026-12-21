using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Extensions.AI;
using WinHud.Experiments.Assistant.Chat;
using WinHud.Experiments.Assistant.Cloud;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 고른 클라우드 모델에 실험 2와 같은 상황 20개를 한 번씩 돌린다(문서 08 8절, 키가 준비된 날).
/// 흘려보내기 한 번, 틀린 키의 오류 종류도 적는다. 오류는 종류만 적고 메시지는 적지 않는다.
/// </summary>
internal static class CloudCommand
{
    private const int PassMin = 18;

    public static int Run(string[] args) => RunAsync(args, KeyStore.Default).GetAwaiter().GetResult();

    public static async Task<int> RunAsync(string[] args, KeyStore keys)
    {
        var provider = Options.Value(args, "--provider");
        if (provider is null || !KeyStore.Providers.Contains(provider))
        {
            Console.WriteLine("usage: cloud --provider claude|openai|gemini [--model <이름>] [--out <파일>]");
            return Commands.UsageError;
        }

        var model = Options.Value(args, "--model") ?? CloudClients.DefaultModel(provider);
        if (model is null)
        {
            Console.WriteLine("openai와 gemini는 --model로 모델 이름을 적어야 합니다.");
            return Commands.UsageError;
        }

        var key = keys.Load(provider);
        if (key is null)
        {
            Console.WriteLine($"{provider}의 키가 없습니다. 사용자가 자기 터미널에서 key-set --provider {provider}를 먼저 실행해야 합니다.");
            return Commands.UsageError;
        }

        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", $"assistant-cloud-{provider}.txt");
        var report = new ProbeReport("assistant-cloud", DateTimeOffset.Now);
        report.Add("provider", provider);
        report.Add("model", model);

        var tools = FakeTools.AsTools();
        var passed = 0;
        var most = 0;
        var filled = 0;
        var failures = new Tally();
        using var client = CloudClients.Create(provider, key, model);
        foreach (var scenario in Scenarios.All)
        {
            Console.WriteLine($"{provider} {scenario.Id}");
            try
            {
                var result = await ToolLoop.RunAsync(
                    client,
                    Prompts.System,
                    scenario.Question,
                    new ChatOptions { Tools = tools, MaxOutputTokens = 1024 },
                    (name, arguments) => FakeTools.Run(name, arguments, FakePc.Normal));
                most = Math.Max(most, result.MostCallsInOneResponse);
                filled += result.FilledIds;
                var grade = ScenarioGrader.Check(scenario, result);
                if (grade.Passed)
                {
                    passed++;
                }
                else
                {
                    failures.Add(grade.Reason);
                }
            }
            catch (Exception error)
            {
                failures.Add("error:" + error.GetType().Name);
            }
        }

        report.Add("scenarios", $"{passed}/{Scenarios.All.Count}");
        report.Add("failures", failures.ToString());
        report.Add("mostCallsInOneResponse", most.ToString(CultureInfo.InvariantCulture));
        report.Add("filledCallIds", filled.ToString(CultureInfo.InvariantCulture));

        var updates = 0;
        var streamed = new StringBuilder();
        try
        {
            await foreach (var update in client.GetStreamingResponseAsync(new[] { new ChatMessage(ChatRole.User, "한 문장으로 인사해 주세요.") }))
            {
                updates++;
                streamed.Append(update.Text);
            }

            report.Add("streamingUpdates", updates.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception error)
        {
            report.Add("streamingUpdates", "error:" + error.GetType().Name);
        }

        report.Add("streamingText", streamed.Length > 0 ? "yes" : "no");
        report.Add("badKeyError", await BadKeyErrorAsync(provider, model));

        var ok = passed >= PassMin && streamed.Length > 0;
        report.Add("verdict", Verdicts.Word(ok));
        report.Save(outPath);
        Console.Write(report.ToText());
        return ok ? Commands.Ok : Commands.NotMet;
    }

    private static async Task<string> BadKeyErrorAsync(string provider, string model)
    {
        try
        {
            using var bad = CloudClients.Create(provider, "invalid-key-for-winhud-test", model);
            await bad.GetResponseAsync(new[] { new ChatMessage(ChatRole.User, "안녕하세요") });
            return "none";
        }
        catch (Exception error)
        {
            return error.GetType().Name;
        }
    }
}
