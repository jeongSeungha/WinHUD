using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Tests;

public class StopTextTests
{
    [Fact]
    public void The_earliest_stop_text_wins()
    {
        Assert.Equal(3, StopText.Find("abc<turn|>x<|tool_response>", new[] { "<|tool_response>", "<turn|>" }));
    }

    [Fact]
    public void No_stop_text_returns_minus_one()
    {
        Assert.Equal(-1, StopText.Find("abc", new[] { "<turn|>" }));
    }
}
