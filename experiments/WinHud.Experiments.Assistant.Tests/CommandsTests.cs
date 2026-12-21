namespace WinHud.Experiments.Assistant.Tests;

public class CommandsTests
{
    [Fact]
    public void No_arguments_prints_usage_and_reports_a_usage_error()
    {
        var output = new StringWriter();

        var code = Commands.Run(Array.Empty<string>(), output);

        Assert.Equal(Commands.UsageError, code);
        Assert.StartsWith("usage: WinHud.Experiments.Assistant", output.ToString());
    }

    [Fact]
    public void Unknown_command_prints_usage_and_reports_a_usage_error()
    {
        var output = new StringWriter();

        var code = Commands.Run(new[] { "nope" }, output);

        Assert.Equal(Commands.UsageError, code);
        Assert.StartsWith("usage: WinHud.Experiments.Assistant", output.ToString());
    }
}
