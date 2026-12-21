using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LLama.Native;

namespace WinHud.Experiments.Assistant.Local;

/// <summary>
/// 첫 네이티브 호출 전에 한 번 부른다. CUDA 실행 파일 폴더를 PATH 앞에 넣고(문서 08 4절),
/// CUDA만 쓰게 하고(다른 백엔드로 넘어가지 않게), llama.cpp의 로그를 파일에 남긴다.
/// 로그에는 모델의 정보와 장치 이름이 들어가고 대화 내용은 들어가지 않는다.
/// </summary>
internal static partial class NativeSetup
{
    private static readonly object Gate = new();
    private static bool _prepared;
    private static StreamWriter? _log;

    /// <summary>llama.cpp가 로그에 적은 "몇 층 중 몇 층을 그래픽카드에 올렸는지". 예: "49/49".</summary>
    public static string? OffloadedLayers { get; private set; }

    public static void Prepare(string cudaFolder, string logPath)
    {
        lock (Gate)
        {
            if (_prepared)
            {
                return;
            }

            _prepared = true;
            if (Directory.Exists(cudaFolder))
            {
                Environment.SetEnvironmentVariable(
                    "PATH", cudaFolder + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            _log = new StreamWriter(logPath, append: false, new UTF8Encoding(false)) { AutoFlush = true };
            NativeLibraryConfig.All
                .WithCuda(true)
                .WithAutoFallback(false)
                .WithLogCallback((level, message) =>
                {
                    lock (Gate)
                    {
                        _log?.Write(level + ": " + message);
                        OffloadedLayers = ParseOffload(message) ?? OffloadedLayers;
                    }
                });
        }
    }

    public static bool GpuOffload() => NativeApi.llama_supports_gpu_offload();

    public static string? ParseOffload(string line)
    {
        var match = OffloadPattern().Match(line);
        return match.Success ? match.Groups[1].Value + "/" + match.Groups[2].Value : null;
    }

    [GeneratedRegex(@"offloaded (\d+)/(\d+) layers to GPU")]
    private static partial Regex OffloadPattern();
}
