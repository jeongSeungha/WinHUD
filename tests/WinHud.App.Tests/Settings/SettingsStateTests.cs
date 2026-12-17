using WinHud.App.Settings;
using WinHud.Core.Settings;

namespace WinHud.App.Tests.Settings;

public class SettingsStateTests
{
    private const string Json = """
        { "overlay": { "edge": "left", "offsetY": 300 }, "sensor": { "labels": { "/fan/1": "앞 팬" }, "hidden": ["/fan/2"] } }
        """;

    private static SettingsState Running => SettingsState.AtStartup(SettingsLoader.Parse(Json));

    [Fact]
    public void At_startup_a_readable_file_is_used_without_a_warning()
    {
        var state = Running;

        Assert.Equal(OverlayEdge.Left, state.Settings.Overlay.Edge);
        Assert.Equal(300, state.Settings.Overlay.OffsetY);
        Assert.False(state.Unreadable);
    }

    [Fact]
    public void At_startup_an_unreadable_file_gives_defaults_and_a_warning()
    {
        var state = SettingsState.AtStartup(SettingsLoader.Parse("{ not json"));

        Assert.Equal(HudSettings.Default, state.Settings);
        Assert.True(state.Unreadable);
    }

    [Fact]
    public void Reading_the_same_content_again_changes_nothing()
    {
        var state = Running;

        // 내용은 같고 모양만 다른 저장.
        var again = state.Reloaded(SettingsLoader.Parse(Json.Replace(": ", ":\t") + "\n"));

        Assert.Equal(state, again);
    }

    [Fact]
    public void A_changed_file_replaces_the_settings()
    {
        var state = Running;

        var next = state.Reloaded(SettingsLoader.Parse(Json.Replace("300", "420")));

        Assert.NotEqual(state, next);
        Assert.Equal(420, next.Settings.Overlay.OffsetY);
        Assert.Equal(OverlayEdge.Left, next.Settings.Overlay.Edge);
        Assert.False(next.Unreadable);
    }

    [Fact]
    public void A_broken_file_keeps_the_running_settings_and_turns_the_warning_on()
    {
        var state = Running;

        var next = state.Reloaded(SettingsLoader.Parse(Json.TrimEnd().TrimEnd('}')));

        Assert.Equal(state.Settings, next.Settings);
        Assert.True(next.Unreadable);
        Assert.NotEqual(state, next);
    }

    [Fact]
    public void Fixing_the_file_turns_the_warning_off()
    {
        var broken = Running.Reloaded(SettingsLoader.Parse("{"));

        var next = broken.Reloaded(SettingsLoader.Parse(Json));

        Assert.Equal(Running, next);
    }

    [Fact]
    public void A_file_that_stays_broken_changes_nothing_more()
    {
        var broken = Running.Reloaded(SettingsLoader.Parse("{"));

        Assert.Equal(broken, broken.Reloaded(SettingsLoader.Parse("{ still broken")));
    }

    [Fact]
    public void A_deleted_file_means_default_settings()
    {
        using var folder = new TempFolder("settings");
        var state = Running;

        var next = state.Reloaded(SettingsLoader.LoadFile(folder.File("settings.json")));

        Assert.Equal(HudSettings.Default, next.Settings);
        Assert.False(next.Unreadable);
    }

    [Fact]
    public void One_wrong_item_falls_back_alone_and_is_not_a_broken_file()
    {
        var next = Running.Reloaded(SettingsLoader.Parse("""{ "overlay": { "edge": "left", "offsetY": "far" } }"""));

        Assert.Equal(OverlayEdge.Left, next.Settings.Overlay.Edge);
        Assert.Equal(HudSettings.Default.Overlay.OffsetY, next.Settings.Overlay.OffsetY);
        Assert.False(next.Unreadable);
    }
}
