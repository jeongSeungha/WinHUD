using Microsoft.Win32;

namespace WinHud.App.Shell;

/// <summary>
/// 로그온 때 HUD가 시작하도록 현재 사용자의 시작 프로그램에 등록한다(05 문서 3절).
/// 사용자별 위치라서 관리자 권한이 필요 없다.
/// </summary>
internal sealed class Autostart
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string DefaultValueName = "WinHUD";

    private readonly string _keyPath;
    private readonly string _valueName;

    /// <summary>테스트는 실제 시작 프로그램 위치가 아닌 곳을 준다.</summary>
    public Autostart(string keyPath = RunKeyPath, string valueName = DefaultValueName)
    {
        _keyPath = keyPath;
        _valueName = valueName;
    }

    /// <summary>등록된 명령줄. 등록되어 있지 않으면 null이다.</summary>
    public string? Command
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
            return key?.GetValue(_valueName) as string;
        }
    }

    public bool IsEnabled => Command is not null;

    /// <summary>executablePath의 실행 파일을 등록한다. 이미 등록되어 있으면 바꿔 쓴다.</summary>
    public void Enable(string executablePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_keyPath);
        key.SetValue(_valueName, CommandFor(executablePath), RegistryValueKind.String);
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_keyPath, writable: true);
        key?.DeleteValue(_valueName, throwOnMissingValue: false);
    }

    /// <summary>경로에 빈칸이 있어도 한 덩어리로 읽히도록 따옴표로 감싼다.</summary>
    public static string CommandFor(string executablePath) => "\"" + executablePath + "\"";
}
