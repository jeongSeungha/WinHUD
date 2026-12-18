using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace WinHud.Experiments.CalendarProbe;

/// <summary>
/// 실험에 쓸 일정 게시 주소를 DPAPI(현재 사용자)로 암호화해 레포 밖에 둔다.
/// 주소는 비밀이므로 이 클래스 밖에서는 화면이나 파일에 찍지 않는다.
/// </summary>
internal static class UrlStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "WinHUD",
        "experiment-calendar.dat");

    public static void Save(string url)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var secret = ProtectedData.Protect(Encoding.UTF8.GetBytes(url), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(FilePath, secret);
    }

    public static Uri? Load()
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        var plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser);
        return Uri.TryCreate(Encoding.UTF8.GetString(plain), UriKind.Absolute, out var uri) ? uri : null;
    }

    public static bool Clear()
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }

        File.Delete(FilePath);
        return true;
    }
}
