using System.Globalization;
using System.Text.Json;

namespace WinHud.Experiments.Assistant.Chat;

/// <summary>
/// 도구 인자의 값을 비교용 글자로 바꾼다. 형식마다 값의 타입이 다르다:
/// 고유 형식은 long/double/string, 정한 형식과 클라우드는 JsonElement.
/// 30과 30.0은 같은 "30"이 된다.
/// </summary>
internal static class ArgumentText
{
    public static string Of(object? value) => value switch
    {
        null => "",
        string text => text,
        bool flag => flag ? "true" : "false",
        JsonElement element => OfJson(element),
        double number => OfNumber(number),
        float number => OfNumber(number),
        decimal number => OfNumber((double)number),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    private static string OfJson(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString() ?? "",
        JsonValueKind.Number => element.TryGetInt64(out var whole) ? whole.ToString(CultureInfo.InvariantCulture) : OfNumber(element.GetDouble()),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "",
        _ => element.GetRawText(),
    };

    private static string OfNumber(double number) =>
        number == Math.Floor(number) && Math.Abs(number) < 1e15
            ? ((long)number).ToString(CultureInfo.InvariantCulture)
            : number.ToString(CultureInfo.InvariantCulture);
}
