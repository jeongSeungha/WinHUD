namespace WinHud.Experiments.Assistant.Local;

internal sealed record GenerationRequest(string Prompt, LocalSampling Sampling, uint Seed, string? Grammar, IReadOnlyList<string> StopTexts);

internal enum GenerationEnd
{
    EndOfGeneration,
    StopText,
    TokenLimit,
}

/// <summary>생성 한 번의 결과와 시간. FirstTokenSeconds는 프롬프트를 넣기 시작한 때부터 첫 토큰까지다.</summary>
internal sealed record GenerationResult(string Text, int PromptTokens, int GeneratedTokens, double FirstTokenSeconds, double TotalSeconds, GenerationEnd End)
{
    /// <summary>첫 토큰 뒤의 생성 속도. 첫 토큰까지의 시간은 프롬프트 처리라서 뺀다.</summary>
    public double TokensPerSecond =>
        GeneratedTokens > 1 && TotalSeconds > FirstTokenSeconds ? (GeneratedTokens - 1) / (TotalSeconds - FirstTokenSeconds) : 0;

    public bool Empty => string.IsNullOrWhiteSpace(Text);
}

/// <summary>글을 생성하는 것. 실제는 LocalModel, 테스트는 가짜다.</summary>
internal interface ITextGenerator
{
    GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken);
}
