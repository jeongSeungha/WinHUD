using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Local;

/// <summary>
/// Gemma 4가 학습한 도구 호출 표기. 모델 저장소의 chat_template.jinja(2026-07-09판)에서
/// 이 실험이 쓰는 모양만 옮겼다. 도구 인자의 타입은 문자열(열거 포함), 정수, 실수, 참거짓만 다룬다.
/// </summary>
internal sealed class GemmaFormat : IToolFormat
{
    /// <summary>문자열을 감싸는 표지.</summary>
    internal const string Quote = "<|\"|>";

    private const string CallOpen = "<|tool_call>";
    private const string CallClose = "<tool_call|>";
    private const string ChannelOpen = "<|channel>";
    private const string ChannelClose = "<channel|>";

    private readonly bool _thinking;

    public GemmaFormat(bool thinking) => _thinking = thinking;

    public string Name => _thinking ? "native-thinking" : "native";

    public IReadOnlyList<string> StopTexts { get; } = new[] { "<|tool_response>", "<turn|>" };

    public string? Grammar(IReadOnlyList<AIFunctionDeclaration> tools) => null;

    public string Render(IReadOnlyList<ChatMessage> messages, IReadOnlyList<AIFunctionDeclaration> tools)
    {
        var text = new StringBuilder("<|turn>system\n");
        if (_thinking)
        {
            text.Append("<|think|>\n");
        }

        var start = 0;
        if (messages.Count > 0 && messages[0].Role == ChatRole.System)
        {
            text.Append(messages[0].Text.Trim());
            start = 1;
        }

        foreach (var tool in tools)
        {
            text.Append("<|tool>").Append(Declaration(tool)).Append("<tool|>");
        }

        text.Append("<turn|>\n");

        string? lastType = null;
        ChatRole? previousRole = null;
        for (var i = start; i < messages.Count; i++)
        {
            var message = messages[i];
            if (message.Role == ChatRole.Tool)
            {
                continue;
            }

            lastType = null;
            var model = message.Role == ChatRole.Assistant;
            if (!(model && previousRole == ChatRole.Assistant))
            {
                text.Append("<|turn>").Append(model ? "model" : "user").Append('\n');
            }

            var calls = message.Contents.OfType<FunctionCallContent>().ToList();
            foreach (var call in calls)
            {
                text.Append(CallText(call.Name, call.Arguments));
                lastType = "tool_call";
            }

            var responded = false;
            if (calls.Count > 0)
            {
                var names = new Dictionary<string, string>();
                foreach (var call in calls)
                {
                    names.TryAdd(call.CallId, call.Name);
                }

                for (var k = i + 1; k < messages.Count && messages[k].Role == ChatRole.Tool; k++)
                {
                    foreach (var result in messages[k].Contents.OfType<FunctionResultContent>())
                    {
                        text.Append(ResponseText(names.GetValueOrDefault(result.CallId, "unknown"), result.Result));
                        responded = true;
                        lastType = "tool_response";
                    }
                }
            }

            var content = message.Text.Trim();
            text.Append(content);

            var nextRole = NextNonToolRole(messages, i);
            var continuesIntoNext = model && nextRole == ChatRole.Assistant && (calls.Count == 0 || responded);
            if (lastType == "tool_call" && !responded)
            {
                text.Append("<|tool_response>");
            }
            else if (!continuesIntoNext && !(responded && content.Length == 0 && nextRole is null))
            {
                text.Append("<turn|>\n");
            }

            previousRole = message.Role;
        }

        if (lastType is not "tool_response" and not "tool_call")
        {
            text.Append("<|turn>model\n");
            if (!_thinking)
            {
                text.Append("<|channel>thought\n<channel|>");
            }
        }
        else if (lastType == "tool_response" && _thinking)
        {
            text.Append("<|channel>thought\n");
        }

        return text.ToString();
    }

    public ParsedReply Parse(string generated)
    {
        if (!TryStripThinking(generated, out var text))
        {
            return Failed(generated);
        }

        var calls = new List<ParsedCall>();
        var rest = new StringBuilder();
        var index = 0;
        while (true)
        {
            var open = text.IndexOf(CallOpen, index, StringComparison.Ordinal);
            if (open < 0)
            {
                rest.Append(text, index, text.Length - index);
                break;
            }

            rest.Append(text, index, open - index);
            var close = text.IndexOf(CallClose, open, StringComparison.Ordinal);
            if (close < 0 || !TryParseCall(text[(open + CallOpen.Length)..close], out var call))
            {
                return Failed(generated);
            }

            calls.Add(call);
            index = close + CallClose.Length;
        }

        return new ParsedReply(rest.ToString().Trim(), calls, false);
    }

    /// <summary>값 하나를 Gemma 표기로. 템플릿의 format_argument와 같다.</summary>
    internal static string Argument(object? value, bool escapeKeys) => value switch
    {
        null => "null",
        string text => Quote + text + Quote,
        bool flag => flag ? "true" : "false",
        JsonElement element => JsonArgument(element, escapeKeys),
        IDictionary<string, object?> map => "{" + string.Join(",", Sorted(map.Keys).Select(key =>
            (escapeKeys ? Quote + key + Quote : key) + ":" + Argument(map[key], escapeKeys))) + "}",
        IEnumerable list => "[" + string.Join(",", list.Cast<object?>().Select(item => Argument(item, escapeKeys))) + "]",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    private static string JsonArgument(JsonElement element, bool escapeKeys) => element.ValueKind switch
    {
        JsonValueKind.Object => "{" + string.Join(",", element.EnumerateObject()
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => (escapeKeys ? Quote + p.Name + Quote : p.Name) + ":" + JsonArgument(p.Value, escapeKeys))) + "}",
        JsonValueKind.Array => "[" + string.Join(",", element.EnumerateArray().Select(item => JsonArgument(item, escapeKeys))) + "]",
        JsonValueKind.String => Quote + element.GetString() + Quote,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "null",
        _ => element.GetRawText(),
    };

    private static IEnumerable<string> Sorted(IEnumerable<string> keys) =>
        keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ThenBy(k => k, StringComparer.Ordinal);

    private static string CallText(string name, IDictionary<string, object?>? arguments)
    {
        var parts = arguments is null
            ? Enumerable.Empty<string>()
            : Sorted(arguments.Keys).Select(key => key + ":" + Argument(arguments[key], escapeKeys: false));
        return CallOpen + "call:" + name + "{" + string.Join(",", parts) + "}" + CallClose;
    }

    private static string ResponseText(string name, object? result)
    {
        var body = result switch
        {
            IDictionary<string, object?> map => string.Join(",", Sorted(map.Keys).Select(key => key + ":" + Argument(map[key], false))),
            JsonElement { ValueKind: JsonValueKind.Object } element => JsonArgument(element, false)[1..^1],
            _ => "value:" + Argument(result, false),
        };
        return "<|tool_response>response:" + name + "{" + body + "}<tool_response|>";
    }

    /// <summary>도구 선언. 템플릿의 format_function_declaration과 같다.</summary>
    private static string Declaration(AIFunctionDeclaration tool)
    {
        var text = new StringBuilder("declaration:").Append(tool.Name)
            .Append("{description:").Append(Quote).Append(tool.Description).Append(Quote);
        var schema = tool.JsonSchema;
        if (schema.ValueKind == JsonValueKind.Object && schema.EnumerateObject().Any())
        {
            text.Append(",parameters:{");
            if (schema.TryGetProperty("properties", out var properties)
                && properties.ValueKind == JsonValueKind.Object
                && properties.EnumerateObject().Any())
            {
                text.Append("properties:{").Append(Parameters(properties)).Append("},");
            }

            if (schema.TryGetProperty("required", out var required)
                && required.ValueKind == JsonValueKind.Array
                && required.GetArrayLength() > 0)
            {
                text.Append("required:[")
                    .Append(string.Join(",", required.EnumerateArray().Select(item => Quote + item.GetString() + Quote)))
                    .Append("],");
            }

            if (schema.TryGetProperty("type", out var type))
            {
                text.Append("type:").Append(Quote).Append(type.GetString()!.ToUpperInvariant()).Append(Quote).Append('}');
            }
        }

        return text.Append('}').ToString();
    }

    private static string Parameters(JsonElement properties)
    {
        var parts = new List<string>();
        foreach (var property in properties.EnumerateObject()
                     .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Name, StringComparer.Ordinal))
        {
            var value = property.Value;
            var type = value.TryGetProperty("type", out var t) ? t.GetString()!.ToUpperInvariant() : "";
            if (type is "ARRAY" or "OBJECT")
            {
                throw new NotSupportedException("이 실험은 배열과 객체 인자를 다루지 않는다: " + property.Name);
            }

            var part = new StringBuilder(property.Name).Append(":{");
            var comma = false;
            if (value.TryGetProperty("description", out var d) && d.GetString() is { Length: > 0 } description)
            {
                part.Append("description:").Append(Quote).Append(description).Append(Quote);
                comma = true;
            }

            if (type == "STRING" && value.TryGetProperty("enum", out var values) && values.GetArrayLength() > 0)
            {
                part.Append(comma ? "," : "").Append("enum:").Append(JsonArgument(values, escapeKeys: true));
                comma = true;
            }

            part.Append(comma ? "," : "").Append("type:").Append(Quote).Append(type).Append(Quote).Append('}');
            parts.Add(part.ToString());
        }

        return string.Join(",", parts);
    }

    private static ChatRole? NextNonToolRole(IReadOnlyList<ChatMessage> messages, int index)
    {
        for (var j = index + 1; j < messages.Count; j++)
        {
            if (messages[j].Role != ChatRole.Tool)
            {
                return messages[j].Role;
            }
        }

        return null;
    }

    private static bool TryParseCall(string inner, out ParsedCall call)
    {
        call = null!;
        if (!inner.StartsWith("call:", StringComparison.Ordinal))
        {
            return false;
        }

        var brace = inner.IndexOf('{');
        if (brace <= "call:".Length)
        {
            return false;
        }

        var name = inner["call:".Length..brace];
        if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            || !GemmaArguments.TryParseObject(inner[brace..], out var arguments))
        {
            return false;
        }

        call = new ParsedCall(name, arguments);
        return true;
    }

    private static bool TryStripThinking(string text, out string stripped)
    {
        var result = new StringBuilder();
        var index = 0;
        while (true)
        {
            var open = text.IndexOf(ChannelOpen, index, StringComparison.Ordinal);
            if (open < 0)
            {
                result.Append(text, index, text.Length - index);
                stripped = result.ToString();
                return true;
            }

            result.Append(text, index, open - index);
            var close = text.IndexOf(ChannelClose, open, StringComparison.Ordinal);
            if (close < 0)
            {
                stripped = "";
                return false;
            }

            index = close + ChannelClose.Length;
        }
    }

    private static ParsedReply Failed(string generated) => new(generated.Trim(), Array.Empty<ParsedCall>(), true);
}
