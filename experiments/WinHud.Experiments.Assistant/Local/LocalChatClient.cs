using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using WinHud.Experiments.Assistant.Chat;

namespace WinHud.Experiments.Assistant.Local;

/// <summary>
/// 로컬 모델을 IChatClient로 감싼다. LLamaSharp의 공통 인터페이스는 도구 목록을 읽지 않아서(문서 08 2절)
/// 도구를 프롬프트에 넣고 답에서 호출을 골라내는 일을 형식(IToolFormat)이 한다.
/// 호출을 해석하지 못하면 응답의 AdditionalProperties에 ToolLoop.ParseFailedKey를 넣는다.
/// </summary>
internal sealed class LocalChatClient : IChatClient
{
    private readonly ITextGenerator _generator;
    private readonly IToolFormat _format;
    private readonly LocalSampling _sampling;
    private int _nextCall = 1;

    public LocalChatClient(ITextGenerator generator, IToolFormat format, LocalSampling sampling)
    {
        _generator = generator;
        _format = format;
        _sampling = sampling;
    }

    /// <summary>이 클라이언트가 한 생성 전부. 시간과 빈 답을 세는 데 쓴다.</summary>
    public List<GenerationResult> Generations { get; } = new();

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var tools = options?.Tools?.OfType<AIFunctionDeclaration>().ToList() ?? new List<AIFunctionDeclaration>();
        var request = new GenerationRequest(
            _format.Render(messages.ToList(), tools),
            _sampling,
            (uint)(options?.Seed ?? 1),
            _format.Grammar(tools),
            _format.StopTexts);
        var result = _generator.Generate(request, cancellationToken);
        Generations.Add(result);

        var reply = _format.Parse(result.Text);
        var contents = new List<AIContent>();
        if (reply.Text.Length > 0)
        {
            contents.Add(new TextContent(reply.Text));
        }

        foreach (var call in reply.Calls)
        {
            contents.Add(new FunctionCallContent($"local-{_nextCall++}", call.Name, new Dictionary<string, object?>(call.Arguments)));
        }

        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, contents))
        {
            FinishReason = reply.Calls.Count > 0 ? ChatFinishReason.ToolCalls : ChatFinishReason.Stop,
        };
        if (reply.Failed)
        {
            response.AdditionalProperties = new AdditionalPropertiesDictionary { [ToolLoop.ParseFailedKey] = true };
        }

        return Task.FromResult(response);
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken);
        foreach (var message in response.Messages)
        {
            yield return new ChatResponseUpdate(message.Role, message.Contents);
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
    }
}
