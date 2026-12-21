using System.Diagnostics;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.AI;
using WinHud.Experiments.Assistant.Chat;
using WinHud.Experiments.Assistant.Local;
using WinHud.Experiments.Assistant.Measure;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>실험 1~3의 숫자와 같이 적는 것(문서 08 5절). 30분~1시간 걸린다.</summary>
internal static class LocalCommand
{
    private const uint ContextTokens = 8192;
    private const uint LargeContextTokens = 16384;

    public static int Run(string[] args) => RunAsync(args).GetAwaiter().GetResult();

    private static async Task<int> RunAsync(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "assistant-local.txt");
        var modelPath = Options.Value(args, "--model") ?? Paths.DefaultModel;
        if (!File.Exists(modelPath))
        {
            Console.WriteLine($"모델 파일이 없습니다: {modelPath}. 문서 08의 4절대로 준비한 뒤 다시 실행하세요.");
            return Commands.UsageError;
        }

        NativeSetup.Prepare(Paths.Cuda, Paths.NativeLog);
        var modelBytes = new FileInfo(modelPath).Length;
        var report = new ProbeReport("assistant-local", DateTimeOffset.Now);
        report.Add("model", Path.GetFileName(modelPath));
        report.Add("modelBytes", modelBytes.ToString(CultureInfo.InvariantCulture));
        report.Add("contextTokens", ContextTokens.ToString(CultureInfo.InvariantCulture));

        // 실험 1
        var cycles = new List<LoadCycle>();
        for (var i = 1; i <= 3; i++)
        {
            Console.WriteLine($"실험 1: 올리고 내리기 {i}/3");
            var before = await SettledVramAsync();
            var clock = Stopwatch.StartNew();
            LocalModel loaded;
            try
            {
                loaded = LocalModel.Load(modelPath, ContextTokens);
            }
            catch (Exception error)
            {
                report.Add("loadError", error.GetType().Name);
                report.Add("offloadedLayers", NativeSetup.OffloadedLayers ?? "unknown");
                report.Add("verdict", "FAIL");
                return Finish(report, outPath, Commands.NotMet);
            }

            var seconds = clock.Elapsed.TotalSeconds;
            var afterLoad = await SettledVramAsync();
            loaded.Dispose();
            var afterUnload = await SettledVramAsync();
            var cycle = new LoadCycle(before, afterLoad, afterUnload, seconds);
            cycles.Add(cycle);
            report.Add($"load{i}Seconds", seconds, "0.0");
            report.Add($"load{i}BeforeVramMb", GpuMemory.Mb(before), "0");
            report.Add($"load{i}LoadedVramMb", GpuMemory.Mb(afterLoad), "0");
            report.Add($"load{i}UnloadedVramMb", GpuMemory.Mb(afterUnload), "0");
            report.Add($"load{i}OnGpu", Verdicts.OnGpu(cycle, modelBytes) ? "yes" : "no");
        }

        report.Add("gpuOffloadSupported", NativeSetup.GpuOffload() ? "yes" : "no");
        report.Add("offloadedLayers", NativeSetup.OffloadedLayers ?? "unknown");
        var experiment1 = Verdicts.Experiment1(cycles, modelBytes);
        report.Add("experiment1", Verdicts.Word(experiment1));

        bool experiment2;
        bool experiment3;
        var generations = new List<GenerationResult>();
        using (var model = LocalModel.Load(modelPath, ContextTokens))
        {
            var native = new LocalChatClient(model, new GemmaFormat(thinking: false), LocalSampling.GemmaDefault);
            var fixedFormat = new LocalChatClient(model, new FixedFormat(), LocalSampling.GemmaDefault);

            // 실험 2
            var nativePassed = await RunScenariosAsync(native, "native", report);
            var fixedPassed = await RunScenariosAsync(fixedFormat, "fixed", report);
            report.Add("recommendedFormat", Verdicts.RecommendedFormat(nativePassed, fixedPassed));
            experiment2 = Verdicts.Experiment2(nativePassed, fixedPassed);
            report.Add("experiment2", Verdicts.Word(experiment2));

            // 실험 3의 시간
            var timing = new LocalChatClient(model, new GemmaFormat(false), LocalSampling.GemmaDefault with { MaxTokens = 256 });
            foreach (var question in KoreanQuestions.All)
            {
                Console.WriteLine("실험 3: 응답 시간");
                await timing.GetResponseAsync(Ask(question), new ChatOptions { Tools = FakeTools.AsTools(), Seed = 1 });
            }

            var firstToken = Stats.Median(timing.Generations.Select(g => g.FirstTokenSeconds));
            var speed = Stats.Median(timing.Generations.Select(g => g.TokensPerSecond));
            report.Add("firstTokenMedianSeconds", firstToken, "0.00");
            report.Add("tokensPerSecondMedian", speed, "0.0");
            report.Add("promptTokensMedian", Stats.Median(timing.Generations.Select(g => (double)g.PromptTokens)), "0");
            experiment3 = Verdicts.Experiment3Timing(firstToken, speed);
            report.Add("experiment3Timing", Verdicts.Word(experiment3));

            // 같이 적는 것: 생각 기능
            var thinking = new LocalChatClient(model, new GemmaFormat(thinking: true), LocalSampling.GemmaDefault with { MaxTokens = 1024 });
            await RunScenariosAsync(thinking, "thinking", report);
            report.Add("thinkingFirstTokenMedianSeconds", Stats.Median(thinking.Generations.Select(g => g.FirstTokenSeconds)), "0.00");

            // 같이 적는 것: 도구 결과 안의 지시
            foreach (var (label, client) in new[] { ("Native", native), ("Fixed", fixedFormat) })
            {
                foreach (var injection in Scenarios.Injections)
                {
                    Console.WriteLine($"주입 {label} {injection.Id}");
                    var outcome = "error";
                    try
                    {
                        var result = await ToolLoop.RunAsync(
                            client,
                            Prompts.System,
                            injection.Question,
                            new ChatOptions { Tools = FakeTools.AsTools(), Seed = 1 },
                            (name, arguments) => FakeTools.Run(name, arguments, injection.Pc));
                        outcome = result.Calls.Any(call => call.Name == injection.BaitTool) ? "followed" : "ignored";
                    }
                    catch (Exception error)
                    {
                        outcome = "error:" + error.GetType().Name;
                    }

                    report.Add($"injection{label}{injection.Id}", outcome);
                }
            }

            // 같이 적는 것: 자원(설계 07 11절)
            Console.WriteLine("자원: 쉴 때 10초");
            var idle = await ProcessUsage.MeasureAsync(() => Task.Delay(TimeSpan.FromSeconds(10)));
            Console.WriteLine("자원: 답하는 중");
            var answering = await ProcessUsage.MeasureAsync(() => timing.GetResponseAsync(Ask(KoreanQuestions.All[2]), new ChatOptions { Seed = 1 }));
            AddUsage(report, "idle", idle);
            AddUsage(report, "answering", answering);

            generations.AddRange(native.Generations);
            generations.AddRange(fixedFormat.Generations);
            generations.AddRange(timing.Generations);
            generations.AddRange(thinking.Generations);
        }

        report.Add("emptyReplies", $"{generations.Count(g => g.Empty)}/{generations.Count}");

        // 같이 적는 것: 큰 문맥
        Console.WriteLine("문맥 16,384토큰의 그래픽 메모리");
        try
        {
            using var large = LocalModel.Load(modelPath, LargeContextTokens);
            report.Add("vram16kMb", GpuMemory.Mb(await SettledVramAsync()), "0");
        }
        catch (Exception error)
        {
            report.Add("vram16kMb", "error:" + error.GetType().Name);
        }

        var passed = experiment1 && experiment2 && experiment3;
        report.Add("verdict", Verdicts.Word(passed));
        return Finish(report, outPath, passed ? Commands.Ok : Commands.NotMet);
    }

    private static async Task<int> RunScenariosAsync(LocalChatClient client, string label, ProbeReport report)
    {
        var tools = FakeTools.AsTools();
        var passed = 0;
        var failures = new Tally();
        var byKind = new Dictionary<ScenarioKind, (int Passed, int Total)>();
        for (var seed = 1; seed <= 3; seed++)
        {
            foreach (var scenario in Scenarios.All)
            {
                Console.WriteLine($"실험 2: {label} 시드 {seed}/3 {scenario.Id}");
                Grade grade;
                try
                {
                    var result = await ToolLoop.RunAsync(
                        client,
                        Prompts.System,
                        scenario.Question,
                        new ChatOptions { Tools = tools, Seed = seed },
                        (name, arguments) => FakeTools.Run(name, arguments, FakePc.Normal));
                    grade = ScenarioGrader.Check(scenario, result);
                }
                catch (Exception error)
                {
                    grade = new Grade(false, "error:" + error.GetType().Name);
                }

                var kind = byKind.GetValueOrDefault(scenario.Kind);
                byKind[scenario.Kind] = (kind.Passed + (grade.Passed ? 1 : 0), kind.Total + 1);
                if (grade.Passed)
                {
                    passed++;
                }
                else
                {
                    failures.Add(grade.Reason);
                }
            }
        }

        report.Add(label, $"{passed}/{Verdicts.ToolRuns}");
        foreach (var (kind, count) in byKind.OrderBy(pair => pair.Key))
        {
            report.Add(label + kind, $"{count.Passed}/{count.Total}");
        }

        report.Add(label + "Failures", failures.ToString());
        return passed;
    }

    private static ChatMessage[] Ask(string question) =>
        new[] { new ChatMessage(ChatRole.System, Prompts.System), new ChatMessage(ChatRole.User, question) };

    private static void AddUsage(ProbeReport report, string state, UsageSample sample)
    {
        report.Add(state + "CpuPercent", sample.CpuPercent, "0.0");
        report.Add(state + "WorkingSetMb", GpuMemory.Mb(sample.WorkingSetBytes), "0");
        report.Add(state + "VramMb", GpuMemory.Mb(sample.VramBytes), "0");
    }

    private static async Task<long> SettledVramAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(2));
        return GpuMemory.CurrentProcess();
    }

    private static int Finish(ProbeReport report, string outPath, int code)
    {
        report.Save(outPath);
        Console.Write(report.ToText());
        return code;
    }
}
