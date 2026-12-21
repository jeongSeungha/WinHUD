namespace WinHud.Experiments.Assistant.Tests;

public class LocalCommandTests
{
    [Fact]
    public void A_missing_model_is_a_usage_error()
    {
        var missing = Path.Combine(Path.GetTempPath(), "winhud-no-model-" + Guid.NewGuid().ToString("N") + ".gguf");

        Assert.Equal(Commands.UsageError, Commands.Run(new[] { "local", "--model", missing }, TextWriter.Null));
        Assert.Equal(Commands.UsageError, Commands.Run(new[] { "korean", "--model", missing }, TextWriter.Null));
    }

    [Theory]
    [InlineData("8", 0)]
    [InlineData("7", 1)]
    [InlineData("11", 2)]
    [InlineData("x", 2)]
    public void Korean_with_a_count_records_the_verdict(string passed, int expected)
    {
        var path = Path.Combine(Path.GetTempPath(), "winhud-korean-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            Assert.Equal(expected, Commands.Run(new[] { "korean", "--passed", passed, "--out", path }, TextWriter.Null));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
