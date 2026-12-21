using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Tests;

public class GemmaArgumentsTests
{
    [Fact]
    public void Nested_values_are_parsed()
    {
        Assert.True(GemmaArguments.TryParseObject("{a:{b:[1,2.5,<|\"|>x<|\"|>]},c:null,d:false,e:-3}", out var map));

        var a = (Dictionary<string, object?>)map["a"]!;
        var b = (List<object?>)a["b"]!;
        Assert.Equal(1L, b[0]);
        Assert.Equal(2.5, b[1]);
        Assert.Equal("x", b[2]);
        Assert.Null(map["c"]);
        Assert.Equal(false, map["d"]);
        Assert.Equal(-3L, map["e"]);
    }

    [Fact]
    public void An_empty_object_is_parsed()
    {
        Assert.True(GemmaArguments.TryParseObject("{}", out var map));
        Assert.Empty(map);
    }

    [Theory]
    [InlineData("{a:1}x")]
    [InlineData("{a 1}")]
    [InlineData("{a:<|\"|>unterminated}")]
    [InlineData("{a:}")]
    [InlineData("")]
    public void Malformed_input_fails(string text)
    {
        Assert.False(GemmaArguments.TryParseObject(text, out _));
    }
}
