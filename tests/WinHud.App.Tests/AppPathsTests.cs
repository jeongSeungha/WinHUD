namespace WinHud.App.Tests;

public class AppPathsTests
{
    private const string Roaming = @"C:\Users\someone\AppData\Roaming";
    private const string Local = @"C:\Users\someone\AppData\Local";

    [Fact]
    public void Settings_and_secrets_are_under_roaming_app_data()
    {
        Assert.Equal(@"C:\Users\someone\AppData\Roaming\WinHUD\settings.json", AppPaths.SettingsFile(Roaming));
        Assert.Equal(@"C:\Users\someone\AppData\Roaming\WinHUD\secrets.dat", AppPaths.SecretsFile(Roaming));
    }

    [Fact]
    public void Logs_and_the_installed_app_are_under_local_app_data()
    {
        Assert.Equal(@"C:\Users\someone\AppData\Local\WinHUD\logs", AppPaths.LogDirectory(Local));
        Assert.Equal(@"C:\Users\someone\AppData\Local\Programs\WinHUD", AppPaths.InstallDirectory(Local));
        Assert.Equal(@"C:\Users\someone\AppData\Local\Programs\WinHUD\WinHud.App.exe", AppPaths.InstalledExecutable(Local));
    }
}
