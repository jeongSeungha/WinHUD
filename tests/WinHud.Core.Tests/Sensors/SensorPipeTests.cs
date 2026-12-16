using WinHud.Core.Sensors;

namespace WinHud.Core.Tests.Sensors;

public class SensorPipeTests
{
    [Fact]
    public void Name_and_interval_match_the_design_document()
    {
        Assert.Equal("WinHUD.SensorHost", SensorPipe.Name);
        Assert.Equal(TimeSpan.FromSeconds(2), SensorPipe.SendInterval);
    }

    [Fact]
    public void Helper_is_installed_under_program_files()
    {
        Assert.Equal(
            Path.Combine(@"C:\Program Files", "WinHUD", "SensorHost"),
            SensorPipe.InstallDirectory(@"C:\Program Files"));
        Assert.Equal(
            Path.Combine(@"C:\Program Files", "WinHUD", "SensorHost", "WinHud.SensorHost.exe"),
            SensorPipe.InstalledExecutable(@"C:\Program Files"));
    }
}
