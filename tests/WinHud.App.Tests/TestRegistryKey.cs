using Microsoft.Win32;

namespace WinHud.App.Tests;

/// <summary>
/// 테스트 하나가 쓰고 지우는 레지스트리 위치. 실제 시작 프로그램 위치는 건드리지 않는다.
/// </summary>
internal sealed class TestRegistryKey : IDisposable
{
    private const string Parent = @"Software\WinHUD.Tests";

    public string Path { get; } = $@"{Parent}\{Guid.NewGuid():N}";

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(Path, throwOnMissingSubKey: false);
        try
        {
            Registry.CurrentUser.DeleteSubKey(Parent, throwOnMissingSubKey: false);
        }
        catch (InvalidOperationException)
        {
            // 함께 도는 다른 테스트의 위치가 아직 남아 있다.
        }
    }
}
