using System.Text.Json;
using WinHud.Core.Sensors;

namespace WinHud.Core.Settings;

/// <summary>설정 파일을 읽고 검증한다. 어떤 입력에도 예외를 던지지 않고 쓸 수 있는 설정을 돌려준다.</summary>
public static class SettingsLoader
{
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly Dictionary<string, OverlayEdge> EdgeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["right"] = OverlayEdge.Right,
        ["left"] = OverlayEdge.Left,
    };

    private static readonly Dictionary<string, OverlayLayout> LayoutNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["compact"] = OverlayLayout.Compact,
        ["tall"] = OverlayLayout.Tall,
    };

    /// <summary>fullscreen.maxFps가 받는 범위(06 문서 6절). 적지 않으면 상한이 없다.</summary>
    public const int MinFps = 15;
    public const int MaxFps = 240;

    public static SettingsLoadResult LoadFile(string path)
    {
        if (!File.Exists(path))
        {
            return new SettingsLoadResult(HudSettings.Default, false, Array.Empty<string>());
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Unreadable();
        }

        return Parse(json);
    }

    public static SettingsLoadResult Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, Options);
        }
        catch (JsonException)
        {
            return Unreadable();
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Unreadable();
            }

            var invalid = new List<string>();
            var defaults = HudSettings.Default;

            var overlay = Section(root, "overlay", invalid);
            var fullscreen = Section(root, "fullscreen", invalid);
            var thresholds = Section(root, "thresholds", invalid);
            var weather = Section(root, "weather", invalid);
            var ping = Section(root, "ping", invalid);
            var sensor = Section(root, "sensor", invalid);

            var settings = new HudSettings(
                new OverlaySettings(
                    ReadChoice(overlay, "edge", "overlay.edge", EdgeNames, defaults.Overlay.Edge, invalid),
                    ReadInt(overlay, "offsetY", "overlay.offsetY", 0, 10000, defaults.Overlay.OffsetY, invalid),
                    ReadDouble(overlay, "opacity", "overlay.opacity", 0, 1, defaults.Overlay.Opacity, invalid),
                    ReadBool(overlay, "hideOnFullscreenApp", "overlay.hideOnFullscreenApp", defaults.Overlay.HideOnFullscreenApp, invalid),
                    ReadInt(overlay, "marginX", "overlay.marginX", 0, 400, defaults.Overlay.MarginX, invalid),
                    ReadChoice(overlay, "layout", "overlay.layout", LayoutNames, defaults.Overlay.Layout, invalid)),
                new FullscreenSettings(
                    ReadDouble(fullscreen, "opacity", "fullscreen.opacity", 0, 1, defaults.Fullscreen.Opacity, invalid),
                    ReadOptionalInt(fullscreen, "maxFps", "fullscreen.maxFps", MinFps, MaxFps, defaults.Fullscreen.MaxFps, invalid)),
                ReadHotkey(root, defaults.Hotkey, invalid),
                ReadThresholds(thresholds, defaults.Thresholds, invalid),
                ReadWeather(weather, invalid),
                ReadText(ping, "host", "ping.host", 253, defaults.PingHost, invalid),
                new SensorSettings(ReadLabels(sensor, invalid), ReadHidden(sensor, invalid)));

            return new SettingsLoadResult(settings, false, invalid);
        }
    }

    private static SettingsLoadResult Unreadable() =>
        new(HudSettings.Default, true, Array.Empty<string>());

    private static JsonElement? Section(JsonElement root, string name, List<string> invalid)
    {
        if (!root.TryGetProperty(name, out var element))
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            invalid.Add(name);
            return null;
        }

        return element;
    }

    private static bool TryGet(JsonElement? section, string name, out JsonElement element)
    {
        element = default;
        return section.HasValue && section.Value.TryGetProperty(name, out element);
    }

    private static bool TryNumber(JsonElement element, double min, double max, out double value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number
            && element.TryGetDouble(out value)
            && value >= min
            && value <= max;
    }

    private static double ReadDouble(JsonElement? section, string name, string path, double min, double max, double fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (TryNumber(element, min, max, out var value))
        {
            return value;
        }

        invalid.Add(path);
        return fallback;
    }

    private static int ReadInt(JsonElement? section, string name, string path, int min, int max, int fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out var value)
            && value >= min
            && value <= max)
        {
            return value;
        }

        invalid.Add(path);
        return fallback;
    }

    // 적지 않은 것과 null은 "없음"이다. 범위 밖이거나 정수가 아니면 기본값으로 두고 알린다.
    private static int? ReadOptionalInt(JsonElement? section, string name, string path, int min, int max, int? fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out var value)
            && value >= min
            && value <= max)
        {
            return value;
        }

        invalid.Add(path);
        return fallback;
    }

    private static bool ReadBool(JsonElement? section, string name, string path, bool fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return element.GetBoolean();
        }

        invalid.Add(path);
        return fallback;
    }

    private static string ReadText(JsonElement? section, string name, string path, int maxLength, string fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (!string.IsNullOrWhiteSpace(text) && text.Length <= maxLength)
            {
                return text;
            }
        }

        invalid.Add(path);
        return fallback;
    }

    // 단축키는 해석할 수 있는 것만 받고, 순서와 대소문자를 맞춘 모양으로 둔다. 같은 단축키를 다르게 적어도 같은 설정이다.
    private static string ReadHotkey(JsonElement root, string fallback, List<string> invalid)
    {
        if (!root.TryGetProperty("hotkey", out var element))
        {
            return fallback;
        }

        if (element.ValueKind == JsonValueKind.String && Hotkey.TryParse(element.GetString(), out var hotkey))
        {
            return hotkey.Text;
        }

        invalid.Add("hotkey");
        return fallback;
    }

    private static T ReadChoice<T>(JsonElement? section, string name, string path, Dictionary<string, T> choices, T fallback, List<string> invalid)
        where T : struct
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (text is not null && choices.TryGetValue(text, out var value))
            {
                return value;
            }
        }

        invalid.Add(path);
        return fallback;
    }

    private static ThresholdSettings ReadThresholds(JsonElement? section, ThresholdSettings fallback, List<string> invalid)
    {
        var warn = ReadDouble(section, "warn", "thresholds.warn", 0, 100, fallback.Warn, invalid);
        var critical = ReadDouble(section, "critical", "thresholds.critical", 0, 100, fallback.Critical, invalid);
        if (warn >= critical)
        {
            invalid.Add("thresholds");
            return fallback;
        }

        return new ThresholdSettings(warn, critical);
    }

    private static WeatherLocation? ReadWeather(JsonElement? section, List<string> invalid)
    {
        var hasLatitude = TryGet(section, "latitude", out var latitudeElement);
        var hasLongitude = TryGet(section, "longitude", out var longitudeElement);
        if (!hasLatitude && !hasLongitude)
        {
            return null;
        }

        if (hasLatitude
            && hasLongitude
            && TryNumber(latitudeElement, -90, 90, out var latitude)
            && TryNumber(longitudeElement, -180, 180, out var longitude))
        {
            return new WeatherLocation(latitude, longitude);
        }

        invalid.Add("weather");
        return null;
    }

    private static IReadOnlyDictionary<string, string> ReadLabels(JsonElement? section, List<string> invalid)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!TryGet(section, "labels", out var element))
        {
            return labels;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            invalid.Add("sensor.labels");
            return labels;
        }

        var skipped = false;
        foreach (var entry in element.EnumerateObject())
        {
            var name = entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString()?.Trim() : null;
            if (IsSensorId(entry.Name) && !string.IsNullOrEmpty(name) && name.Length <= SensorSettings.MaxLabelLength)
            {
                labels[entry.Name] = name;
            }
            else
            {
                skipped = true;
            }
        }

        if (skipped)
        {
            invalid.Add("sensor.labels");
        }

        return labels;
    }

    private static IReadOnlyList<string> ReadHidden(JsonElement? section, List<string> invalid)
    {
        var hidden = new List<string>();
        if (!TryGet(section, "hidden", out var element))
        {
            return hidden;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            invalid.Add("sensor.hidden");
            return hidden;
        }

        var skipped = false;
        foreach (var item in element.EnumerateArray())
        {
            var id = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            if (id is not null && IsSensorId(id))
            {
                hidden.Add(id);
            }
            else
            {
                skipped = true;
            }
        }

        if (skipped)
        {
            invalid.Add("sensor.hidden");
        }

        return hidden;
    }

    // 센서 id는 도우미가 보내는 메시지의 id와 같은 한도를 따른다.
    private static bool IsSensorId(string id) => id.Length is > 0 and <= SensorMessage.MaxTextLength;
}
