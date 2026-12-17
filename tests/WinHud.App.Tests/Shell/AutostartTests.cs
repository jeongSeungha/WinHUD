using Microsoft.Win32;
using WinHud.App.Shell;

namespace WinHud.App.Tests.Shell;

public sealed class AutostartTests : IDisposable
{
    private const string Executable = @"C:\Users\someone\AppData\Local\Programs\WinHUD\WinHud.App.exe";

    private readonly TestRegistryKey _key = new();

    public void Dispose() => _key.Dispose();

    private Autostart NewAutostart() => new(_key.Path, "WinHUD");

    [Fact]
    public void The_default_location_is_the_run_key_of_the_current_user()
    {
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", Autostart.RunKeyPath);
        Assert.Equal("WinHUD", Autostart.DefaultValueName);
    }

    [Fact]
    public void Nothing_is_registered_at_first()
    {
        Assert.False(NewAutostart().IsEnabled);
        Assert.Null(NewAutostart().Command);
    }

    [Fact]
    public void Enabling_registers_the_quoted_path()
    {
        NewAutostart().Enable(Executable);

        Assert.True(NewAutostart().IsEnabled);
        Assert.Equal("\"" + Executable + "\"", NewAutostart().Command);

        using var key = Registry.CurrentUser.OpenSubKey(_key.Path)!;
        Assert.Equal(RegistryValueKind.String, key.GetValueKind("WinHUD"));
    }

    [Fact]
    public void Enabling_again_replaces_the_path()
    {
        NewAutostart().Enable(@"C:\old\WinHud.App.exe");

        NewAutostart().Enable(Executable);

        Assert.Equal("\"" + Executable + "\"", NewAutostart().Command);
    }

    [Fact]
    public void Disabling_removes_only_our_value()
    {
        NewAutostart().Enable(Executable);
        using (var key = Registry.CurrentUser.CreateSubKey(_key.Path))
        {
            key.SetValue("Other", "other.exe");
        }

        NewAutostart().Disable();

        Assert.False(NewAutostart().IsEnabled);
        using var after = Registry.CurrentUser.OpenSubKey(_key.Path)!;
        Assert.Equal("other.exe", after.GetValue("Other"));
    }

    [Fact]
    public void Disabling_when_nothing_is_registered_does_nothing()
    {
        NewAutostart().Disable();

        Assert.False(NewAutostart().IsEnabled);
    }
}
