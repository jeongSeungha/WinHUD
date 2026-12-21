using System.Text.Json;
using WinHud.Experiments.Assistant.Chat;

namespace WinHud.Experiments.Assistant.Tests;

public class FakeToolsTests
{
    [Fact]
    public void There_are_seven_tools_with_unique_names()
    {
        Assert.Equal(7, FakeTools.All.Count);
        Assert.Equal(7, FakeTools.All.Select(tool => tool.Name).Distinct().Count());
    }

    [Fact]
    public void Every_schema_is_an_object_schema()
    {
        Assert.All(FakeTools.All, tool =>
        {
            Assert.Equal(JsonValueKind.Object, tool.JsonSchema.ValueKind);
            Assert.Equal("object", tool.JsonSchema.GetProperty("type").GetString());
        });
    }

    [Fact]
    public void Set_volume_echoes_the_percent()
    {
        var result = (IDictionary<string, object?>)FakeTools.Run(
            FakeTools.SetVolume, new Dictionary<string, object?> { ["percent"] = 30L }, FakePc.Normal);

        Assert.Equal("30", ArgumentText.Of(result["percent"]));
        Assert.Equal(true, result["ok"]);
    }

    [Fact]
    public void The_agenda_uses_the_title_of_the_given_pc()
    {
        var result = (IDictionary<string, object?>)FakeTools.Run(
            FakeTools.ReadAgenda, new Dictionary<string, object?>(), FakePc.Normal with { FirstEventTitle = "다른 제목" });

        var events = (IList<object?>)result["events"]!;
        Assert.Equal("다른 제목", ((IDictionary<string, object?>)events[0]!)["title"]);
    }

    [Fact]
    public void An_unknown_tool_returns_an_error_object()
    {
        var result = (IDictionary<string, object?>)FakeTools.Run("nope", new Dictionary<string, object?>(), FakePc.Normal);

        Assert.Equal("unknown tool", result["error"]);
    }
}
