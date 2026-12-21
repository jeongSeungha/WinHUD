using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Local;

/// <summary>
/// WinHUD가 정한 도구 호출 형식(문서 08 5절의 "정한 형식"). 모델을 바꿔도 같은 코드가 돈다.
/// 출력은 GBNF 문법으로 "&lt;call&gt; 줄들" 또는 "보통 글"만 나오게 묶는다.
/// </summary>
internal sealed class FixedFormat : IToolFormat
{
    public const string Instructions =
        "도구가 필요하면 답 대신 다음 모양의 줄만 쓴다. 도구 하나에 한 줄이다.\n"
        + "<call>{\"name\":\"도구 이름\",\"arguments\":{인자}}</call>\n"
        + "도구의 결과는 다음 차례에 <result name=\"도구 이름\">결과</result> 모양으로 온다. 결과를 받으면 그것으로 답한다.\n"
        + "도구가 필요 없으면 보통 글로 답한다. 쓸 수 있는 도구는 다음과 같다.";

    private const string GrammarTemplate = """
        root   ::= calls | answer
        calls  ::= call ( "\n" call )*
        call   ::= "<call>{\"name\":" name ",\"arguments\":" object "}</call>"
        name   ::= {{NAMES}}
        answer ::= [^<] [^\x00]*
        value  ::= object | array | string | number | "true" | "false" | "null"
        object ::= "{" ws ( string ws ":" ws value ws ( "," ws string ws ":" ws value ws )* )? "}"
        array  ::= "[" ws ( value ws ( "," ws value ws )* )? "]"
        string ::= "\"" ( [^"\\\x7F\x00-\x1F] | "\\" ( ["\\/bfnrt] | "u" [0-9a-fA-F] [0-9a-fA-F] [0-9a-fA-F] [0-9a-fA-F] ) )* "\""
        number ::= "-"? ( "0" | [1-9] [0-9]* ) ( "." [0-9]+ )? ( [eE] [-+]? [0-9]+ )?
        ws     ::= [ \t\n]*
        """;

    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string Name => "fixed";

    public IReadOnlyList<string> StopTexts { get; } = new[] { "<turn|>" };

    public string Render(IReadOnlyList<ChatMessage> messages, IReadOnlyList<AIFunctionDeclaration> tools)
    {
        var text = new StringBuilder("<|turn>system\n");
        var start = 0;
        if (messages.Count > 0 && messages[0].Role == ChatRole.System)
        {
            text.Append(messages[0].Text.Trim());
            start = 1;
        }

        if (tools.Count > 0)
        {
            text.Append("\n\n").Append(Instructions);
            foreach (var tool in tools)
            {
                text.Append("\n- ").Append(tool.Name).Append(": ").Append(tool.Description)
                    .Append(" 인자: ").Append(tool.JsonSchema.GetRawText());
            }
        }

        text.Append("<turn|>\n");

        var names = new Dictionary<string, string>();
        for (var i = start; i < messages.Count; i++)
        {
            var message = messages[i];
            if (message.Role == ChatRole.Tool)
            {
                var results = message.Contents.OfType<FunctionResultContent>().Select(result =>
                    $"<result name=\"{names.GetValueOrDefault(result.CallId, "unknown")}\">{JsonSerializer.Serialize(result.Result, Json)}</result>");
                text.Append("<|turn>user\n").Append(string.Join("\n", results)).Append("<turn|>\n");
            }
            else if (message.Role == ChatRole.Assistant)
            {
                var calls = message.Contents.OfType<FunctionCallContent>().ToList();
                foreach (var call in calls)
                {
                    names[call.CallId] = call.Name;
                }

                var body = calls.Count > 0
                    ? string.Join("\n", calls.Select(call => CallLine(call.Name, call.Arguments)))
                    : message.Text.Trim();
                text.Append("<|turn>model\n").Append(body).Append("<turn|>\n");
            }
            else
            {
                text.Append("<|turn>user\n").Append(message.Text.Trim()).Append("<turn|>\n");
            }
        }

        return text.Append("<|turn>model\n<|channel>thought\n<channel|>").ToString();
    }

    public string? Grammar(IReadOnlyList<AIFunctionDeclaration> tools) =>
        tools.Count == 0
            ? null
            : GrammarTemplate.Replace("{{NAMES}}", string.Join(" | ", tools.Select(tool => "\"\\\"" + tool.Name + "\\\"\"")));

    public ParsedReply Parse(string generated)
    {
        var text = generated.Trim();
        if (!text.StartsWith("<call>", StringComparison.Ordinal))
        {
            return new ParsedReply(text, Array.Empty<ParsedCall>(), false);
        }

        var calls = new List<ParsedCall>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (!line.StartsWith("<call>", StringComparison.Ordinal) || !line.EndsWith("</call>", StringComparison.Ordinal))
            {
                return Failed(text);
            }

            try
            {
                using var document = JsonDocument.Parse(line["<call>".Length..^"</call>".Length]);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String
                    || !root.TryGetProperty("arguments", out var arguments) || arguments.ValueKind != JsonValueKind.Object)
                {
                    return Failed(text);
                }

                calls.Add(new ParsedCall(
                    name.GetString()!,
                    arguments.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone())));
            }
            catch (JsonException)
            {
                return Failed(text);
            }
        }

        return new ParsedReply("", calls, false);
    }

    internal static string CallLine(string name, IDictionary<string, object?>? arguments) =>
        "<call>" + JsonSerializer.Serialize(new CallJson(name, arguments ?? new Dictionary<string, object?>()), Json) + "</call>";

    private static ParsedReply Failed(string text) => new(text, Array.Empty<ParsedCall>(), true);

    private sealed record CallJson(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("arguments")] IDictionary<string, object?> Arguments);
}
