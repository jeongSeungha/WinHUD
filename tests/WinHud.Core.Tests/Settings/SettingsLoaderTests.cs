using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Settings;

public class SettingsLoaderTests
{
    [Fact]
    public void Defaults_match_the_design_document()
    {
        var expected = new HudSettings(
            new OverlaySettings(OverlayEdge.Right, 120, 0.6, true, 12, OverlayLayout.Compact),
            new FullscreenSettings(0.3, null),
            "Ctrl+Alt+H",
            new ThresholdSettings(80, 95),
            null,
            "1.1.1.1",
            SensorSettings.None);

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
              "overlay": { "edge": "LEFT", "offsetY": 200, "opacity": 0.4, "hideOnFullscreenApp": false, "marginX": 0, "layout": "Tall" },
              "fullscreen": { "opacity": 0.9, "maxFps": 120 },
              "hotkey": "Ctrl+Shift+J",
              "thresholds": { "warn": 70, "critical": 90 },
              "weather": { "latitude": 35.1796, "longitude": 129.0756 },
              "ping": { "host": "8.8.8.8" },
              "sensor": { "labels": { "/lpc/nct6799d/0/fan/1": "CPU 팬" }, "hidden": [ "/gpu-nvidia/0/fan/2" ] },
            }
            """);

        var expected = new HudSettings(
            new OverlaySettings(OverlayEdge.Left, 200, 0.4, false, 0, OverlayLayout.Tall),
            new FullscreenSettings(0.9, 120),
            "Ctrl+Shift+J",
            new ThresholdSettings(70, 90),
            new WeatherLocation(35.1796, 129.0756),
            "8.8.8.8",
            new SensorSettings(
                new Dictionary<string, string> { ["/lpc/nct6799d/0/fan/1"] = "CPU 팬" },
                new[] { "/gpu-nvidia/0/fan/2" }));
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
    [InlineData("""{ "overlay": { "marginX": -1 } }""", "overlay.marginX")]
    [InlineData("""{ "overlay": { "marginX": 401 } }""", "overlay.marginX")]
    [InlineData("""{ "overlay": { "marginX": 2.5 } }""", "overlay.marginX")]
    [InlineData("""{ "overlay": { "marginX": "12" } }""", "overlay.marginX")]
    [InlineData("""{ "overlay": { "layout": "wide" } }""", "overlay.layout")]
    [InlineData("""{ "overlay": { "layout": 1 } }""", "overlay.layout")]
    [InlineData("""{ "overlay": 3 }""", "overlay")]
    [InlineData("""{ "fullscreen": { "opacity": -0.1 } }""", "fullscreen.opacity")]
    [InlineData("""{ "fullscreen": { "maxFps": 14 } }""", "fullscreen.maxFps")]
    [InlineData("""{ "fullscreen": { "maxFps": 241 } }""", "fullscreen.maxFps")]
    [InlineData("""{ "fullscreen": { "maxFps": 59.5 } }""", "fullscreen.maxFps")]
    [InlineData("""{ "fullscreen": { "maxFps": "60" } }""", "fullscreen.maxFps")]
    [InlineData("""{ "hotkey": "" }""", "hotkey")]
    [InlineData("""{ "hotkey": 7 }""", "hotkey")]
    [InlineData("""{ "hotkey": "Shift+H" }""", "hotkey")]
    [InlineData("""{ "hotkey": "Ctrl+Alt" }""", "hotkey")]
    [InlineData("""{ "hotkey": "Ctrl+Alt+H+J" }""", "hotkey")]
    [InlineData("""{ "thresholds": { "warn": 120 } }""", "thresholds.warn")]
    [InlineData("""{ "thresholds": { "warn": 90, "critical": 85 } }""", "thresholds")]
    [InlineData("""{ "thresholds": { "warn": 97 } }""", "thresholds")]
    [InlineData("""{ "weather": { "latitude": 37.5 } }""", "weather")]
    [InlineData("""{ "weather": { "latitude": 91, "longitude": 127 } }""", "weather")]
    [InlineData("""{ "weather": { "latitude": "37.5", "longitude": 127 } }""", "weather")]
    [InlineData("""{ "ping": { "host": "" } }""", "ping.host")]
    [InlineData("""{ "sensor": 5 }""", "sensor")]
    [InlineData("""{ "sensor": { "labels": [] } }""", "sensor.labels")]
    [InlineData("""{ "sensor": { "hidden": {} } }""", "sensor.hidden")]
    public void Invalid_value_falls_back_to_its_default_and_is_reported(string json, string expectedKey)
    {
        var result = SettingsLoader.Parse(json);

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Equal(expectedKey, Assert.Single(result.InvalidKeys));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(400)]
    public void The_edge_margin_accepts_its_whole_range(int marginX)
    {
        var result = SettingsLoader.Parse($$"""{ "overlay": { "marginX": {{marginX}} } }""");

        Assert.Equal(marginX, result.Settings.Overlay.MarginX);
        Assert.Empty(result.InvalidKeys);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(240)]
    public void The_frame_cap_accepts_its_whole_range(int maxFps)
    {
        var result = SettingsLoader.Parse($$"""{ "fullscreen": { "maxFps": {{maxFps}} } }""");

        Assert.Equal(maxFps, result.Settings.Fullscreen.MaxFps);
        Assert.Equal(0.3, result.Settings.Fullscreen.Opacity);
        Assert.Empty(result.InvalidKeys);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "fullscreen": {} }""")]
    [InlineData("""{ "fullscreen": { "opacity": 0.5 } }""")]
    [InlineData("""{ "fullscreen": { "maxFps": null } }""")]
    public void The_frame_cap_is_off_unless_it_is_set(string json)
    {
        var result = SettingsLoader.Parse(json);

        Assert.Null(result.Settings.Fullscreen.MaxFps);
        Assert.Empty(result.InvalidKeys);
    }

    [Theory]
    [InlineData("alt + ctrl + j", "Ctrl+Alt+J")]
    [InlineData("WIN+F2", "Win+F2")]
    [InlineData("ctrl+alt+h", "Ctrl+Alt+H")]
    public void The_hotkey_is_kept_in_its_normal_form(string written, string expected)
    {
        var result = SettingsLoader.Parse($$"""{ "hotkey": "{{written}}" }""");

        Assert.Equal(expected, result.Settings.Hotkey);
        Assert.Empty(result.InvalidKeys);
    }

    [Theory]
    [InlineData("compact", OverlayLayout.Compact)]
    [InlineData("tall", OverlayLayout.Tall)]
    [InlineData("TALL", OverlayLayout.Tall)]
    public void The_layout_is_read_by_name(string name, OverlayLayout expected)
    {
        var result = SettingsLoader.Parse($$"""{ "overlay": { "layout": "{{name}}" } }""");

        Assert.Equal(expected, result.Settings.Overlay.Layout);
        Assert.Empty(result.InvalidKeys);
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

    [Fact]
    public void Sensor_settings_with_the_same_content_are_equal()
    {
        var first = new SensorSettings(new Dictionary<string, string> { ["a"] = "A" }, new[] { "b" });
        var second = new SensorSettings(new Dictionary<string, string> { ["a"] = "A" }, new List<string> { "b" });
        var other = new SensorSettings(new Dictionary<string, string> { ["a"] = "B" }, new[] { "b" });

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void Invalid_sensor_labels_are_skipped_and_reported_once()
    {
        var tooLong = new string('가', SensorSettings.MaxLabelLength + 1);

        var result = SettingsLoader.Parse(
            $$"""{ "sensor": { "labels": { "a": "", "b": 7, "c": "{{tooLong}}", "d": "  흡기 팬  " } } }""");

        var label = Assert.Single(result.Settings.Sensor.Labels);
        Assert.Equal("d", label.Key);
        Assert.Equal("흡기 팬", label.Value);
        Assert.Equal("sensor.labels", Assert.Single(result.InvalidKeys));
    }

    [Fact]
    public void Invalid_hidden_ids_are_skipped_and_reported_once()
    {
        var result = SettingsLoader.Parse("""{ "sensor": { "hidden": [ "a", 3, "", "b" ] } }""");

        Assert.Equal(new[] { "a", "b" }, result.Settings.Sensor.Hidden);
        Assert.Equal("sensor.hidden", Assert.Single(result.InvalidKeys));
    }

    [Fact]
    public void The_removed_driver_setting_is_ignored()
    {
        var result = SettingsLoader.Parse("""{ "sensor": { "driver": "hawk" } }""");

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.Empty(result.InvalidKeys);
    }
}
