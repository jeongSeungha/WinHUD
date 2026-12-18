using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace WinHud.Core.Settings;

/// <summary>단축키의 보조 키. 값은 RegisterHotKey의 MOD_ALT, MOD_CONTROL, MOD_SHIFT, MOD_WIN과 같다.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>
/// 전체 화면 HUD를 여닫는 단축키(06 문서 3절). VirtualKey는 Windows의 가상 키 번호이고,
/// Text는 "Ctrl+Alt+H"처럼 순서와 대소문자를 맞춘 글자다.
/// </summary>
public sealed record Hotkey(HotkeyModifiers Modifiers, int VirtualKey, string Text)
{
    private const int FirstFunctionKey = 0x70;
    private const int FunctionKeys = 12;

    // 글자 키 하나나 Shift와 글자의 조합을 전역 단축키로 잡으면 글을 칠 수 없다. 그래서 이 가운데 하나는 있어야 한다.
    private const HotkeyModifiers Anchors = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Win;

    // 정한 순서. Text는 이 순서로 적는다.
    private static readonly (HotkeyModifiers Modifier, string Name)[] ModifierNames =
    {
        (HotkeyModifiers.Ctrl, "Ctrl"),
        (HotkeyModifiers.Alt, "Alt"),
        (HotkeyModifiers.Shift, "Shift"),
        (HotkeyModifiers.Win, "Win"),
    };

    public static Hotkey Default { get; } = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 'H', "Ctrl+Alt+H");

    /// <summary>
    /// "+"로 이은 보조 키와 키 하나를 읽는다. 대소문자와 순서는 가리지 않는다.
    /// 키는 영문자 하나, 숫자 하나, F1~F12다. 읽을 수 없으면 false다.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out Hotkey? hotkey)
    {
        hotkey = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        var virtualKey = 0;
        var keyName = "";
        foreach (var part in text.Split('+'))
        {
            var token = part.Trim();
            if (TryModifier(token, out var modifier))
            {
                if ((modifiers & modifier) != 0)
                {
                    return false;
                }

                modifiers |= modifier;
            }
            else if (virtualKey == 0 && TryKey(token, out virtualKey, out keyName))
            {
            }
            else
            {
                return false;
            }
        }

        if (virtualKey == 0 || (modifiers & Anchors) == 0)
        {
            return false;
        }

        var names = ModifierNames.Where(entry => (modifiers & entry.Modifier) != 0).Select(entry => entry.Name);
        hotkey = new Hotkey(modifiers, virtualKey, string.Join("+", names.Append(keyName)));
        return true;
    }

    private static bool TryModifier(string token, out HotkeyModifiers modifier)
    {
        foreach (var (candidate, name) in ModifierNames)
        {
            if (string.Equals(token, name, StringComparison.OrdinalIgnoreCase))
            {
                modifier = candidate;
                return true;
            }
        }

        modifier = HotkeyModifiers.None;
        return false;
    }

    // 영문자와 숫자의 가상 키 번호는 그 글자(대문자)의 코드와 같다.
    private static bool TryKey(string token, out int virtualKey, out string name)
    {
        virtualKey = 0;
        name = "";
        if (token.Length == 1)
        {
            var key = token[0];
            if (key is >= 'a' and <= 'z')
            {
                key = (char)(key - 'a' + 'A');
            }

            if (key is (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
            {
                virtualKey = key;
                name = key.ToString();
                return true;
            }

            return false;
        }

        if (token.Length is 2 or 3
            && token[0] is 'F' or 'f'
            && token[1] != '0'
            && int.TryParse(token.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number is >= 1 and <= FunctionKeys)
        {
            virtualKey = FirstFunctionKey + number - 1;
            name = "F" + number.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        return false;
    }
}
