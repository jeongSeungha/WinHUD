using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Settings;

public class HotkeyTests
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt;

    private const HotkeyModifiers Every =
        HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win;

    [Fact]
    public void The_default_is_ctrl_alt_h()
    {
        Assert.True(Hotkey.TryParse("Ctrl+Alt+H", out var hotkey));

        Assert.Equal(new Hotkey(CtrlAlt, 0x48, "Ctrl+Alt+H"), hotkey);
        Assert.Equal(Hotkey.Default, hotkey);
        Assert.Equal(HudSettings.Default.Hotkey, Hotkey.Default.Text);
    }

    [Fact]
    public void Modifier_values_match_the_windows_constants()
    {
        // RegisterHotKey의 MOD_ALT, MOD_CONTROL, MOD_SHIFT, MOD_WIN과 같은 값이라 그대로 넘긴다.
        Assert.Equal(1, (int)HotkeyModifiers.Alt);
        Assert.Equal(2, (int)HotkeyModifiers.Ctrl);
        Assert.Equal(4, (int)HotkeyModifiers.Shift);
        Assert.Equal(8, (int)HotkeyModifiers.Win);
    }

    [Theory]
    [InlineData("ctrl+alt+h")]
    [InlineData("H+ALT+CTRL")]
    [InlineData(" Ctrl + Alt + H ")]
    public void Case_order_and_spaces_do_not_matter(string text)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));

        Assert.Equal(Hotkey.Default, hotkey);
    }

    [Theory]
    [InlineData("Ctrl+A", HotkeyModifiers.Ctrl, 0x41, "Ctrl+A")]
    [InlineData("alt+z", HotkeyModifiers.Alt, 0x5A, "Alt+Z")]
    [InlineData("Win+1", HotkeyModifiers.Win, 0x31, "Win+1")]
    [InlineData("Ctrl+0", HotkeyModifiers.Ctrl, 0x30, "Ctrl+0")]
    [InlineData("Alt+9", HotkeyModifiers.Alt, 0x39, "Alt+9")]
    [InlineData("Alt+F1", HotkeyModifiers.Alt, 0x70, "Alt+F1")]
    [InlineData("ctrl+f12", HotkeyModifiers.Ctrl, 0x7B, "Ctrl+F12")]
    [InlineData("Ctrl+F", HotkeyModifiers.Ctrl, 0x46, "Ctrl+F")]
    [InlineData("Shift+Ctrl+J", HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 0x4A, "Ctrl+Shift+J")]
    [InlineData("J+Win+Shift+Alt+Ctrl", Every, 0x4A, "Ctrl+Alt+Shift+Win+J")]
    public void Letters_digits_and_function_keys_are_read(string text, HotkeyModifiers modifiers, int virtualKey, string normal)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));

        Assert.Equal(new Hotkey(modifiers, virtualKey, normal), hotkey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("H")]
    [InlineData("F5")]
    [InlineData("Shift+H")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+H+J")]
    [InlineData("Ctrl+Ctrl+H")]
    [InlineData("Ctrl+F13")]
    [InlineData("Ctrl+F0")]
    [InlineData("Ctrl+Space")]
    [InlineData("Ctrl++H")]
    [InlineData("Ctrl+Alt+H+")]
    [InlineData("+Ctrl+H")]
    [InlineData("Control+H")]
    [InlineData("Ctrl+한")]
    [InlineData("Ctrl+ı")]
    [InlineData("Ctrl-Alt-H")]
    public void Anything_else_is_refused(string? text)
    {
        Assert.False(Hotkey.TryParse(text, out var hotkey));

        Assert.Null(hotkey);
    }
}
