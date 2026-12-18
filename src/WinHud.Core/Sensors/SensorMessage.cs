using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace WinHud.Core.Sensors;

public enum SensorKind
{
    Temperature,
    Fan,
}

/// <summary>센서가 달린 장치의 종류.</summary>
public enum SensorSource
{
    Cpu,
    Gpu,
    Board,
    Other,
}

/// <summary>센서 값 하나. Device는 센서가 달린 장치의 이름이고 Name은 센서의 이름이다.</summary>
public sealed record SensorSample(string Id, SensorKind Kind, SensorSource Source, string Device, string Name, double Value);

/// <summary>
/// 센서 도우미가 HUD로 보내는 메시지. 파이프에는 한 줄에 JSON 하나로 싣는다.
/// HUD는 받은 줄을 믿지 않는 입력으로 다루므로 TryParse가 한도와 형식을 검사한다.
/// </summary>
public sealed record SensorMessage(DateTimeOffset Time, IReadOnlyList<SensorSample> Sensors)
{
    public const int Version = 1;
    public const int MaxSensors = 128;
    public const int MaxTextLength = 128;

    /// <summary>한 줄의 길이 한도(문자 수). 위 두 한도를 꽉 채운 메시지도 이 길이를 넘지 않는다.</summary>
    public const int MaxLineLength = 512 * 1024;

    private const string TemperatureName = "temperature";
    private const string FanName = "fan";

    // SensorSource의 값 순서와 같다.
    private static readonly string[] SourceNames = ["cpu", "gpu", "board", "other"];

    public string ToLine()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("v", Version);
            writer.WriteString("time", Time);
            writer.WriteStartArray("sensors");
            foreach (var sensor in Sensors)
            {
                writer.WriteStartObject();
                writer.WriteString("id", sensor.Id);
                writer.WriteString("kind", sensor.Kind == SensorKind.Temperature ? TemperatureName : FanName);
                writer.WriteString("source", SourceNames[(int)sensor.Source]);
                writer.WriteString("device", sensor.Device);
                writer.WriteString("name", sensor.Name);
                writer.WriteNumber("value", sensor.Value);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static bool TryParse(string? line, [NotNullWhen(true)] out SensorMessage? message)
    {
        message = null;
        if (string.IsNullOrWhiteSpace(line) || line.Length > MaxLineLength)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!root.TryGetProperty("v", out var version)
                || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var versionNumber)
                || versionNumber != Version)
            {
                return false;
            }

            if (!root.TryGetProperty("time", out var timeElement)
                || timeElement.ValueKind != JsonValueKind.String
                || !timeElement.TryGetDateTimeOffset(out var time))
            {
                return false;
            }

            if (!root.TryGetProperty("sensors", out var sensorsElement)
                || sensorsElement.ValueKind != JsonValueKind.Array
                || sensorsElement.GetArrayLength() > MaxSensors)
            {
                return false;
            }

            var sensors = new List<SensorSample>(sensorsElement.GetArrayLength());
            foreach (var item in sensorsElement.EnumerateArray())
            {
                var sample = ParseSample(item);
                if (sample is null)
                {
                    return false;
                }

                sensors.Add(sample);
            }

            message = new SensorMessage(time, sensors);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static SensorSample? ParseSample(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var id = ReadText(item, "id");
        var kindName = ReadText(item, "kind");
        var sourceName = ReadText(item, "source");
        var device = ReadText(item, "device");
        var name = ReadText(item, "name");
        if (id is null || kindName is null || sourceName is null || device is null || name is null)
        {
            return null;
        }

        if (!item.TryGetProperty("value", out var valueElement)
            || valueElement.ValueKind != JsonValueKind.Number
            || !valueElement.TryGetDouble(out var value)
            || !double.IsFinite(value))
        {
            return null;
        }

        var source = Array.IndexOf(SourceNames, sourceName);
        if (source < 0)
        {
            return null;
        }

        if (kindName == TemperatureName)
        {
            return new SensorSample(id, SensorKind.Temperature, (SensorSource)source, device, name, value);
        }

        if (kindName == FanName)
        {
            return new SensorSample(id, SensorKind.Fan, (SensorSource)source, device, name, value);
        }

        return null;
    }

    private static string? ReadText(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = element.GetString();
        if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
        {
            return null;
        }

        return text;
    }
}
