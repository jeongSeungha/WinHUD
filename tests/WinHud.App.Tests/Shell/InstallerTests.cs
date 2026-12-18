using WinHud.App.Shell;

namespace WinHud.App.Tests.Shell;

public sealed class InstallerTests : IDisposable
{
    private readonly TempFolder _root = new("install");
    private readonly TestRegistryKey _key = new();
    private readonly string _source;
    private readonly string _target;
    private readonly string _data;
    private readonly string _logs;
    private readonly string _installed;
    private readonly List<string> _log = new();
    private StopResult _stopResult = StopResult.NotRunning;
    private int _stops;
    private int _sleeps;
    private Action? _onSleep;

    public InstallerTests()
    {
        _source = _root.File("build");
        _target = _root.File("Local", "Programs", "WinHUD");
        _data = _root.File("Local", "WinHUD");
        _logs = Path.Combine(_data, "logs");
        _installed = Path.Combine(_target, AppPaths.ExecutableName);
        Directory.CreateDirectory(Path.Combine(_source, "runtimes", "win"));
        File.WriteAllText(Path.Combine(_source, AppPaths.ExecutableName), "new exe");
        File.WriteAllText(Path.Combine(_source, "runtimes", "win", "native.dll"), "dll");
    }

    public void Dispose()
    {
        _key.Dispose();
        _root.Dispose();
    }

    private Autostart NewAutostart() => new(_key.Path, "WinHUD");

    private Installer NewInstaller(string? source = null) =>
        new(source ?? _source, _target, _logs, NewAutostart(), StopRunning, _log.Add, Sleep);

    private StopResult StopRunning()
    {
        _stops++;
        return _stopResult;
    }

    private void Sleep(TimeSpan gap)
    {
        _sleeps++;
        _onSleep?.Invoke();
    }

    [Fact]
    public void Install_copies_the_files()
    {
        Assert.Equal(ExitCode.Ok, NewInstaller().Install());

        Assert.Equal("new exe", File.ReadAllText(_installed));
        Assert.Equal("dll", File.ReadAllText(Path.Combine(_target, "runtimes", "win", "native.dll")));
    }

    [Fact]
    public void Install_registers_the_installed_copy_to_start_at_logon()
    {
        Assert.Equal(ExitCode.Ok, NewInstaller().Install());

        Assert.Equal("\"" + _installed + "\"", NewAutostart().Command);
    }

    [Fact]
    public void Install_stops_the_running_hud_before_copying()
    {
        var copiedWhenStopped = true;
        var installer = new Installer(
            _source,
            _target,
            _logs,
            NewAutostart(),
            () =>
            {
                copiedWhenStopped = File.Exists(_installed);
                return StopResult.Stopped;
            },
            _log.Add,
            Sleep);

        Assert.Equal(ExitCode.Ok, installer.Install());

        Assert.False(copiedWhenStopped);
    }

    [Fact]
    public void Install_fails_when_the_running_hud_does_not_stop()
    {
        _stopResult = StopResult.TimedOut;

        Assert.Equal(ExitCode.StillRunning, NewInstaller().Install());

        Assert.False(Directory.Exists(_target));
        Assert.False(NewAutostart().IsEnabled);
    }

    [Fact]
    public void Install_replaces_the_files_of_an_earlier_install()
    {
        Directory.CreateDirectory(_target);
        File.WriteAllText(_installed, "old exe");

        Assert.Equal(ExitCode.Ok, NewInstaller().Install());

        Assert.Equal("new exe", File.ReadAllText(_installed));
    }

    [Fact]
    public void Install_waits_for_a_file_that_is_still_in_use()
    {
        // 방금 멈춘 HUD가 파일을 아직 쥐고 있는 상황.
        Directory.CreateDirectory(_target);
        File.WriteAllText(_installed, "old exe");
        var held = new FileStream(_installed, FileMode.Open, FileAccess.Read, FileShare.None);
        _onSleep = held.Dispose;

        Assert.Equal(ExitCode.Ok, NewInstaller().Install());

        Assert.Equal(1, _sleeps);
        Assert.Equal("new exe", File.ReadAllText(_installed));
    }

    [Fact]
    public void Install_reports_files_that_cannot_be_copied()
    {
        // 실행 파일이 놓일 자리에 폴더가 있으면 복사할 수 없다.
        Directory.CreateDirectory(_installed);

        Assert.Equal(ExitCode.CopyFailed, NewInstaller().Install());

        Assert.True(_sleeps > 0);
        Assert.False(NewAutostart().IsEnabled);
        Assert.Contains(_log, line => line.StartsWith("install: copying the files failed"));
    }

    [Fact]
    public void Install_from_the_install_folder_only_registers()
    {
        Directory.CreateDirectory(_target);
        File.WriteAllText(_installed, "installed exe");

        Assert.Equal(ExitCode.Ok, NewInstaller(_target + Path.DirectorySeparatorChar).Install());

        Assert.Equal("installed exe", File.ReadAllText(_installed));
        Assert.True(NewAutostart().IsEnabled);
    }

    [Fact]
    public void Uninstall_removes_the_files_the_logs_and_the_registration()
    {
        NewInstaller().Install();
        Directory.CreateDirectory(_logs);
        File.WriteAllText(Path.Combine(_logs, "winhud-2026-12-16.log"), "log");
        _log.Clear();
        _stops = 0;

        Assert.Equal(ExitCode.Ok, NewInstaller().Uninstall());

        Assert.Equal(1, _stops);
        Assert.False(Directory.Exists(_target));
        Assert.False(Directory.Exists(_data));
        Assert.False(NewAutostart().IsEnabled);

        // 여러 프로그램이 함께 쓰는 폴더는 비어도 남긴다.
        Assert.True(Directory.Exists(_root.File("Local", "Programs")));

        // 로그 폴더를 지운 뒤에는 로그를 쓰지 않는다. 쓰면 폴더가 다시 생긴다.
        Assert.Empty(_log);
    }

    [Fact]
    public void Uninstall_keeps_the_data_folder_when_something_else_is_in_it()
    {
        NewInstaller().Install();
        Directory.CreateDirectory(_logs);
        File.WriteAllText(Path.Combine(_data, "other.txt"), "other");

        Assert.Equal(ExitCode.Ok, NewInstaller().Uninstall());

        Assert.False(Directory.Exists(_logs));
        Assert.True(File.Exists(Path.Combine(_data, "other.txt")));
    }

    [Fact]
    public void Uninstall_from_the_install_folder_is_refused()
    {
        NewInstaller().Install();
        _stops = 0;

        Assert.Equal(ExitCode.RunFromInstallFolder, NewInstaller(_target).Uninstall());

        Assert.Equal(0, _stops);
        Assert.True(File.Exists(_installed));
        Assert.True(NewAutostart().IsEnabled);
    }

    [Fact]
    public void Uninstall_fails_when_the_running_hud_does_not_stop()
    {
        NewInstaller().Install();
        _stopResult = StopResult.TimedOut;

        Assert.Equal(ExitCode.StillRunning, NewInstaller().Uninstall());

        Assert.True(File.Exists(_installed));
        Assert.True(NewAutostart().IsEnabled);
    }

    [Fact]
    public void Uninstall_reports_a_folder_that_cannot_be_removed()
    {
        NewInstaller().Install();
        using var held = new FileStream(_installed, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Equal(ExitCode.FolderNotRemoved, NewInstaller().Uninstall());

        Assert.True(_sleeps > 0);
        Assert.Contains(_log, line => line.StartsWith("uninstall: removing the folders failed"));
    }

    [Fact]
    public void Uninstall_when_nothing_is_installed_succeeds()
    {
        Assert.Equal(ExitCode.Ok, NewInstaller().Uninstall());
    }
}
