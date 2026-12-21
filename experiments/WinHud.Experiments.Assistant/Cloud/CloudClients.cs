using Anthropic;
using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Cloud;

/// <summary>
/// 세 클라우드의 공식 패키지가 주는 IChatClient. 모두 키를 직접 넘긴다(환경 변수를 쓰지 않는다).
/// Claude의 서버 쪽 대체 모델은 켜지 않는다. 설계 07의 "스스로 바꾸지 않는다"와 맞출지는 계획 10에서 정한다.
/// </summary>
internal static class CloudClients
{
    public static string? DefaultModel(string provider) => provider == "claude" ? "claude-opus-5-5" : null;

    public static IChatClient Create(string provider, string key, string model) => provider switch
    {
        "claude" => new AnthropicClient { ApiKey = key }.AsIChatClient(model),
        "openai" => new OpenAI.Chat.ChatClient(model, key).AsIChatClient(),
        "gemini" => new Google.GenAI.Client(apiKey: key).AsIChatClient(model),
        _ => throw new ArgumentException("unknown provider: " + provider, nameof(provider)),
    };
}
