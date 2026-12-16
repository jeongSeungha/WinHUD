using WinHud.Core.Sensors;

namespace WinHud.Core.Tests.Sensors;

public class SensorMessageTests
{
    private const string DesignExample =
        """{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"/amdcpu/0/temperature/2","kind":"temperature","source":"cpu","device":"AMD Ryzen 7 7800X3D","name":"Core (Tctl/Tdie)","value":63.1}]}""";

    private static readonly DateTimeOffset Time = new(2026, 12, 15, 12, 34, 56, TimeSpan.FromHours(9));

    [Fact]
    public void Example_from_the_design_document_is_parsed()
    {
        Assert.True(SensorMessage.TryParse(DesignExample, out var message));

        Assert.Equal(Time, message!.Time);
        var sample = Assert.Single(message.Sensors);
        Assert.Equal(
            new SensorSample("/amdcpu/0/temperature/2", SensorKind.Temperature, SensorSource.Cpu, "AMD Ryzen 7 7800X3D", "Core (Tctl/Tdie)", 63.1),
            sample);
    }

    [Fact]
    public void Message_survives_a_round_trip_as_a_single_line()
    {
        var samples = new List<SensorSample>
        {
            new SensorSample("cpu-package", SensorKind.Temperature, SensorSource.Cpu, "CPU", "CPU Package", 48.5),
            new SensorSample("fan-1", SensorKind.Fan, SensorSource.Board, "메인보드", "CPU 팬", 920),
        };
        var original = new SensorMessage(Time, samples);

        var line = original.ToLine();

        Assert.DoesNotContain("\n", line);
        Assert.DoesNotContain("\r", line);
        Assert.True(SensorMessage.TryParse(line, out var parsed));
        Assert.Equal(original.Time, parsed!.Time);
        Assert.Equal(samples, parsed.Sensors.ToList());
    }

    [Theory]
    [InlineData(SensorSource.Cpu, "cpu")]
    [InlineData(SensorSource.Gpu, "gpu")]
    [InlineData(SensorSource.Board, "board")]
    [InlineData(SensorSource.Other, "other")]
    public void Each_source_is_written_by_name_and_read_back(SensorSource source, string name)
    {
        var samples = new List<SensorSample> { new SensorSample("a", SensorKind.Fan, source, "Device", "Fan", 1) };

        var line = new SensorMessage(Time, samples).ToLine();

        Assert.Contains($"\"source\":\"{name}\"", line);
        Assert.True(SensorMessage.TryParse(line, out var parsed));
        Assert.Equal(source, Assert.Single(parsed!.Sensors).Source);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"time":"2026-12-15T12:34:56+09:00","sensors":[]}""")]
    [InlineData("""{"v":2,"time":"2026-12-15T12:34:56+09:00","sensors":[]}""")]
    [InlineData("""{"v":1,"sensors":[]}""")]
    [InlineData("""{"v":1,"time":"yesterday","sensors":[]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00"}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":{}}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"","kind":"fan","source":"board","device":"D","name":"Fan","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"voltage","source":"board","device":"D","name":"V","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","source":"board","device":"D","name":"Fan","value":"fast"}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","source":"board","device":"D","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","device":"D","name":"Fan","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","source":"ram","device":"D","name":"Fan","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","source":"board","name":"Fan","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","source":"board","device":"","name":"Fan","value":1}]}""")]
    public void Malformed_lines_are_rejected(string? line)
    {
        Assert.False(SensorMessage.TryParse(line, out var message));
        Assert.Null(message);
    }

    [Fact]
    public void Line_longer_than_the_limit_is_rejected()
    {
        var padding = new string(' ', SensorMessage.MaxLineLength);

        Assert.False(SensorMessage.TryParse(DesignExample + padding, out _));
    }

    [Fact]
    public void More_sensors_than_the_limit_is_rejected()
    {
        var samples = Enumerable.Range(0, SensorMessage.MaxSensors + 1)
            .Select(i => new SensorSample($"s{i}", SensorKind.Fan, SensorSource.Board, "D", "F", i))
            .ToList();
        var line = new SensorMessage(Time, samples).ToLine();

        Assert.False(SensorMessage.TryParse(line, out _));
    }

    [Fact]
    public void Text_longer_than_the_limit_is_rejected()
    {
        var longName = new string('n', SensorMessage.MaxTextLength + 1);
        var samples = new List<SensorSample> { new SensorSample("a", SensorKind.Fan, SensorSource.Board, "D", longName, 1) };
        var line = new SensorMessage(Time, samples).ToLine();

        Assert.False(SensorMessage.TryParse(line, out _));
    }

    [Fact]
    public void Largest_allowed_message_fits_within_the_line_limit()
    {
        var text = new string('팬', SensorMessage.MaxTextLength);
        var samples = Enumerable.Range(0, SensorMessage.MaxSensors)
            .Select(_ => new SensorSample(text, SensorKind.Temperature, SensorSource.Board, text, text, -123456.789012345))
            .ToList();

        var line = new SensorMessage(Time, samples).ToLine();

        Assert.InRange(line.Length, 1, SensorMessage.MaxLineLength);
        Assert.True(SensorMessage.TryParse(line, out var parsed));
        Assert.Equal(SensorMessage.MaxSensors, parsed!.Sensors.Count);
    }
}
