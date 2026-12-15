using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Settings;

public class SettingsLoaderTests
{
    [Fact]
    public void Defaults_match_the_design_document()
    {
        var expected = new HudSettings(
            new OverlaySettings(OverlayEdge.Right, 120, 0.6, true),
            new FullscreenSettings(0.75),
            "Ctrl+Alt+H",
            new ThresholdSettings(80, 95),
            null,
            "1.1.1.1",
            SensorDriver.PawnIo);

        Assert.Equal(expected, HudSettings.Default);
    }

    [Fact]
    public void Empty_object_gives_defaults_without_warnings()
    {
        var result = SettingsLoader.Parse("{}");

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
    }

    [Fact]
    public void Every_setting_can_be_overridden()
    {
        var result = SettingsLoader.Parse(
            """
            {
              // 주석과 마지막 쉼표를 허용한다
              "overlay": { "edge": "LEFT", "offsetY": 200, "opacity": 0.4, "hideOnFullscreenApp": false },
              "fullscreen": { "opacity": 0.9 },
              "hotkey": "Ctrl+Shift+J",
              "thresholds": { "warn": 70, "critical": 90 },
              "weather": { "latitude": 35.1796, "longitude": 129.0756 },
              "ping": { "host": "8.8.8.8" },
              "sensor": { "driver": "hawk" },
            }
            """);

        var expected = new HudSettings(
            new OverlaySettings(OverlayEdge.Left, 200, 0.4, false),
            new FullscreenSettings(0.9),
            "Ctrl+Shift+J",
            new ThresholdSettings(70, 90),
            new WeatherLocation(35.1796, 129.0756),
            "8.8.8.8",
            SensorDriver.Hawk);
        Assert.Equal(expected, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("42")]
    public void Unreadable_content_gives_defaults_and_flags_the_file(string json)
    {
        var result = SettingsLoader.Parse(json);

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.True(result.FileUnreadable);
    }

    [Theory]
    [InlineData("""{ "overlay": { "opacity": 1.5 } }""", "overlay.opacity")]
    [InlineData("""{ "overlay": { "opacity": "half" } }""", "overlay.opacity")]
    [InlineData("""{ "overlay": { "edge": "top" } }""", "overlay.edge")]
    [InlineData("""{ "overlay": { "offsetY": -1 } }""", "overlay.offsetY")]
    [InlineData("""{ "overlay": { "offsetY": 12.5 } }""", "overlay.offsetY")]
    [InlineData("""{ "overlay": { "hideOnFullscreenApp": "yes" } }""", "overlay.hideOnFullscreenApp")]
    [InlineData("""{ "overlay": 3 }""", "overlay")]
    [InlineData("""{ "fullscreen": { "opacity": -0.1 } }""", "fullscreen.opacity")]
    [InlineData("""{ "hotkey": "" }""", "hotkey")]
    [InlineData("""{ "hotkey": 7 }""", "hotkey")]
    [InlineData("""{ "thresholds": { "warn": 120 } }""", "thresholds.warn")]
    [InlineData("""{ "thresholds": { "warn": 90, "critical": 85 } }""", "thresholds")]
    [InlineData("""{ "thresholds": { "warn": 97 } }""", "thresholds")]
    [InlineData("""{ "weather": { "latitude": 37.5 } }""", "weather")]
    [InlineData("""{ "weather": { "latitude": 91, "longitude": 127 } }""", "weather")]
    [InlineData("""{ "weather": { "latitude": "37.5", "longitude": 127 } }""", "weather")]
    [InlineData("""{ "ping": { "host": "" } }""", "ping.host")]
    [InlineData("""{ "sensor": { "driver": "winring0" } }""", "sensor.driver")]
    public void Invalid_value_falls_back_to_its_default_and_is_reported(string json, string expectedKey)
    {
        var result = SettingsLoader.Parse(json);

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Equal(expectedKey, Assert.Single(result.InvalidKeys));
    }

    [Fact]
    public void One_invalid_value_does_not_discard_the_valid_ones()
    {
        var result = SettingsLoader.Parse("""{ "overlay": { "opacity": 9, "offsetY": 300 }, "ping": { "host": "9.9.9.9" } }""");

        Assert.Equal(0.6, result.Settings.Overlay.Opacity);
        Assert.Equal(300, result.Settings.Overlay.OffsetY);
        Assert.Equal("9.9.9.9", result.Settings.PingHost);
        Assert.Equal("overlay.opacity", Assert.Single(result.InvalidKeys));
    }

    [Fact]
    public void Missing_file_gives_defaults_without_flagging_it()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winhud-missing-{Guid.NewGuid():N}.json");

        var result = SettingsLoader.LoadFile(path);

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
    }

    [Fact]
    public void Existing_file_is_read_and_parsed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winhud-settings-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "ping": { "host": "9.9.9.9" } }""");
        try
        {
            var result = SettingsLoader.LoadFile(path);

            Assert.Equal("9.9.9.9", result.Settings.PingHost);
            Assert.False(result.FileUnreadable);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Example_file_in_the_repository_is_valid()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "settings.example.json");

        var result = SettingsLoader.LoadFile(path);

        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
        Assert.Equal(HudSettings.Default with { Weather = new WeatherLocation(37.5665, 126.978) }, result.Settings);
    }
}
