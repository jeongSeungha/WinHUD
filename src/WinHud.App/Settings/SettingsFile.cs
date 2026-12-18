using System.IO;
using System.Text;
using WinHud.Core.Settings;

namespace WinHud.App.Settings;

/// <summary>
/// 설정 파일의 한 값을 고쳐 쓴다(05 문서 16절). 무엇을 어떻게 고칠지는 Core의 SettingsEditor가 정하고,
/// 여기서는 파일을 읽고 쓴다. 파일의 인코딩과 BOM은 읽은 그대로 쓴다.
/// </summary>
internal static class SettingsFile
{
    // BOM이 없는 파일은 UTF-8로 읽는다. 글자로 옮길 수 없는 바이트가 있으면 예외를 낸다.
    // 그런 파일(다른 인코딩으로 저장한 파일)을 고쳐 쓰면 한글 주석이 깨진다.
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// overlay.layout을 고쳐 썼으면 true다. 파일을 해석할 수 없어 쓰지 않았으면 false다.
    /// 파일이 없으면 그 값만 든 파일을 새로 쓴다. 읽거나 쓸 수 없으면 IOException이나 UnauthorizedAccessException이,
    /// UTF-8로 읽을 수 없으면 DecoderFallbackException이 난다.
    /// </summary>
    public static bool SetOverlayLayout(string path, OverlayLayout layout)
    {
        string? text = null;
        var encoding = StrictUtf8;
        if (File.Exists(path))
        {
            // 쓰기 전에 닫혀야 하므로 읽는 것을 이 안에서 끝낸다. BOM이 있으면 CurrentEncoding이 그 인코딩으로 바뀐다.
            using var reader = new StreamReader(path, StrictUtf8, detectEncodingFromByteOrderMarks: true);
            text = reader.ReadToEnd();
            encoding = reader.CurrentEncoding;
        }

        var edited = SettingsEditor.SetOverlayLayout(text, layout);
        if (edited is null)
        {
            return false;
        }

        // 파일이 없었으면 폴더도 없을 수 있다.
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, edited, encoding);
        return true;
    }
}
