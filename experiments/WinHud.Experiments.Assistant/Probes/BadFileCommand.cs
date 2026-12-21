using System.Diagnostics;
using System.IO;
using System.Reflection;
using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 망가진 모델 파일을 따로 띄운 프로세스에서 올려 본다(설계 07 10절). 오류로 돌아오는지, 프로세스가 죽는지를 적는다.
/// 두 가지: GGUF가 아닌 파일(64MB), 실제 모델 파일의 앞 200MB만 자른 파일(모델이 있을 때만).
/// </summary>
internal static class BadFileCommand
{
    private const int LoadedCode = 5;

    public static int Run(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "assistant-badfile.txt");
        var modelPath = Options.Value(args, "--model") ?? Paths.DefaultModel;
        var report = new ProbeReport("assistant-badfile", DateTimeOffset.Now);
        var folder = Directory.CreateTempSubdirectory("winhud-badfile-").FullName;
        try
        {
            var notGguf = Path.Combine(folder, "not-gguf.gguf");
            var bytes = new byte[64 * 1024 * 1024];
            new Random(1).NextBytes(bytes);
            File.WriteAllBytes(notGguf, bytes);
            report.Add("notGguf", Probe(notGguf));

            if (File.Exists(modelPath))
            {
                var truncated = Path.Combine(folder, "truncated.gguf");
                using (var source = File.OpenRead(modelPath))
                using (var target = File.Create(truncated))
                {
                    var buffer = new byte[1024 * 1024];
                    for (var i = 0; i < 200; i++)
                    {
                        var read = source.Read(buffer, 0, buffer.Length);
                        target.Write(buffer, 0, read);
                    }
                }

                report.Add("truncated", Probe(truncated));
            }
            else
            {
                report.Add("truncated", "skipped (no model file)");
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        report.Add("verdict", "RECORDED");
        report.Save(outPath);
        Console.Write(report.ToText());
        return Commands.Ok;
    }

    /// <summary>badfile이 띄우는 프로세스. 사람이 직접 부르지 않는다.</summary>
    public static int RunChild(string[] args)
    {
        if (args.Length != 1)
        {
            return Commands.UsageError;
        }

        NativeSetup.Prepare(Paths.Cuda, Paths.NativeLog);
        try
        {
            using var model = LocalModel.Load(args[0], 512);
            Console.WriteLine("outcome: loaded");
            return LoadedCode;
        }
        catch (Exception error)
        {
            Console.WriteLine("outcome: managed " + error.GetType().Name);
            return Commands.Ok;
        }
    }

    private static string Probe(string path)
    {
        var self = Environment.ProcessPath!;
        var start = new ProcessStartInfo(self) { RedirectStandardOutput = true, UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        }

        start.ArgumentList.Add("badfile-child");
        start.ArgumentList.Add(path);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(2)))
        {
            process.Kill(entireProcessTree: true);
            return BadFileOutcome.Describe(BadFileOutcome.TimedOut, "");
        }

        return BadFileOutcome.Describe(process.ExitCode, output.GetAwaiter().GetResult());
    }
}

internal static class BadFileOutcome
{
    public const int TimedOut = int.MinValue;

    public static string Describe(int exitCode, string output)
    {
        if (exitCode == TimedOut)
        {
            return "timeout";
        }

        const string Managed = "outcome: managed ";
        var line = output.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(Managed, StringComparison.Ordinal));
        return exitCode switch
        {
            0 when line is not null => "managedError " + line[Managed.Length..],
            5 => "loaded",
            _ => $"processDied 0x{(uint)exitCode:X8}",
        };
    }
}
