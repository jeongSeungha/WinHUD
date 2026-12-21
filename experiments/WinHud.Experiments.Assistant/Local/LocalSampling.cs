namespace WinHud.Experiments.Assistant.Local;

/// <summary>고르는 방식. 기본값은 모델 제작자가 권한 값이다(온도 1.0, top-p 0.95, top-k 64).</summary>
internal sealed record LocalSampling(float Temperature, float TopP, int TopK, int MaxTokens)
{
    public static LocalSampling GemmaDefault { get; } = new(1.0f, 0.95f, 64, 384);
}
