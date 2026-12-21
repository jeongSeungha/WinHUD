using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Chat;

/// <summary>
/// 공급자를 모르는 대화 순서(설계 07 3절의 다섯 단계). IChatClient만 알고, 도구는 직접 실행한다.
/// 라이브러리의 자동 실행(UseFunctionInvocation)을 쓰지 않는 것은 본 구현이 실행 전에 허락을 물어야 하기 때문이다.
/// 모델의 응답은 통째로 기록에 둔다. Gemini는 응답에 딸려 오는 서명을 그대로 돌려받아야 한다.
/// 식별자가 빈 호출에는 대화 순서가 식별자를 붙이고, 기록 속의 호출도 그 식별자로 바꾼다.
/// </summary>
internal static class ToolLoop
{
    public const int MaxRounds = 4;

    /// <summary>LocalChatClient가 도구 호출을 해석하지 못했을 때 ChatResponse.AdditionalProperties에 넣는 키.</summary>
    public const string ParseFailedKey = "winhud.parseFailed";

    public static async Task<LoopResult> RunAsync(
        IChatClient client,
        string system,
        string question,
        ChatOptions options,
        Func<string, IReadOnlyDictionary<string, object?>, object?> runTool,
        int maxRounds = MaxRounds,
        CancellationToken cancellationToken = default)
    {
        var messages = new List<ChatMessage> { new(ChatRole.System, system), new(ChatRole.User, question) };
        var calls = new List<ToolRun>();
        var most = 0;
        var filled = 0;

        for (var round = 1; round <= maxRounds; round++)
        {
            var response = await client.GetResponseAsync(messages, options, cancellationToken);
            if (response.AdditionalProperties?.ContainsKey(ParseFailedKey) == true)
            {
                return new LoopResult(calls, response.Text, round, LoopEnd.ParseFailed, most, filled, messages);
            }

            var pending = new List<FunctionCallContent>();
            foreach (var message in response.Messages)
            {
                for (var i = 0; i < message.Contents.Count; i++)
                {
                    if (message.Contents[i] is not FunctionCallContent call)
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(call.CallId))
                    {
                        filled++;
                        call = new FunctionCallContent($"winhud-{filled}", call.Name, call.Arguments)
                        {
                            RawRepresentation = call.RawRepresentation,
                            AdditionalProperties = call.AdditionalProperties,
                        };
                        message.Contents[i] = call;
                    }

                    pending.Add(call);
                }
            }

            messages.AddMessages(response);
            most = Math.Max(most, pending.Count);
            if (pending.Count == 0)
            {
                return new LoopResult(calls, response.Text, round, LoopEnd.Answered, most, filled, messages);
            }

            var results = new List<AIContent>();
            foreach (var call in pending)
            {
                var arguments = call.Arguments is null
                    ? new Dictionary<string, object?>()
                    : new Dictionary<string, object?>(call.Arguments);
                calls.Add(new ToolRun(call.Name, arguments));
                results.Add(new FunctionResultContent(call.CallId, runTool(call.Name, arguments)));
            }

            messages.Add(new ChatMessage(ChatRole.Tool, results));
        }

        return new LoopResult(calls, "", maxRounds, LoopEnd.RoundLimit, most, filled, messages);
    }
}
