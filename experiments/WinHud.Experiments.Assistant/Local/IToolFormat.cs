using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Local;

/// <summary>모델이 답에서 부른 도구 하나.</summary>
internal sealed record ParsedCall(string Name, IReadOnlyDictionary<string, object?> Arguments);

/// <summary>모델의 글을 해석한 결과. Failed면 도구 호출을 해석하지 못한 것이다.</summary>
internal sealed record ParsedReply(string Text, IReadOnlyList<ParsedCall> Calls, bool Failed);

/// <summary>
/// 로컬 모델에 대화와 도구를 글로 넣고, 나온 글에서 도구 호출을 꺼내는 방식.
/// 실험 2가 두 방식(GemmaFormat, FixedFormat)을 비교한다.
/// </summary>
internal interface IToolFormat
{
    string Name { get; }

    /// <summary>이 글이 나오면 생성을 멈춘다.</summary>
    IReadOnlyList<string> StopTexts { get; }

    string Render(IReadOnlyList<ChatMessage> messages, IReadOnlyList<AIFunctionDeclaration> tools);

    /// <summary>출력을 묶는 GBNF 문법. 묶지 않으면 null.</summary>
    string? Grammar(IReadOnlyList<AIFunctionDeclaration> tools);

    ParsedReply Parse(string generated);
}
