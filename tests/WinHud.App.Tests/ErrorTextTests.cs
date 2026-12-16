using System.Net;
using System.Runtime.CompilerServices;

namespace WinHud.App.Tests;

public class ErrorTextTests
{
    [Fact]
    public void The_kind_of_an_error_is_its_type_name()
    {
        Assert.Equal("InvalidOperationException", ErrorText.Kind(new InvalidOperationException("secret")));
    }

    [Fact]
    public void A_failed_http_response_adds_its_status_number()
    {
        var error = new HttpRequestException("https://secret.example.test/token", null, HttpStatusCode.NotFound);

        Assert.Equal("HttpRequestException 404", ErrorText.Kind(error));
    }

    [Fact]
    public void A_failed_connection_has_no_status_number()
    {
        Assert.Equal("HttpRequestException", ErrorText.Kind(new HttpRequestException("secret.example.test")));
    }

    [Fact]
    public void A_crash_is_described_without_its_message_or_file_paths()
    {
        Exception? caught = null;
        try
        {
            Throw();
        }
        catch (InvalidOperationException error)
        {
            caught = error;
        }

        var text = ErrorText.Crash(caught!);

        Assert.StartsWith("InvalidOperationException <- HttpRequestException 503", text);
        Assert.Contains(nameof(ErrorTextTests) + "." + nameof(Throw), text);
        Assert.DoesNotContain("secret", text);
        Assert.DoesNotContain(".cs", text);
        Assert.DoesNotContain(@":\", text);
    }

    [Fact]
    public void An_error_that_was_never_thrown_is_described_by_its_kind_alone()
    {
        Assert.Equal("TimeoutException", ErrorText.Crash(new TimeoutException("secret")));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Throw() =>
        throw new InvalidOperationException(
            @"C:\Users\secret\file.txt",
            new HttpRequestException("https://secret.example.test/token", null, HttpStatusCode.ServiceUnavailable));
}
