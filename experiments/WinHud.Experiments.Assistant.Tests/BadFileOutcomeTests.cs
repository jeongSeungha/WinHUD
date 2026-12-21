using WinHud.Experiments.Assistant.Probes;

namespace WinHud.Experiments.Assistant.Tests;

public class BadFileOutcomeTests
{
    [Fact]
    public void A_caught_exception_is_a_managed_error()
    {
        Assert.Equal("managedError LoadWeightsFailedException", BadFileOutcome.Describe(0, "outcome: managed LoadWeightsFailedException\n"));
    }

    [Fact]
    public void Other_outcomes()
    {
        Assert.Equal("loaded", BadFileOutcome.Describe(5, "outcome: loaded\n"));
        Assert.Equal("processDied 0xC0000005", BadFileOutcome.Describe(-1073741819, ""));
        Assert.Equal("timeout", BadFileOutcome.Describe(BadFileOutcome.TimedOut, ""));
    }
}
