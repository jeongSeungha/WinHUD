using System.Text;
using System.Text.Json;

namespace WinHud.Core.Settings;

/// <summary>
/// 설정 파일의 글에서 한 값만 고친다(05 문서 16.2절). 고친 자리 밖은 한 글자도 바꾸지 않는다.
/// 다른 값, 주석, 줄 바꿈, 들여쓰기, 항목의 순서가 그대로다. 트레이 메뉴가 오버레이의 형식을 바꿀 때 쓴다.
/// 파일을 읽고 쓰는 것은 부른 쪽이 한다.
/// </summary>
public static class SettingsEditor
{
    private const string OverlayName = "overlay";
    private const string LayoutName = "layout";

    // SettingsLoader가 받아들이는 것과 같게 읽는다.
    private static readonly JsonReaderOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>설정 파일에 쓰는 형식의 이름. SettingsLoader가 받는 이름과 같다.</summary>
    public static string LayoutText(OverlayLayout layout) => layout == OverlayLayout.Tall ? "tall" : "compact";

    /// <summary>
    /// text의 overlay.layout을 layout으로 고친 글을 돌려준다. text가 null이거나 비어 있으면(파일이 없으면)
    /// 그 값만 든 새 글을 돌려준다. 해석할 수 없는 글이면 고치지 않고 null을 돌려준다.
    /// </summary>
    public static string? SetOverlayLayout(string? text, OverlayLayout layout)
    {
        var value = "\"" + LayoutText(layout) + "\"";
        if (string.IsNullOrWhiteSpace(text))
        {
            return "{\n  \"overlay\": {\n    \"layout\": " + value + "\n  }\n}\n";
        }

        // 읽는 쪽이 알려 주는 자리가 UTF-8 바이트의 위치라서 바이트로 바꿔 놓고 고친다.
        var bytes = Encoding.UTF8.GetBytes(text);
        if (Find(bytes) is not { } places)
        {
            return null;
        }

        byte[] edited;
        if (places.Layout is { } current)
        {
            edited = Splice(bytes, current.Start, current.End, value);
        }
        else if (places.Overlay is { } overlay && places.OverlayIsObject)
        {
            edited = InsertFirst(bytes, overlay.Start, "\"" + LayoutName + "\": " + value, places.OverlayHasItems);
        }
        else if (places.Overlay is { } unusable)
        {
            // 객체가 아닌 overlay는 읽을 때 버려진다. 형식 하나만 든 객체로 바꾼다.
            edited = Splice(bytes, unusable.Start, unusable.End, "{ \"" + LayoutName + "\": " + value + " }");
        }
        else
        {
            edited = InsertFirst(bytes, places.RootOpen, "\"" + OverlayName + "\": { \"" + LayoutName + "\": " + value + " }", places.RootHasItems);
        }

        return Encoding.UTF8.GetString(edited);
    }

    // 글을 끝까지 읽으면서 고칠 자리를 찾는다. 해석할 수 없는 글이면 null이다.
    // 같은 이름이 두 번 나오면 읽을 때 뒤의 것이 쓰이므로 뒤의 것을 남긴다.
    private static Places? Find(byte[] bytes)
    {
        try
        {
            var reader = new Utf8JsonReader(bytes, Options);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return null;
            }

            var rootOpen = (int)reader.TokenStartIndex;
            var rootHasItems = false;
            Spot? overlay = null;
            var overlayIsObject = false;
            var overlayHasItems = false;
            Spot? layout = null;
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                rootHasItems = true;
                var isOverlay = reader.ValueTextEquals(OverlayName);
                reader.Read();
                var start = (int)reader.TokenStartIndex;
                if (!isOverlay)
                {
                    reader.Skip();
                    continue;
                }

                overlayHasItems = false;
                layout = null;
                overlayIsObject = reader.TokenType == JsonTokenType.StartObject;
                if (overlayIsObject)
                {
                    // overlay 바로 아래의 항목만 본다. 더 깊은 곳의 layout은 건너뛴다.
                    while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                    {
                        overlayHasItems = true;
                        var isLayout = reader.ValueTextEquals(LayoutName);
                        reader.Read();
                        var valueStart = (int)reader.TokenStartIndex;
                        reader.Skip();
                        if (isLayout)
                        {
                            layout = new Spot(valueStart, (int)reader.BytesConsumed);
                        }
                    }
                }
                else
                {
                    reader.Skip();
                }

                overlay = new Spot(start, (int)reader.BytesConsumed);
            }

            // 닫는 괄호 뒤에 다른 것이 붙어 있으면 여기서 예외가 난다.
            while (reader.Read())
            {
            }

            return new Places(rootOpen, rootHasItems, overlay, overlayIsObject, overlayHasItems, layout);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // 여는 괄호(open) 바로 뒤에 항목을 넣는다. 뒤에 항목이 있으면 쉼표를 붙이고,
    // 그 항목 앞의 공백(줄 바꿈과 들여쓰기)을 그대로 따라 써서 모양을 맞춘다.
    private static byte[] InsertFirst(byte[] bytes, int open, string item, bool hasItems)
    {
        var at = open + 1;
        if (!hasItems)
        {
            return Splice(bytes, at, at, item);
        }

        var end = at;
        while (end < bytes.Length && IsBlank(bytes[end]))
        {
            end++;
        }

        var blank = Encoding.UTF8.GetString(bytes, at, end - at);
        return Splice(bytes, at, at, blank + item + ",");
    }

    private static bool IsBlank(byte value) => value == ' ' || value == '\t' || value == '\r' || value == '\n';

    // start부터 end 앞까지를 replacement로 바꾼다. 그 밖은 그대로 옮긴다.
    private static byte[] Splice(byte[] bytes, int start, int end, string replacement)
    {
        var inserted = Encoding.UTF8.GetBytes(replacement);
        var result = new byte[start + inserted.Length + (bytes.Length - end)];
        Buffer.BlockCopy(bytes, 0, result, 0, start);
        Buffer.BlockCopy(inserted, 0, result, start, inserted.Length);
        Buffer.BlockCopy(bytes, end, result, start + inserted.Length, bytes.Length - end);
        return result;
    }

    // 글 안의 한 토막. UTF-8 바이트의 위치다.
    private readonly record struct Spot(int Start, int End);

    // 고칠 자리. Overlay는 overlay의 값 전체이고(객체면 여는 괄호에서 닫는 괄호까지), Layout은 overlay.layout의 값이다.
    private readonly record struct Places(
        int RootOpen,
        bool RootHasItems,
        Spot? Overlay,
        bool OverlayIsObject,
        bool OverlayHasItems,
        Spot? Layout);
}
