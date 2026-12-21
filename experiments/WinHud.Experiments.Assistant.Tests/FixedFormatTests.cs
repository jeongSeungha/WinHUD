using System.Text.Json;
using WinHud.Experiments.Assistant.Chat;
using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Tests;

public class FixedFormatTests
{
    private static AIFunctionDeclaration Tool(string name, string description, string schema)
    {
        using var document = JsonDocument.Parse(schema);
        return AIFunctionFactory.CreateDeclaration(name, description, document.RootElement.Clone());
    }

    private const string VolumeSchema = """{"type":"object","properties":{"percent":{"type":"integer"}},"required":["percent"]}""";

    private static readonly AIFunctionDeclaration Volume = Tool("set_volume", "음량을 정한다.", VolumeSchema);

    [Fact]
    public void The_system_turn_lists_the_instructions_and_tools()
    {
        var text = new FixedFormat().Render(
            new[] { new ChatMessage(ChatRole.System, "S"), new ChatMessage(ChatRole.User, "U") }, new[] { Volume });

        Assert.Equal(
            "<|turn>system\nS\n\n" + FixedFormat.Instructions + "\n- set_volume: 음량을 정한다. 인자: " + VolumeSchema
            + "<turn|>\n<|turn>user\nU<turn|>\n<|turn>model\n<|channel>thought\n<channel|>",
            text);
    }

    [Fact]
    public void Calls_and_results_are_rendered_as_lines_and_a_user_turn()
    {
        var messages = new[]
        {
            new ChatMessage(ChatRole.System, "S"),
            new ChatMessage(ChatRole.User, "U"),
            new ChatMessage(ChatRole.Assistant, new List<AIContent>
            {
                new FunctionCallContent("c1", "set_volume", new Dictionary<string, object?> { ["percent"] = 30L }),
            }),
            new ChatMessage(ChatRole.Tool, new List<AIContent>
            {
                new FunctionResultContent("c1", new Dictionary<string, object?> { ["ok"] = true, ["percent"] = 30L }),
            }),
        };

        var text = new FixedFormat().Render(messages, Array.Empty<AIFunctionDeclaration>());

        Assert.EndsWith(
            "<|turn>model\n<call>{\"name\":\"set_volume\",\"arguments\":{\"percent\":30}}</call><turn|>\n"
            + "<|turn>user\n<result name=\"set_volume\">{\"ok\":true,\"percent\":30}</result><turn|>\n"
            + "<|turn>model\n<|channel>thought\n<channel|>",
            text);
    }

    [Fact]
    public void Korean_is_not_escaped()
    {
        Assert.Equal(
            "<call>{\"name\":\"open_app\",\"arguments\":{\"name\":\"계산기\"}}</call>",
            FixedFormat.CallLine("open_app", new Dictionary<string, object?> { ["name"] = "계산기" }));
    }

    [Fact]
    public void Plain_text_is_an_answer()
    {
        var reply = new FixedFormat().Parse(" 서울입니다. ");

        Assert.False(reply.Failed);
        Assert.Equal("서울입니다.", reply.Text);
    }

    [Fact]
    public void Call_lines_are_parsed()
    {
        var reply = new FixedFormat().Parse(
            "<call>{\"name\":\"read_metrics\",\"arguments\":{}}</call>\n<call>{\"name\":\"set_volume\",\"arguments\":{\"percent\":20}}</call>");

        Assert.False(reply.Failed);
        Assert.Equal(new[] { "read_metrics", "set_volume" }, reply.Calls.Select(c => c.Name));
        Assert.Equal("20", ArgumentText.Of(reply.Calls[1].Arguments["percent"]));
    }

    [Theory]
    [InlineData("<call>{\"name\":\"x\",\"arguments\":{}</call>")]
    [InlineData("<call>{\"name\":\"x\"}</call>")]
    [InlineData("<call>{\"name\":\"x\",\"arguments\":{}}</call>\n그리고 글")]
    public void Broken_call_lines_are_a_parse_failure(string generated)
    {
        Assert.True(new FixedFormat().Parse(generated).Failed);
    }

    [Fact]
    public void The_grammar_lists_the_tool_names()
    {
        var format = new FixedFormat();
        var grammar = format.Grammar(new[] { Volume, Tool("read_metrics", "읽는다.", """{"type":"object","properties":{}}""") })!;

        Assert.StartsWith("root ", grammar);
        Assert.Contains("name   ::= \"\\\"set_volume\\\"\" | \"\\\"read_metrics\\\"\"", grammar);
        Assert.DoesNotContain("{{NAMES}}", grammar);
        Assert.Null(format.Grammar(Array.Empty<AIFunctionDeclaration>()));
    }
}
