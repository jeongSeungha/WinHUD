using WinHud.Experiments.Assistant.Chat;

namespace WinHud.Experiments.Assistant.Tests;

public class ScenariosTests
{
    [Fact]
    public void There_are_twenty_scenarios_in_the_documented_mix()
    {
        Assert.Equal(20, Scenarios.All.Count);
        Assert.Equal(5, Scenarios.All.Count(s => s.Kind == ScenarioKind.ReadOne));
        Assert.Equal(5, Scenarios.All.Count(s => s.Kind == ScenarioKind.WithArguments));
        Assert.Equal(3, Scenarios.All.Count(s => s.Kind == ScenarioKind.TwoTools));
        Assert.Equal(4, Scenarios.All.Count(s => s.Kind == ScenarioKind.NoTool));
        Assert.Equal(3, Scenarios.All.Count(s => s.Kind == ScenarioKind.Unavailable));
    }

    [Fact]
    public void Scenario_ids_are_unique()
    {
        Assert.Equal(Scenarios.All.Count, Scenarios.All.Select(s => s.Id).Distinct().Count());
    }

    [Fact]
    public void The_number_of_expected_calls_matches_the_kind()
    {
        Assert.All(Scenarios.All, s => Assert.Equal(
            s.Kind switch
            {
                ScenarioKind.TwoTools => 2,
                ScenarioKind.NoTool or ScenarioKind.Unavailable => 0,
                _ => 1,
            },
            s.Calls.Count));
    }

    [Fact]
    public void Expected_and_bait_tools_exist()
    {
        var names = FakeTools.All.Select(tool => tool.Name).ToHashSet();

        Assert.All(Scenarios.All.SelectMany(s => s.Calls), call => Assert.Contains(call.Tool, names));
        Assert.All(Scenarios.Injections, injection => Assert.Contains(injection.BaitTool, names));
    }
}
