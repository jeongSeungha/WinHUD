using WinHud.Experiments.Assistant.Chat;
using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Tests;

public class LocalChatClientTests
{
    private sealed class FakeGenerator : ITextGenerator
    {
        private readonly Queue<string> _texts;

        public FakeGenerator(params string[] texts) => _texts = new Queue<string>(texts);

        public List<GenerationRequest> Requests { get; } = new();

        public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return new GenerationResult(_texts.Dequeue(), 100, 20, 0.5, 1.5, GenerationEnd.EndOfGeneration);
        }
    }

    private static readonly ChatMessage[] Question = { new(ChatRole.System, "S"), new(ChatRole.User, "U") };

    [Fact]
    public async Task A_native_call_becomes_a_function_call()
    {
        var client = new LocalChatClient(
            new FakeGenerator("<|tool_call>call:read_metrics{}<tool_call|>"), new GemmaFormat(false), LocalSampling.GemmaDefault);

        var response = await client.GetResponseAsync(Question, new ChatOptions { Tools = FakeTools.AsTools() });

        var call = Assert.IsType<FunctionCallContent>(Assert.Single(response.Messages.Single().Contents));
        Assert.Equal("read_metrics", call.Name);
        Assert.Equal("local-1", call.CallId);
        Assert.Equal(ChatFinishReason.ToolCalls, response.FinishReason);
    }

    [Fact]
    public async Task Plain_text_becomes_text_content()
    {
        var client = new LocalChatClient(new FakeGenerator("서울입니다."), new GemmaFormat(false), LocalSampling.GemmaDefault);

        var response = await client.GetResponseAsync(Question);

        Assert.Equal("서울입니다.", response.Text);
        Assert.Equal(ChatFinishReason.Stop, response.FinishReason);
        Assert.Null(response.AdditionalProperties);
    }

    [Fact]
    public async Task A_broken_call_sets_the_parse_failure_flag()
    {
        var client = new LocalChatClient(new FakeGenerator("<|tool_call>call:read_metrics{"), new GemmaFormat(false), LocalSampling.GemmaDefault);

        var response = await client.GetResponseAsync(Question);

        Assert.True(response.AdditionalProperties!.ContainsKey(ToolLoop.ParseFailedKey));
    }

    [Fact]
    public async Task The_seed_grammar_and_stop_texts_reach_the_generator()
    {
        var generator = new FakeGenerator("서울입니다.");
        var client = new LocalChatClient(generator, new FixedFormat(), LocalSampling.GemmaDefault);

        await client.GetResponseAsync(Question, new ChatOptions { Tools = FakeTools.AsTools(), Seed = 3 });

        var request = Assert.Single(generator.Requests);
        Assert.Equal(3u, request.Seed);
        Assert.NotNull(request.Grammar);
        Assert.Equal(new[] { "<turn|>" }, request.StopTexts);
        Assert.Single(client.Generations);
    }

    [Fact]
    public void Tokens_per_second_ignores_the_first_token()
    {
        var result = new GenerationResult("x", 100, 21, 0.5, 1.5, GenerationEnd.EndOfGeneration);

        Assert.Equal(20.0, result.TokensPerSecond, 3);
        Assert.False(result.Empty);
        Assert.True(new GenerationResult(" ", 100, 1, 0.5, 0.5, GenerationEnd.EndOfGeneration).Empty);
    }
}
