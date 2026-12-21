using System.Diagnostics;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.AI;
using WinHud.Experiments.Assistant.Chat;
using WinHud.Experiments.Assistant.Local;
using WinHud.Experiments.Assistant.Measure;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 게임과 그래픽 메모리를 나눠 쓸 수 있는지(문서 08 5절 "같이 적는 것").
/// 모델을 올려 두고 게임이 도는 동안 30초마다 속도를 재고, 게임이 도는 채로 내렸다 다시 올린다.
/// 게임의 이름은 적지 않는다. 게임이 끊겼는지는 사용자에게 물어 note로 적는다.
/// </summary>
internal static class HoldCommand
{
    private static readonly ChatMessage[] Hello =
    {
        new(ChatRole.System, Prompts.System),
        new(ChatRole.User, "한 문장으로 인사해 주세요."),
    };

    public static int Run(string[] args) => RunAsync(args).GetAwaiter().GetResult();

    private static async Task<int> RunAsync(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "assistant-hold.txt");
        var modelPath = Options.Value(args, "--model") ?? Paths.DefaultModel;
        var minutes = Math.Max(1, Options.Int(args, "--minutes", 10));
        if (!File.Exists(modelPath))
        {
            Console.WriteLine($"모델 파일이 없습니다: {modelPath}.");
            return Commands.UsageError;
        }

        NativeSetup.Prepare(Paths.Cuda, Paths.NativeLog);
        var report = new ProbeReport("assistant-hold", DateTimeOffset.Now);
        var model = LocalModel.Load(modelPath, 8192);
        var baseline = new List<double>();
        for (var i = 0; i < 3; i++)
        {
            baseline.Add(await MeasureAsync(model));
        }

        report.Add("baselineTokensPerSecond", Stats.Median(baseline), "0.0");

        Console.WriteLine($"이제 게임을 켜 주세요. 60초 뒤부터 {minutes}분 동안 30초마다 속도를 잽니다.");
        await Task.Delay(TimeSpan.FromSeconds(60));
        var during = new List<double>();
        var failures = 0;
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromMinutes(minutes))
        {
            try
            {
                during.Add(await MeasureAsync(model));
            }
            catch (Exception)
            {
                failures++;
            }

            await Task.Delay(TimeSpan.FromSeconds(30));
        }

        report.Add("duringGameSamples", during.Count.ToString(CultureInfo.InvariantCulture));
        report.Add("duringGameTokensPerSecondMedian", Stats.Median(during), "0.0");
        report.Add("duringGameTokensPerSecondMin", during.Count == 0 ? 0 : during.Min(), "0.0");
        report.Add("duringGameFailures", failures.ToString(CultureInfo.InvariantCulture));

        Console.WriteLine("게임을 켠 채로 모델을 내렸다가 다시 올립니다.");
        model.Dispose();
        await Task.Delay(TimeSpan.FromSeconds(2));
        var reload = Stopwatch.StartNew();
        try
        {
            using var again = LocalModel.Load(modelPath, 8192);
            report.Add("reloadDuringGame", "ok");
            report.Add("reloadSeconds", reload.Elapsed.TotalSeconds, "0.0");
            report.Add("reloadTokensPerSecond", await MeasureAsync(again), "0.0");
        }
        catch (Exception error)
        {
            report.Add("reloadDuringGame", "failed:" + error.GetType().Name);
        }

        Console.WriteLine("이제 게임을 꺼도 됩니다. 게임이 끊겼는지 사용자에게 묻고 note --key gameStutter로 적습니다.");
        report.Add("verdict", "RECORDED");
        report.Save(outPath);
        Console.Write(report.ToText());
        return Commands.Ok;
    }

    private static async Task<double> MeasureAsync(LocalModel model)
    {
        var client = new LocalChatClient(model, new GemmaFormat(false), LocalSampling.GemmaDefault with { MaxTokens = 64 });
        await client.GetResponseAsync(Hello, new ChatOptions { Seed = 1 });
        return client.Generations[^1].TokensPerSecond;
    }
}
