using WinHud.App.Settings;

namespace WinHud.App.Tests.Settings;

public class CalendarAddressTests
{
    [Theory]
    [InlineData("https://outlook.example.test/owa/calendar/abc/def/calendar.ics")]
    [InlineData("  https://outlook.example.test/owa/calendar/abc/def/calendar.ics \r\n")]
    [InlineData("HTTPS://outlook.example.test/calendar.ics")]
    public void An_https_address_is_accepted(string text)
    {
        Assert.True(CalendarAddress.TryParse(text, out var address));
        Assert.Equal(Uri.UriSchemeHttps, address!.Scheme);
        Assert.Equal("outlook.example.test", address.Host);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://outlook.example.test/calendar.ics")]
    [InlineData("webcal://outlook.example.test/calendar.ics")]
    [InlineData("outlook.example.test/calendar.ics")]
    [InlineData("/owa/calendar.ics")]
    [InlineData(@"C:\Users\someone\calendar.ics")]
    [InlineData("https://")]
    public void Anything_else_is_refused(string? text)
    {
        Assert.False(CalendarAddress.TryParse(text, out var address));
        Assert.Null(address);
    }

    [Fact]
    public void An_address_may_be_as_long_as_the_limit_but_not_longer()
    {
        const string start = "https://outlook.example.test/";
        var longest = start + new string('a', CalendarAddress.MaxLength - start.Length);

        Assert.True(CalendarAddress.TryParse(longest, out _));
        Assert.False(CalendarAddress.TryParse(longest + "a", out _));
    }
}
