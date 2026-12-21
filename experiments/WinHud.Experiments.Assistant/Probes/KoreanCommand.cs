using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Extensions.AI;
using WinHud.Experiments.Assistant.Chat;
using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 실험 3의 한국어. 개수 없이 돌리면 답 열 개를 레포 밖의 파일에만 적는다(사용자만 읽는다).
/// 사용자가 통과한 개수를 정하면 --passed로 판정을 남긴다. 답은 결과 파일과 화면에 싣지 않는다.
/// </summary>
internal static class KoreanCommand
{
    public static int Run(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "assistant-korean.txt");
        if (Options.Value(args, "--passed") is { } passedText)
        {
            if (!int.TryParse(passedText, NumberStyles.None, CultureInfo.InvariantCulture, out var passed)
                || passed > Verdicts.KoreanQuestionCount)
            {
                Console.WriteLine("usage: korean --passed <0~10> [--out <파일>]");
                return Commands.UsageError;
            }

            var report = new ProbeReport("assistant-korean", DateTimeOffset.Now);
            report.Add("questions", Verdicts.KoreanQuestionCount.ToString(CultureInfo.InvariantCulture));
            report.Add("passed", passed.ToString(CultureInfo.InvariantCulture));
            var ok = Verdicts.Korean(passed);
            report.Add("verdict", Verdicts.Word(ok));
            report.Save(outPath);
            Console.Write(report.ToText());
            return ok ? Commands.Ok : Commands.NotMet;
        }

        var modelPath = Options.Value(args, "--model") ?? Paths.DefaultModel;
        if (!File.Exists(modelPath))
        {
            Console.WriteLine($"모델 파일이 없습니다: {modelPath}.");
            return Commands.UsageError;
        }

        NativeSetup.Prepare(Paths.Cuda, Paths.NativeLog);
        using var model = LocalModel.Load(modelPath, 8192);
        var client = new LocalChatClient(model, new GemmaFormat(false), LocalSampling.GemmaDefault with { MaxTokens = 512 });
        var text = new StringBuilder();
        for (var i = 0; i < KoreanQuestions.All.Count; i++)
        {
            Console.WriteLine($"한국어 {i + 1}/{KoreanQuestions.All.Count}");
            var response = client.GetResponseAsync(
                new[] { new ChatMessage(ChatRole.System, Prompts.System), new ChatMessage(ChatRole.User, KoreanQuestions.All[i]) },
                new ChatOptions { Seed = 1 }).GetAwaiter().GetResult();
            text.Append($"질문 {i + 1}\n{KoreanQuestions.All[i]}\n\n답\n{response.Text}\n\n---\n\n");
        }

        File.WriteAllText(Paths.KoreanAnswers, text.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"답 열 개를 {Paths.KoreanAnswers}에 적었습니다. 이 파일은 사용자만 읽습니다.");
        Console.WriteLine("답마다 '자연스러운 한국어이고 내용이 맞다'면 통과입니다. 통과한 개수로 다음을 실행합니다:");
        Console.WriteLine("korean --passed <개수> --out experiments/results/assistant-korean.txt");
        return Commands.Ok;
    }
}
