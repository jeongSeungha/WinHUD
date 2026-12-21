using System.Text.Json;
using WinHud.Experiments.Assistant.Chat;

namespace WinHud.Experiments.Assistant.Tests;

public class ArgumentTextTests
{
    [Theory]
    [InlineData("\"계산기\"", "계산기")]
    [InlineData("30", "30")]
    [InlineData("30.0", "30")]
    [InlineData("18.4", "18.4")]
    [InlineData("true", "true")]
    public void Json_values_become_plain_text(string json, string expected)
    {
        using var document = JsonDocument.Parse(json);

        Assert.Equal(expected, ArgumentText.Of(document.RootElement.Clone()));
    }

    [Fact]
    public void Clr_values_become_plain_text()
    {
        Assert.Equal("30", ArgumentText.Of(30L));
        Assert.Equal("30", ArgumentText.Of(30.0));
        Assert.Equal("18.4", ArgumentText.Of(18.4));
        Assert.Equal("false", ArgumentText.Of(false));
        Assert.Equal("메모장", ArgumentText.Of("메모장"));
        Assert.Equal("", ArgumentText.Of(null));
    }
}
