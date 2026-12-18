using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Settings;

public class SettingsEditorTests
{
    private const OverlayLayout Compact = OverlayLayout.Compact;

    private const OverlayLayout Tall = OverlayLayout.Tall;

    // 손으로 쓴 설정 파일. 형식은 compact다.
    private static readonly string Example = Lines(
        "{",
        "  \"overlay\": {",
        "    \"edge\": \"left\",",
        "    \"layout\": \"compact\",",
        "    \"offsetY\": 200",
        "  },",
        "  \"hotkey\": \"Ctrl+Alt+J\"",
        "}",
        "");

    // 주석, 끝의 쉼표, 탭, 한글이 있는 설정 파일. 형식은 tall이다.
    private static readonly string Commented = Lines(
        "// 내 설정",
        "{",
        "\t\"overlay\" : {   /* 띠 */",
        "\t\t\"layout\"   :   \"tall\"  , // 긴 형식",
        "\t\t\"marginX\": 24,",
        "\t},",
        "\t\"sensor\": { \"labels\": { \"fan1\": \"앞 팬\" }, \"hidden\": [], },",
        "}");

    private static string Lines(params string[] lines) => string.Join("\n", lines);

    private static string? Set(string? text, OverlayLayout layout) => SettingsEditor.SetOverlayLayout(text, layout);

    [Fact]
    public void The_names_written_are_the_ones_the_loader_reads()
    {
        Assert.Equal("compact", SettingsEditor.LayoutText(Compact));
        Assert.Equal("tall", SettingsEditor.LayoutText(Tall));
    }

    [Fact]
    public void Only_the_value_changes()
    {
        Assert.Equal(Example.Replace("\"compact\"", "\"tall\""), Set(Example, Tall));
    }

    [Fact]
    public void Setting_the_layout_it_already_has_changes_nothing()
    {
        Assert.Equal(Example, Set(Example, Compact));
        Assert.Equal(Commented, Set(Commented, Tall));
    }

    [Fact]
    public void Comments_trailing_commas_spacing_and_korean_are_kept()
    {
        Assert.Equal(Commented.Replace("\"tall\"", "\"compact\""), Set(Commented, Compact));
    }

    [Fact]
    public void Windows_line_endings_are_kept()
    {
        var text = Commented.Replace("\n", "\r\n");

        Assert.Equal(text.Replace("\"tall\"", "\"compact\""), Set(text, Compact));
    }

    [Theory]
    [InlineData("\"big\"")]
    [InlineData("\"TALL\"")]
    [InlineData("3")]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("[1, 2]")]
    [InlineData("{ \"a\": { \"layout\": 1 } }")]
    public void A_value_of_any_kind_is_replaced(string value)
    {
        var text = "{ \"overlay\": { \"edge\": \"left\", \"layout\": " + value + ", \"marginX\": 5 } }";

        Assert.Equal("{ \"overlay\": { \"edge\": \"left\", \"layout\": \"tall\", \"marginX\": 5 } }", Set(text, Tall));
    }

    [Fact]
    public void A_missing_layout_goes_first_in_the_overlay_with_the_indentation_of_the_next_item()
    {
        var text = Lines(
            "{",
            "  \"overlay\": {",
            "    \"edge\": \"left\"",
            "  }",
            "}");
        var expected = Lines(
            "{",
            "  \"overlay\": {",
            "    \"layout\": \"tall\",",
            "    \"edge\": \"left\"",
            "  }",
            "}");

        Assert.Equal(expected, Set(text, Tall));
    }

    [Fact]
    public void A_missing_layout_fits_on_one_line_too()
    {
        Assert.Equal("{\"overlay\":{\"layout\": \"tall\",\"edge\":\"left\"}}", Set("{\"overlay\":{\"edge\":\"left\"}}", Tall));
        Assert.Equal("{ \"overlay\": { \"layout\": \"tall\", \"edge\": \"left\" } }", Set("{ \"overlay\": { \"edge\": \"left\" } }", Tall));
    }

    [Fact]
    public void An_empty_overlay_gets_the_layout()
    {
        Assert.Equal("{\"overlay\":{\"layout\": \"tall\"}}", Set("{\"overlay\":{}}", Tall));
        Assert.Equal("{ \"overlay\": {\"layout\": \"compact\" } }", Set("{ \"overlay\": { } }", Compact));
    }

    [Fact]
    public void A_missing_overlay_goes_first_in_the_file()
    {
        var text = Lines(
            "{",
            "  \"hotkey\": \"Ctrl+Alt+J\"",
            "}");
        var expected = Lines(
            "{",
            "  \"overlay\": { \"layout\": \"tall\" },",
            "  \"hotkey\": \"Ctrl+Alt+J\"",
            "}");

        Assert.Equal(expected, Set(text, Tall));
        Assert.Equal("{\"overlay\": { \"layout\": \"tall\" }}", Set("{}", Tall));
    }

    [Theory]
    [InlineData("5")]
    [InlineData("\"right\"")]
    [InlineData("[\"tall\"]")]
    [InlineData("null")]
    public void An_overlay_that_is_not_an_object_is_replaced(string value)
    {
        var text = "{ \"overlay\": " + value + ", \"hotkey\": \"Ctrl+Alt+J\" }";

        Assert.Equal("{ \"overlay\": { \"layout\": \"tall\" }, \"hotkey\": \"Ctrl+Alt+J\" }", Set(text, Tall));
    }

    [Fact]
    public void Of_two_with_the_same_name_the_one_the_loader_uses_is_edited()
    {
        var twoLayouts = "{ \"overlay\": { \"layout\": \"compact\", \"layout\": \"compact\" } }";
        var twoOverlays = "{ \"overlay\": { \"layout\": \"compact\" }, \"overlay\": { \"edge\": \"left\" } }";
        var objectThenNumber = "{ \"overlay\": { \"layout\": \"compact\" }, \"overlay\": 3 }";

        Assert.Equal("{ \"overlay\": { \"layout\": \"compact\", \"layout\": \"tall\" } }", Set(twoLayouts, Tall));
        Assert.Equal(
            "{ \"overlay\": { \"layout\": \"compact\" }, \"overlay\": { \"layout\": \"tall\", \"edge\": \"left\" } }",
            Set(twoOverlays, Tall));
        Assert.Equal(
            "{ \"overlay\": { \"layout\": \"compact\" }, \"overlay\": { \"layout\": \"tall\" } }",
            Set(objectThenNumber, Tall));

        foreach (var text in new[] { twoLayouts, twoOverlays, objectThenNumber })
        {
            Assert.Equal(Tall, SettingsLoader.Parse(Set(text, Tall)!).Settings.Overlay.Layout);
        }
    }

    [Fact]
    public void A_layout_somewhere_else_is_left_alone()
    {
        var text = Lines(
            "{",
            "  \"layout\": \"tall\",",
            "  \"fullscreen\": { \"layout\": \"tall\" },",
            "  \"overlay\": { \"inner\": { \"layout\": \"tall\" }, \"layout\": \"compact\" }",
            "}");

        Assert.Equal(text.Replace("\"compact\"", "\"tall\""), Set(text, Tall));
    }

    [Fact]
    public void A_deeper_layout_does_not_count_as_the_overlays()
    {
        var text = "{ \"layout\": \"tall\", \"overlay\": { \"inner\": { \"layout\": \"tall\" } } }";

        Assert.Equal(
            "{ \"layout\": \"tall\", \"overlay\": { \"layout\": \"compact\", \"inner\": { \"layout\": \"tall\" } } }",
            Set(text, Compact));
    }

    [Fact]
    public void Names_are_matched_the_way_the_loader_matches_them()
    {
        // 이스케이프로 적은 이름은 같은 이름이고, 대소문자가 다른 이름은 다른 이름이다.
        var escaped = "{ \"\\u006fverlay\": { \"l\\u0061yout\": \"compact\" } }";
        var otherCase = "{ \"Overlay\": { \"layout\": \"compact\" } }";

        Assert.Equal("{ \"\\u006fverlay\": { \"l\\u0061yout\": \"tall\" } }", Set(escaped, Tall));
        Assert.Equal(
            "{ \"overlay\": { \"layout\": \"tall\" }, \"Overlay\": { \"layout\": \"compact\" } }",
            Set(otherCase, Tall));
        Assert.Equal(Tall, SettingsLoader.Parse(Set(escaped, Tall)!).Settings.Overlay.Layout);
        Assert.Equal(Tall, SettingsLoader.Parse(Set(otherCase, Tall)!).Settings.Overlay.Layout);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n")]
    public void Without_a_file_the_result_holds_only_the_layout(string? text)
    {
        var edited = Set(text, Tall);

        Assert.Equal("{\n  \"overlay\": {\n    \"layout\": \"tall\"\n  }\n}\n", edited);

        var result = SettingsLoader.Parse(edited!);
        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
        Assert.Equal(
            HudSettings.Default with { Overlay = HudSettings.Default.Overlay with { Layout = Tall } },
            result.Settings);
    }

    [Theory]
    [InlineData("{ \"overlay\": { \"layout\": \"compact\" }")]
    [InlineData("{ \"overlay\": { \"layout\": } }")]
    [InlineData("{ overlay: {} }")]
    [InlineData("{} {}")]
    [InlineData("[]")]
    [InlineData("\"tall\"")]
    [InlineData("5")]
    [InlineData("not json")]
    public void Text_that_cannot_be_read_is_not_edited(string text)
    {
        Assert.True(SettingsLoader.Parse(text).FileUnreadable);
        Assert.Null(Set(text, Tall));
    }

    public static IEnumerable<object[]> Texts()
    {
        yield return new object[] { Example };
        yield return new object[] { Commented };
        yield return new object[] { "{}" };
        yield return new object[] { "{ \"hotkey\": \"Ctrl+Alt+J\", \"thresholds\": { \"warn\": 70, \"critical\": 90 } }" };
        yield return new object[] { "{ \"overlay\": { \"opacity\": 0.8, \"marginX\": 9000 }, \"fullscreen\": { \"maxFps\": 144 } }" };
        yield return new object[] { "{ \"overlay\": { \"layout\": \"big\", \"edge\": \"left\" }, \"ping\": { \"host\": \"8.8.8.8\" } }" };
        yield return new object[] { "{ \"overlay\": 5, \"sensor\": { \"labels\": { \"fan1\": \"앞 팬\" }, \"hidden\": [\"fan2\"] } }" };
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void Every_other_setting_reads_the_same_afterwards(string text)
    {
        var before = SettingsLoader.Parse(text);
        foreach (var layout in new[] { Compact, Tall })
        {
            var after = SettingsLoader.Parse(Set(text, layout)!);

            Assert.False(after.FileUnreadable);
            Assert.Equal(before.Settings with { Overlay = before.Settings.Overlay with { Layout = layout } }, after.Settings);

            // 고친 뒤에는 형식과 overlay 구역이 틀린 값이 아니다. 그 밖의 틀린 항목은 그대로 틀린 항목이다.
            Assert.Equal(before.InvalidKeys.Where(key => key is not ("overlay" or "overlay.layout")), after.InvalidKeys);
        }
    }
}
