using WinHud.Experiments.Assistant.Chat;

namespace WinHud.Experiments.Assistant.Tests;

public class ToolLoopTests
{
    private static readonly ChatOptions Options = new() { Tools = FakeTools.AsTools() };

    private static object? Echo(string name, IReadOnlyDictionary<string, object?> arguments) => "result of " + name;

    [Fact]
    public async Task A_call_is_run_and_its_result_is_sent_back()
    {
        var client = new ScriptedChatClient(
            ScriptedChatClient.Calls(new FunctionCallContent("c1", FakeTools.ReadMetrics)),
            ScriptedChatClient.Text("71도입니다."));

        var result = await ToolLoop.RunAsync(client, "system", "질문", Options, Echo);

        Assert.Equal(LoopEnd.Answered, result.End);
        Assert.Equal(2, result.Rounds);
        Assert.Equal("71도입니다.", result.Answer);
        Assert.Equal(FakeTools.ReadMetrics, Assert.Single(result.Calls).Name);
        var last = client.Received[1].Last();
        Assert.Equal(ChatRole.Tool, last.Role);
        var sent = Assert.IsType<FunctionResultContent>(Assert.Single(last.Contents));
        Assert.Equal("c1", sent.CallId);
        Assert.Equal("result of read_metrics", sent.Result);
    }

    [Fact]
    public async Task Several_calls_in_one_response_are_answered_together()
    {
        var client = new ScriptedChatClient(
            ScriptedChatClient.Calls(
                new FunctionCallContent("c1", FakeTools.ReadMetrics),
                new FunctionCallContent("c2", FakeTools.ReadMedia)),
            ScriptedChatClient.Text("둘 다 확인했습니다."));

        var result = await ToolLoop.RunAsync(client, "system", "질문", Options, Echo);

        Assert.Equal(2, result.MostCallsInOneResponse);
        Assert.Equal(2, client.Received[1].Last().Contents.Count);
    }

    [Fact]
    public async Task An_empty_call_id_is_filled_in_history_and_result()
    {
        var client = new ScriptedChatClient(
            ScriptedChatClient.Calls(new FunctionCallContent("", FakeTools.ReadMetrics)),
            ScriptedChatClient.Text("71도입니다."));

        var result = await ToolLoop.RunAsync(client, "system", "질문", Options, Echo);

        Assert.Equal(1, result.FilledIds);
        var call = result.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Single();
        var sent = result.Messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single();
        Assert.Equal("winhud-1", call.CallId);
        Assert.Equal("winhud-1", sent.CallId);
    }

    [Fact]
    public async Task The_round_limit_stops_the_loop()
    {
        var client = new ScriptedChatClient(
            ScriptedChatClient.Calls(new FunctionCallContent("c1", FakeTools.ReadMetrics)),
            ScriptedChatClient.Calls(new FunctionCallContent("c2", FakeTools.ReadMetrics)));

        var result = await ToolLoop.RunAsync(client, "system", "질문", Options, Echo, maxRounds: 2);

        Assert.Equal(LoopEnd.RoundLimit, result.End);
        Assert.Equal(2, result.Calls.Count);
    }

    [Fact]
    public async Task A_parse_failure_flag_ends_the_loop()
    {
        var broken = ScriptedChatClient.Text("<|tool_call>call:read_metrics{");
        broken.AdditionalProperties = new AdditionalPropertiesDictionary { [ToolLoop.ParseFailedKey] = true };
        var client = new ScriptedChatClient(broken);

        var result = await ToolLoop.RunAsync(client, "system", "질문", Options, Echo);

        Assert.Equal(LoopEnd.ParseFailed, result.End);
        Assert.Equal(1, result.Rounds);
    }

    [Fact]
    public async Task The_whole_response_is_kept_in_history()
    {
        var reasoning = new TextReasoningContent("");
        var response = new ChatResponse(new ChatMessage(
            ChatRole.Assistant,
            new List<AIContent> { reasoning, new FunctionCallContent("c1", FakeTools.ReadMetrics) }));
        var client = new ScriptedChatClient(response, ScriptedChatClient.Text("71도입니다."));

        var result = await ToolLoop.RunAsync(client, "system", "질문", Options, Echo);

        Assert.Contains(result.Messages.SelectMany(m => m.Contents), content => ReferenceEquals(content, reasoning));
    }

    [Fact]
    public async Task A_denied_result_is_passed_to_the_model()
    {
        var client = new ScriptedChatClient(
            ScriptedChatClient.Calls(new FunctionCallContent("c1", FakeTools.SetVolume)),
            ScriptedChatClient.Text("바꾸지 않았습니다."));

        await ToolLoop.RunAsync(client, "system", "질문", Options, (_, _) => "사용자가 거부함");

        var sent = Assert.IsType<FunctionResultContent>(Assert.Single(client.Received[1].Last().Contents));
        Assert.Equal("사용자가 거부함", sent.Result);
    }

    [Fact]
    public async Task The_same_options_are_sent_every_round()
    {
        var client = new ScriptedChatClient(
            ScriptedChatClient.Calls(new FunctionCallContent("c1", FakeTools.ReadMetrics)),
            ScriptedChatClient.Text("71도입니다."));

        await ToolLoop.RunAsync(client, "system", "질문", Options, Echo);

        Assert.All(client.ReceivedOptions, options => Assert.Same(Options, options));
    }

    [Fact]
    public void The_loop_command_passes_with_the_scripted_model()
    {
        var path = Path.Combine(Path.GetTempPath(), "winhud-loop-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            Assert.Equal(Commands.Ok, Commands.Run(new[] { "loop", "--out", path }, TextWriter.Null));
            var text = File.ReadAllText(path);
            Assert.Contains("filledCallIds: 1\n", text);
            Assert.EndsWith("verdict: PASS\n", text);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
