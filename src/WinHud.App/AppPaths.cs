using System.IO;

namespace WinHud.App;

/// <summary>
/// 앱이 쓰는 파일의 위치(설계 6절). roamingAppData는 %APPDATA%, localAppData는 %LOCALAPPDATA%의 경로다.
/// </summary>
internal static class AppPaths
{
    public const string ExecutableName = "WinHud.App.exe";

    private const string Folder = "WinHUD";

    /// <summary>설정 파일과 암호화한 비밀을 두는 폴더.</summary>
    public static string DataDirectory(string roamingAppData) => Path.Combine(roamingAppData, Folder);

    public static string SettingsFile(string roamingAppData) => Path.Combine(DataDirectory(roamingAppData), "settings.json");

    public static string SecretsFile(string roamingAppData) => Path.Combine(DataDirectory(roamingAppData), "secrets.dat");

    public static string LogDirectory(string localAppData) => Path.Combine(localAppData, Folder, "logs");

    /// <summary>앱을 설치하는 폴더. 사용자별 프로그램 폴더라서 관리자 권한 없이 쓴다.</summary>
    public static string InstallDirectory(string localAppData) => Path.Combine(localAppData, "Programs", Folder);

    public static string InstalledExecutable(string localAppData) => Path.Combine(InstallDirectory(localAppData), ExecutableName);
}
