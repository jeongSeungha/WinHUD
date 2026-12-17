using System.Text;
using WinHud.App.Settings;
using WinHud.Core.Settings;

namespace WinHud.App.Tests.Settings;

public sealed class SettingsFileTests : IDisposable
{
    // 주석, 한글, Windows 줄 바꿈, 끝의 쉼표가 있는 설정 파일. 형식은 compact다.
    private const string Text = "// 내 설정\r\n{\r\n  \"overlay\": { \"layout\": \"compact\", \"marginX\": 24 }, // 띠\r\n}\r\n";

    private static readonly string Edited = Text.Replace("\"compact\"", "\"tall\"");

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly TempFolder _folder = new("settings-file");
    private readonly string _path;

    public SettingsFileTests() => _path = _folder.File("WinHUD", "settings.json");

    public void Dispose() => _folder.Dispose();

    private void Write(byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllBytes(_path, bytes);
    }

    private static byte[] WithBom(Encoding encoding, string text) => encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();

    [Fact]
    public void Without_a_file_a_new_one_holds_only_the_layout()
    {
        Assert.False(Directory.Exists(Path.GetDirectoryName(_path)));

        Assert.True(SettingsFile.SetOverlayLayout(_path, OverlayLayout.Tall));

        Assert.Equal(Utf8.GetBytes("{\n  \"overlay\": {\n    \"layout\": \"tall\"\n  }\n}\n"), File.ReadAllBytes(_path));
        Assert.Equal(OverlayLayout.Tall, SettingsLoader.LoadFile(_path).Settings.Overlay.Layout);
    }

    [Fact]
    public void Only_the_value_changes_in_the_file()
    {
        Write(Utf8.GetBytes(Text));

        Assert.True(SettingsFile.SetOverlayLayout(_path, OverlayLayout.Tall));

        Assert.Equal(Utf8.GetBytes(Edited), File.ReadAllBytes(_path));

        var loaded = SettingsLoader.LoadFile(_path);
        Assert.False(loaded.FileUnreadable);
        Assert.Equal(OverlayLayout.Tall, loaded.Settings.Overlay.Layout);
        Assert.Equal(24, loaded.Settings.Overlay.MarginX);
    }

    [Fact]
    public void A_utf8_byte_order_mark_is_kept()
    {
        Write(WithBom(Encoding.UTF8, Text));

        Assert.True(SettingsFile.SetOverlayLayout(_path, OverlayLayout.Tall));

        Assert.Equal(WithBom(Encoding.UTF8, Edited), File.ReadAllBytes(_path));
        Assert.Equal(OverlayLayout.Tall, SettingsLoader.LoadFile(_path).Settings.Overlay.Layout);
    }

    [Fact]
    public void A_utf16_file_stays_utf16()
    {
        Write(WithBom(Encoding.Unicode, Text));

        Assert.True(SettingsFile.SetOverlayLayout(_path, OverlayLayout.Tall));

        Assert.Equal(WithBom(Encoding.Unicode, Edited), File.ReadAllBytes(_path));
        Assert.Equal(OverlayLayout.Tall, SettingsLoader.LoadFile(_path).Settings.Overlay.Layout);
    }

    [Fact]
    public void A_file_that_is_not_utf8_is_refused_and_left_alone()
    {
        // 주석의 한글을 예전 한글 인코딩으로 저장한 파일. BOM이 없고 UTF-8로는 읽을 수 없다.
        byte[] comment = [0xB3, 0xBB, 0x20, 0xBC, 0xB3, 0xC1, 0xA4];
        var bytes = Utf8.GetBytes("// ")
            .Concat(comment)
            .Concat(Utf8.GetBytes("\r\n{ \"overlay\": { \"layout\": \"compact\" } }\r\n"))
            .ToArray();
        Write(bytes);

        Assert.Throws<DecoderFallbackException>(() => SettingsFile.SetOverlayLayout(_path, OverlayLayout.Tall));

        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }

    [Fact]
    public void A_broken_file_is_left_alone()
    {
        var bytes = Utf8.GetBytes("{ \"overlay\": { \"layout\": \"compact\" }");
        Write(bytes);

        Assert.False(SettingsFile.SetOverlayLayout(_path, OverlayLayout.Tall));

        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }

    [Fact]
    public void A_file_held_by_another_program_is_an_io_error()
    {
        var bytes = Utf8.GetBytes(Text);
        Write(bytes);

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => SettingsFile.SetOverlayLayout(_path, OverlayLayout.Tall));
        }

        Assert.Equal(bytes, File.ReadAllBytes(_path));
    }
}
