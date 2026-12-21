using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Chat;

/// <summary>정해 둔 응답을 차례로 내는 가짜 모델. 받은 대화와 설정을 기록한다.</summary>
internal sealed class ScriptedChatClient : IChatClient
{
    private readonly Queue<ChatResponse> _responses;

    public ScriptedChatClient(params ChatResponse[] responses) => _responses = new Queue<ChatResponse>(responses);

    /// <summary>요청마다 받은 대화의 복사본. 대화 순서가 같은 목록을 이어 붙이므로 복사해 둔다.</summary>
    public List<IReadOnlyList<ChatMessage>> Received { get; } = new();

    public List<ChatOptions?> ReceivedOptions { get; } = new();

    public static ChatResponse Calls(params FunctionCallContent[] calls) =>
        new(new ChatMessage(ChatRole.Assistant, calls.Cast<AIContent>().ToList()));

    public static ChatResponse Text(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Received.Add(messages.ToList());
        ReceivedOptions.Add(options);
        if (_responses.Count == 0)
        {
            throw new InvalidOperationException("no scripted response left");
        }

        return Task.FromResult(_responses.Dequeue());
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
