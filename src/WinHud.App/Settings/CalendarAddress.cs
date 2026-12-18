using System.Diagnostics.CodeAnalysis;

namespace WinHud.App.Settings;

/// <summary>일정 게시 주소로 받을 수 있는 글인지 본다(05 문서 7절).</summary>
internal static class CalendarAddress
{
    public const int MaxLength = 2048;

    /// <summary>
    /// https로 시작하는 절대 주소만 받는다. 주소 자체가 비밀이라 암호화되지 않은 연결로 보내지 않는다.
    /// 앞뒤의 빈칸과 줄바꿈은 붙여넣다 들어온 것으로 보고 떼어 낸다.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out Uri? address)
    {
        address = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength)
        {
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host.Length == 0)
        {
            return false;
        }

        address = uri;
        return true;
    }
}
