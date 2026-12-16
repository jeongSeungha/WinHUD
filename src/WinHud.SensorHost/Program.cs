namespace WinHud.SensorHost;

internal static class Program
{
    // 명령(run, install, uninstall)은 Task 10에서 붙인다. 그때까지는 어떤 인자에도 사용법 오류로 끝난다.
    private static int Main() => (int)ExitCode.Usage;
}
