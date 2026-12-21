using WinHud.Experiments.Assistant.Cloud;
using WinHud.Experiments.Assistant.Probes;

namespace WinHud.Experiments.Assistant.Tests;

public class CloudTests
{
    [Theory]
    [InlineData("claude", "claude-opus-5-5")]
    [InlineData("openai", "model-name")]
    [InlineData("gemini", "model-name")]
    public void Each_provider_gives_a_chat_client_without_network(string provider, string model)
    {
        using var client = CloudClients.Create(provider, "not-a-real-key", model);

        Assert.NotNull(client);
    }

    [Fact]
    public void Unknown_providers_and_default_models()
    {
        Assert.Throws<ArgumentException>(() => CloudClients.Create("other", "k", "m"));
        Assert.Equal("claude-opus-5-5", CloudClients.DefaultModel("claude"));
        Assert.Null(CloudClients.DefaultModel("openai"));
        Assert.Null(CloudClients.DefaultModel("gemini"));
    }

    [Fact]
    public async Task Without_a_key_or_with_a_bad_provider_cloud_is_a_usage_error()
    {
        var store = new KeyStore(Path.Combine(Path.GetTempPath(), "winhud-nokeys-" + Guid.NewGuid().ToString("N"), "keys.dat"));

        Assert.Equal(Commands.UsageError, await CloudCommand.RunAsync(new[] { "--provider", "claude" }, store));
        Assert.Equal(Commands.UsageError, await CloudCommand.RunAsync(new[] { "--provider", "other" }, store));
        Assert.Equal(Commands.UsageError, await CloudCommand.RunAsync(new[] { "--provider", "openai" }, store));
    }
}
