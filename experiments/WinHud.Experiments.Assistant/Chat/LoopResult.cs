using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Chat;

internal enum LoopEnd
{
    /// <summary>도구 요청 없이 답이 나왔다.</summary>
    Answered,

    /// <summary>도구를 오가는 횟수가 상한에 닿았다.</summary>
    RoundLimit,

    /// <summary>로컬 모델의 답에서 도구 호출을 해석하지 못했다.</summary>
    ParseFailed,
}

/// <summary>실제로 부른 도구와 인자.</summary>
internal sealed record ToolRun(string Name, IReadOnlyDictionary<string, object?> Arguments);

/// <summary>
/// 대화 순서 한 번의 결과. MostCallsInOneResponse는 한 응답에 한꺼번에 온 호출의 최댓값,
/// FilledIds는 식별자가 비어 와서 대화 순서가 붙인 호출의 수다.
/// </summary>
internal sealed record LoopResult(
    IReadOnlyList<ToolRun> Calls,
    string Answer,
    int Rounds,
    LoopEnd End,
    int MostCallsInOneResponse,
    int FilledIds,
    IReadOnlyList<ChatMessage> Messages);
