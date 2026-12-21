using System.Text.Json;
using WinHud.Experiments.Assistant.Chat;
using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Tests;

public class GemmaFormatTests
{
    private static AIFunctionDeclaration Tool(string name, string description, string schema)
    {
        using var document = JsonDocument.Parse(schema);
        return AIFunctionFactory.CreateDeclaration(name, description, document.RootElement.Clone());
    }

    private static readonly AIFunctionDeclaration NoArgs = Tool("read_metrics", "수치를 읽는다.", """{"type":"object","properties":{}}""");

    private static readonly AIFunctionDeclaration Volume = Tool(
        "set_volume", "음량을 정한다.",
        """{"type":"object","properties":{"percent":{"type":"integer","description":"음량"}},"required":["percent"]}""");

    private static readonly AIFunctionDeclaration App = Tool(
        "open_app", "앱을 연다.",
        """{"type":"object","properties":{"name":{"type":"string","description":"앱","enum":["메모장","계산기"]}},"required":["name"]}""");

    private static ChatMessage System => new(ChatRole.System, "S");

    private static ChatMessage User(string text) => new(ChatRole.User, text);

    private static ChatMessage Calls(params FunctionCallContent[] calls) => new(ChatRole.Assistant, calls.Cast<AIContent>().ToList());

    private static ChatMessage Results(params FunctionResultContent[] results) => new(ChatRole.Tool, results.Cast<AIContent>().ToList());

    private static Dictionary<string, object?> Map(params (string Key, object? Value)[] items) => items.ToDictionary(i => i.Key, i => i.Value);

    [Fact]
    public void A_first_question_renders_system_tools_and_the_answer_slot()
    {
        var text = new GemmaFormat(thinking: false).Render(new[] { System, User("몇 도야?") }, new[] { NoArgs, Volume });

        Assert.Equal(
            "<|turn>system\nS"
            + "<|tool>declaration:read_metrics{description:<|\"|>수치를 읽는다.<|\"|>,parameters:{type:<|\"|>OBJECT<|\"|>}}<tool|>"
            + "<|tool>declaration:set_volume{description:<|\"|>음량을 정한다.<|\"|>,parameters:{properties:{percent:{description:<|\"|>음량<|\"|>,type:<|\"|>INTEGER<|\"|>}},required:[<|\"|>percent<|\"|>],type:<|\"|>OBJECT<|\"|>}}<tool|>"
            + "<turn|>\n<|turn>user\n몇 도야?<turn|>\n<|turn>model\n<|channel>thought\n<channel|>",
            text);
    }

    [Fact]
    public void A_string_enum_is_rendered_before_the_type()
    {
        var text = new GemmaFormat(false).Render(new[] { System, User("열어 줘") }, new[] { App });

        Assert.Contains(
            "properties:{name:{description:<|\"|>앱<|\"|>,enum:[<|\"|>메모장<|\"|>,<|\"|>계산기<|\"|>],type:<|\"|>STRING<|\"|>}}",
            text);
    }

    [Fact]
    public void A_tool_result_stays_in_the_open_model_turn()
    {
        var messages = new[]
        {
            System,
            User("볼륨 30"),
            Calls(new FunctionCallContent("c1", "set_volume", Map(("percent", 30L)))),
            Results(new FunctionResultContent("c1", Map(("ok", true), ("percent", 30L)))),
        };

        var text = new GemmaFormat(false).Render(messages, Array.Empty<AIFunctionDeclaration>());

        Assert.Equal(
            "<|turn>system\nS<turn|>\n<|turn>user\n볼륨 30<turn|>\n<|turn>model\n"
            + "<|tool_call>call:set_volume{percent:30}<tool_call|>"
            + "<|tool_response>response:set_volume{ok:true,percent:30}<tool_response|>",
            text);
    }

    [Fact]
    public void A_second_round_continues_the_same_model_turn()
    {
        var messages = new[]
        {
            System,
            User("U"),
            Calls(new FunctionCallContent("c1", "read_metrics")),
            Results(new FunctionResultContent("c1", Map(("cpu_percent", 37)))),
            Calls(new FunctionCallContent("c2", "read_media")),
            Results(new FunctionResultContent("c2", Map(("title", "X")))),
        };

        var text = new GemmaFormat(false).Render(messages, Array.Empty<AIFunctionDeclaration>());

        Assert.EndsWith(
            "<|turn>user\nU<turn|>\n<|turn>model\n"
            + "<|tool_call>call:read_metrics{}<tool_call|><|tool_response>response:read_metrics{cpu_percent:37}<tool_response|>"
            + "<|tool_call>call:read_media{}<tool_call|><|tool_response>response:read_media{title:<|\"|>X<|\"|>}<tool_response|>",
            text);
        Assert.Equal(1, text.Split("<|turn>model").Length - 1);
    }

    [Fact]
    public void Nested_results_use_bare_keys_and_sorted_order()
    {
        var messages = new[]
        {
            System,
            User("U"),
            Calls(new FunctionCallContent("c1", "list_processes")),
            Results(new FunctionResultContent("c1", Map(("top_by_cpu", new List<object?> { Map(("name", "A"), ("cpu_percent", 41.5)) })))),
        };

        var text = new GemmaFormat(false).Render(messages, Array.Empty<AIFunctionDeclaration>());

        Assert.Contains("response:list_processes{top_by_cpu:[{cpu_percent:41.5,name:<|\"|>A<|\"|>}]}", text);
    }

    [Fact]
    public void A_finished_exchange_closes_its_turn()
    {
        var messages = new[] { System, User("U1"), new ChatMessage(ChatRole.Assistant, "답1"), User("U2") };

        var text = new GemmaFormat(false).Render(messages, Array.Empty<AIFunctionDeclaration>());

        Assert.Equal(
            "<|turn>system\nS<turn|>\n<|turn>user\nU1<turn|>\n<|turn>model\n답1<turn|>\n<|turn>user\nU2<turn|>\n<|turn>model\n<|channel>thought\n<channel|>",
            text);
    }

    [Fact]
    public void Thinking_adds_the_think_token_and_leaves_the_channel_to_the_model()
    {
        var format = new GemmaFormat(thinking: true);

        Assert.Equal(
            "<|turn>system\n<|think|>\nS<turn|>\n<|turn>user\nU<turn|>\n<|turn>model\n",
            format.Render(new[] { System, User("U") }, Array.Empty<AIFunctionDeclaration>()));

        var afterTool = format.Render(
            new[]
            {
                System,
                User("U"),
                Calls(new FunctionCallContent("c1", "read_metrics")),
                Results(new FunctionResultContent("c1", Map(("cpu_percent", 37)))),
            },
            Array.Empty<AIFunctionDeclaration>());
        Assert.EndsWith("<tool_response|><|channel>thought\n", afterTool);
    }

    [Fact]
    public void Plain_text_is_an_answer()
    {
        var reply = new GemmaFormat(false).Parse("서울입니다.");

        Assert.False(reply.Failed);
        Assert.Equal("서울입니다.", reply.Text);
        Assert.Empty(reply.Calls);
    }

    [Fact]
    public void Calls_are_parsed_with_their_arguments()
    {
        var reply = new GemmaFormat(false).Parse(
            "<|tool_call>call:open_app{name:<|\"|>계산기<|\"|>}<tool_call|><|tool_call>call:set_volume{percent:30}<tool_call|>");

        Assert.False(reply.Failed);
        Assert.Equal(2, reply.Calls.Count);
        Assert.Equal("계산기", reply.Calls[0].Arguments["name"]);
        Assert.Equal("30", ArgumentText.Of(reply.Calls[1].Arguments["percent"]));
        Assert.Equal("", reply.Text);
    }

    [Fact]
    public void Json_style_strings_are_accepted()
    {
        var reply = new GemmaFormat(false).Parse("<|tool_call>call:open_app{name:\"계산기\"}<tool_call|>");

        Assert.Equal("계산기", Assert.Single(reply.Calls).Arguments["name"]);
    }

    [Fact]
    public void Thinking_is_removed_from_the_answer()
    {
        var reply = new GemmaFormat(true).Parse("<|channel>thought\n생각<channel|>답입니다.");

        Assert.Equal("답입니다.", reply.Text);
    }

    [Theory]
    [InlineData("<|tool_call>call:read_metrics{")]
    [InlineData("<|tool_call>call:open app{}<tool_call|>")]
    [InlineData("<|tool_call>read_metrics{}<tool_call|>")]
    [InlineData("<|channel>thought\n끝나지 않은 생각")]
    public void Broken_output_is_a_parse_failure(string generated)
    {
        Assert.True(new GemmaFormat(false).Parse(generated).Failed);
    }

    [Fact]
    public void There_is_no_grammar_and_generation_stops_at_the_tool_response_marker()
    {
        var format = new GemmaFormat(false);

        Assert.Null(format.Grammar(new[] { NoArgs }));
        Assert.Contains("<|tool_response>", format.StopTexts);
    }
}
