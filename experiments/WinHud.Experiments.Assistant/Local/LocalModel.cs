using System.Diagnostics;
using System.Text;
using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;

namespace WinHud.Experiments.Assistant.Local;

/// <summary>
/// LLamaSharp로 GGUF 모델을 이 프로세스의 그래픽카드에 올리고 글을 생성한다.
/// 실행기(executor)를 쓰지 않고 생성 순서를 직접 돈다. 첫 토큰까지의 시간을 재고,
/// 특수 토큰을 글로 보고, 멈춤 글자에서 끊기 위해서다.
/// 대화마다 기억(KV 캐시)을 비우고 프롬프트 전체를 다시 넣는다.
/// </summary>
internal sealed class LocalModel : ITextGenerator, IDisposable
{
    private const uint BatchSize = 2048;

    private readonly LLamaWeights _weights;
    private readonly LLamaContext _context;
    private readonly uint _contextSize;

    private LocalModel(LLamaWeights weights, LLamaContext context, uint contextSize)
    {
        _weights = weights;
        _context = context;
        _contextSize = contextSize;
    }

    /// <summary>모델을 올린다. 모든 층을 그래픽카드에 올린다(GpuLayerCount 999).</summary>
    public static LocalModel Load(string path, uint contextSize)
    {
        var parameters = new ModelParams(path)
        {
            ContextSize = contextSize,
            GpuLayerCount = 999,
            BatchSize = BatchSize,
            UBatchSize = 512,
        };
        var weights = LLamaWeights.LoadFromFile(parameters);
        try
        {
            return new LocalModel(weights, weights.CreateContext(parameters), contextSize);
        }
        catch
        {
            weights.Dispose();
            throw;
        }
    }

    public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken)
    {
        _context.NativeHandle.MemoryClear();
        var clock = Stopwatch.StartNew();
        var prompt = _context.Tokenize(request.Prompt, addBos: true, special: true);
        if (prompt.Length + request.Sampling.MaxTokens > _contextSize)
        {
            throw new InvalidOperationException($"prompt too long: {prompt.Length} tokens");
        }

        var batch = new LLamaBatch();
        for (var start = 0; start < prompt.Length; start += (int)BatchSize)
        {
            var count = Math.Min((int)BatchSize, prompt.Length - start);
            batch.Clear();
            batch.AddRange(prompt.AsSpan(start, count), start, LLamaSeqId.Zero, start + count == prompt.Length);
            Decode(batch);
        }

        using var pipeline = new DefaultSamplingPipeline
        {
            Temperature = request.Sampling.Temperature,
            TopP = request.Sampling.TopP,
            TopK = request.Sampling.TopK,
            MinP = 0f,
            Seed = request.Seed,
            Grammar = request.Grammar is null ? null : new Grammar(request.Grammar, "root"),
        };
        var decoder = new StreamingTokenDecoder(_context) { DecodeSpecialTokens = true };
        var text = new StringBuilder();
        var generated = 0;
        var firstToken = 0.0;
        var end = GenerationEnd.TokenLimit;
        var position = prompt.Length;
        var logitIndex = batch.TokenCount - 1;

        while (generated < request.Sampling.MaxTokens)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // llama_sampler_sample이 고른 토큰을 스스로 받아들인다(llama.h). Accept를 따로 부르면 문법이 두 번 나아간다.
            var token = pipeline.Sample(_context.NativeHandle, logitIndex);
            if (token.IsEndOfGeneration(_weights.Vocab))
            {
                end = GenerationEnd.EndOfGeneration;
                break;
            }

            if (generated == 0)
            {
                firstToken = clock.Elapsed.TotalSeconds;
            }

            generated++;
            decoder.Add(token);
            text.Append(decoder.Read());
            var stop = StopText.Find(text.ToString(), request.StopTexts);
            if (stop >= 0)
            {
                text.Length = stop;
                end = GenerationEnd.StopText;
                break;
            }

            batch.Clear();
            batch.Add(token, position++, LLamaSeqId.Zero, true);
            Decode(batch);
            logitIndex = 0;
        }

        return new GenerationResult(text.ToString(), prompt.Length, generated, firstToken, clock.Elapsed.TotalSeconds, end);
    }

    public void Dispose()
    {
        _context.Dispose();
        _weights.Dispose();
    }

    private void Decode(LLamaBatch batch)
    {
        var result = _context.Decode(batch);
        if (result != DecodeResult.Ok)
        {
            throw new InvalidOperationException("decode failed: " + result);
        }
    }
}
