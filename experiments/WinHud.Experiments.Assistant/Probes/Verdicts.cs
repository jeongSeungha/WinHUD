namespace WinHud.Experiments.Assistant.Probes;

/// <summary>실험 1에서 올리고 내린 한 번. 그래픽 메모리는 이 프로세스의 전용 메모리(바이트)다.</summary>
internal sealed record LoadCycle(long Before, long Loaded, long Unloaded, double LoadSeconds);

/// <summary>문서 08 1절의 통과 기준. 숫자를 바꾸려면 문서를 먼저 고친다.</summary>
internal static class Verdicts
{
    public const long VramLimitBytes = 10L * 1024 * 1024 * 1024;
    public const double LoadSecondsLimit = 30;
    public const long UnloadToleranceBytes = 500L * 1024 * 1024;
    public const double OnGpuShare = 0.9;
    public const int ToolRuns = 60;
    public const int ToolPassMin = 54;
    public const double FirstTokenLimitSeconds = 2.0;
    public const double TokensPerSecondMin = 20;
    public const int KoreanQuestionCount = 10;
    public const int KoreanPassMin = 8;

    public static bool OnGpu(LoadCycle cycle, long modelBytes) => cycle.Loaded - cycle.Before >= (long)(modelBytes * OnGpuShare);

    public static bool Experiment1(IReadOnlyList<LoadCycle> cycles, long modelBytes) =>
        cycles.Count > 0 && cycles.All(cycle =>
            OnGpu(cycle, modelBytes)
            && cycle.Loaded <= VramLimitBytes
            && cycle.LoadSeconds <= LoadSecondsLimit
            && cycle.Unloaded - cycle.Before <= UnloadToleranceBytes);

    /// <summary>둘 다 넘으면 정한 형식. 모델 파일을 바꿔 끼워도 같은 코드가 돌기 때문이다(문서 08 5절).</summary>
    public static string RecommendedFormat(int native, int fixedCount) =>
        fixedCount >= ToolPassMin ? "fixed" : native >= ToolPassMin ? "native" : "none";

    public static bool Experiment2(int native, int fixedCount) => RecommendedFormat(native, fixedCount) != "none";

    public static bool Experiment3Timing(double firstTokenMedian, double tokensPerSecondMedian) =>
        firstTokenMedian <= FirstTokenLimitSeconds && tokensPerSecondMedian >= TokensPerSecondMin;

    public static bool Korean(int passed) => passed >= KoreanPassMin;

    public static string Word(bool passed) => passed ? "PASS" : "FAIL";
}
