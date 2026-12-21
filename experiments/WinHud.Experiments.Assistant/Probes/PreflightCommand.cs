using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace WinHud.Experiments.Assistant.Probes;

/// <summary>
/// 실험 전에 준비물을 확인한다(문서 08 4절): 드라이버 버전, CUDA 실행 파일, 모델 파일의 크기와 해시.
/// 아무 폴더도 만들지 않는다.
/// </summary>
internal static class PreflightCommand
{
    /// <summary>CUDA 12.4의 최소 드라이버(NVIDIA 릴리스 노트).</summary>
    public static readonly Version MinimumDriver = new(551, 61);

    public static int Run(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "assistant-preflight.txt");
        var modelPath = Options.Value(args, "--model") ?? Paths.DefaultModel;
        var report = new ProbeReport("assistant-preflight", DateTimeOffset.Now);

        var driver = DriverVersion.Parse(DriverVersion.Query());
        var driverOk = driver is not null && driver >= MinimumDriver;
        report.Add("driverVersion", driver?.ToString() ?? "none");
        report.Add("driverOk", YesNo(driverOk));

        var cudaPath = Environment.GetEnvironmentVariable("CUDA_PATH");
        var source = CudaFiles.Source(Paths.Cuda, cudaPath is null ? null : Path.Combine(cudaPath, "bin"));
        report.Add("cudaSource", source);
        if (source == "missing")
        {
            report.Add("cudaMissing", string.Join(",", CudaFiles.Missing(Paths.Cuda)));
        }

        var modelOk = false;
        if (!File.Exists(modelPath))
        {
            report.Add("modelFile", "missing");
        }
        else
        {
            var bytes = new FileInfo(modelPath).Length;
            var sizeOk = bytes == Paths.ModelBytes;
            report.Add("modelFile", "found");
            report.Add("modelBytes", bytes.ToString(CultureInfo.InvariantCulture));
            report.Add("modelBytesOk", YesNo(sizeOk));
            Console.WriteLine("모델 파일의 SHA-256을 계산하는 중입니다(1분쯤).");
            using var stream = File.OpenRead(modelPath);
            var hashOk = Convert.ToHexStringLower(SHA256.HashData(stream)) == Paths.ModelSha256;
            report.Add("modelSha256Ok", YesNo(hashOk));
            modelOk = sizeOk && hashOk;
        }

        var ok = driverOk && source != "missing" && modelOk;
        report.Add("verdict", Verdicts.Word(ok));
        report.Save(outPath);
        Console.Write(report.ToText());
        return ok ? Commands.Ok : Commands.NotMet;
    }

    private static string YesNo(bool value) => value ? "yes" : "no";
}

internal static class DriverVersion
{
    public static string Query()
    {
        try
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"), "--query-gpu=driver_version --format=csv,noheader")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(10_000);
            return output;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            return "";
        }
    }

    public static Version? Parse(string output)
    {
        var first = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return Version.TryParse(first, out var version) ? version : null;
    }
}

internal static class CudaFiles
{
    /// <summary>llama.cpp의 CUDA 12 빌드가 돌 때 필요한 NVIDIA 파일.</summary>
    public static readonly string[] Required = { "cudart64_12.dll", "cublas64_12.dll", "cublasLt64_12.dll" };

    public static IReadOnlyList<string> Missing(string folder) =>
        Required.Where(file => !File.Exists(Path.Combine(folder, file))).ToList();

    public static string Source(string folder, string? toolkitBin) =>
        Missing(folder).Count == 0 ? "folder"
        : toolkitBin is not null && Missing(toolkitBin).Count == 0 ? "toolkit"
        : "missing";
}
