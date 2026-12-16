namespace WinHud.App;

/// <summary>WinHUD 앱. 명령과 화면은 뒤의 작업에서 붙인다.</summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args) => (int)ExitCode.Usage;
}
