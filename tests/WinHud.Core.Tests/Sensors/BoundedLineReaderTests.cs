using System.Text;
using WinHud.Core.Sensors;

namespace WinHud.Core.Tests.Sensors;

public class BoundedLineReaderTests
{
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly ScriptedStream _stream = new();

    private BoundedLineReader Reader(int limit = 64) => new(_stream, limit);

    [Fact]
    public async Task Reads_lines_separated_by_newlines()
    {
        var reader = Reader();
        _stream.Send("first\nsecond\n");
        _stream.End();

        Assert.Equal("first", await reader.ReadLineAsync(None));
        Assert.Equal("second", await reader.ReadLineAsync(None));
        Assert.Null(await reader.ReadLineAsync(None));
    }

    [Fact]
    public async Task Strips_a_carriage_return_before_the_newline()
    {
        var reader = Reader();
        _stream.Send("one\r\ntwo\n");

        Assert.Equal("one", await reader.ReadLineAsync(None));
        Assert.Equal("two", await reader.ReadLineAsync(None));
    }

    [Fact]
    public async Task Returns_null_every_time_after_the_stream_ends()
    {
        var reader = Reader();
        _stream.End();

        Assert.Null(await reader.ReadLineAsync(None));
        Assert.Null(await reader.ReadLineAsync(None));
    }

    [Fact]
    public async Task Drops_a_last_line_that_has_no_newline()
    {
        var reader = Reader();
        _stream.Send("whole\nhalf");
        _stream.End();

        Assert.Equal("whole", await reader.ReadLineAsync(None));
        Assert.Null(await reader.ReadLineAsync(None));
    }

    [Fact]
    public async Task Joins_a_line_that_arrives_one_byte_at_a_time()
    {
        var reader = Reader();
        foreach (var value in Encoding.UTF8.GetBytes("온도 48\n"))
        {
            _stream.Send(new[] { value });
        }

        Assert.Equal("온도 48", await reader.ReadLineAsync(None));
    }

    [Fact]
    public async Task Skips_a_line_over_the_limit_and_keeps_reading()
    {
        var reader = Reader(limit: 8);
        _stream.Send("123456789\nok\n");

        Assert.Equal("ok", await reader.ReadLineAsync(None));
        Assert.Equal(1, reader.DiscardedLines);
    }

    [Fact]
    public async Task Skips_a_line_that_passes_the_limit_piece_by_piece()
    {
        var reader = Reader(limit: 8);
        _stream.Send("12345");
        _stream.Send("6789");
        _stream.Send("0\nok\n");

        Assert.Equal("ok", await reader.ReadLineAsync(None));
        Assert.Equal(1, reader.DiscardedLines);
    }

    [Fact]
    public async Task Keeps_a_line_exactly_at_the_limit()
    {
        var reader = Reader(limit: 8);
        _stream.Send("12345678\n");

        Assert.Equal("12345678", await reader.ReadLineAsync(None));
        Assert.Equal(0, reader.DiscardedLines);
    }

    [Fact]
    public async Task Returns_an_empty_line_as_empty_text()
    {
        var reader = Reader();
        _stream.Send("\nnext\n");

        Assert.Equal("", await reader.ReadLineAsync(None));
        Assert.Equal("next", await reader.ReadLineAsync(None));
    }
}
