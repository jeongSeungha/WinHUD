using WinHud.Core.Sensors;

namespace WinHud.SensorHost.Tests;

public sealed class InstallerTests : IDisposable
{
    private const string Sid = "S-1-5-21-1-2-3-1001";
    private const string TaskName = SensorPipe.TaskName;

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"winhud-install-{Guid.NewGuid():N}");
    private readonly string _source;
    private readonly string _parent;
    private readonly string _target;
    private readonly List<string> _calls = new();
    private readonly List<string> _log = new();

    // schtasks의 명령별 종료 코드. 적지 않은 명령은 0(성공)이다.
    // /Query는 작업이 없으면 0이 아닌 값을 낸다. 지운 뒤의 확인이 통과하도록 1로 둔다.
    private readonly Dictionary<string, int> _exitCodes = new() { ["/Query"] = 1 };
    private string? _registeredXml;
    private int _sleeps;

    public InstallerTests()
    {
        _source = Path.Combine(_root, "build");
        _parent = Path.Combine(_root, "Program Files", "WinHUD");
        _target = Path.Combine(_parent, "SensorHost");
        Directory.CreateDirectory(Path.Combine(_source, "runtimes", "win"));
        Directory.CreateDirectory(Path.Combine(_source, "logs"));
        File.WriteAllText(Path.Combine(_source, SensorPipe.ExecutableName), "new exe");
        File.WriteAllText(Path.Combine(_source, "runtimes", "win", "native.dll"), "dll");
        File.WriteAllText(Path.Combine(_source, "logs", "sensorhost-2026-12-16.log"), "log");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private Installer NewInstaller(string? source = null) =>
        new(source ?? _source, _target, Sid, Schtasks, _log.Add, _ => _sleeps++);

    private int Schtasks(IReadOnlyList<string> arguments)
    {
        _calls.Add(string.Join(' ', arguments));
        if (arguments[0] == "/Create")
        {
            // 등록하는 순간의 작업 정의를 잡아 둔다. 등록이 끝나면 파일은 지워진다.
            _registeredXml = File.ReadAllText(arguments[4]);
        }

        return _exitCodes.GetValueOrDefault(arguments[0], 0);
    }

    [Fact]
    public void Install_copies_the_files_but_not_the_logs()
    {
        Assert.Equal(ExitCode.Ok, NewInstaller().Install());

        Assert.Equal("new exe", File.ReadAllText(Path.Combine(_target, SensorPipe.ExecutableName)));
        Assert.Equal("dll", File.ReadAllText(Path.Combine(_target, "runtimes", "win", "native.dll")));
        Assert.False(Directory.Exists(Path.Combine(_target, "logs")));
    }

    [Fact]
    public void Install_replaces_the_files_of_an_earlier_install()
    {
        Directory.CreateDirectory(_target);
        File.WriteAllText(Path.Combine(_target, SensorPipe.ExecutableName), "old exe");

        Assert.Equal(ExitCode.Ok, NewInstaller().Install());

        Assert.Equal("new exe", File.ReadAllText(Path.Combine(_target, SensorPipe.ExecutableName)));
    }

    [Fact]
    public void Install_stops_the_old_helper_registers_the_task_and_starts_it()
    {
        NewInstaller().Install();

        var taskFile = Path.Combine(_target, "task.xml");
        Assert.Equal(
            new[]
            {
                $"/End /TN {TaskName}",
                $"/Create /TN {TaskName} /XML {taskFile} /F",
                $"/Run /TN {TaskName}",
            },
            _calls);
        Assert.False(File.Exists(taskFile));
    }

    [Fact]
    public void Install_registers_the_installed_executable_for_the_given_user()
    {
        NewInstaller().Install();

        Assert.Equal(TaskXml.Build(Path.Combine(_target, SensorPipe.ExecutableName), Sid), _registeredXml);
    }

    [Fact]
    public void Install_reports_files_that_cannot_be_copied()
    {
        // 실행 파일이 놓일 자리에 폴더가 있으면 복사할 수 없다.
        Directory.CreateDirectory(Path.Combine(_target, SensorPipe.ExecutableName));

        Assert.Equal(ExitCode.CopyFailed, NewInstaller().Install());

        Assert.True(_sleeps > 0);
        Assert.DoesNotContain(_calls, call => call.StartsWith("/Create"));
    }

    [Fact]
    public void Install_reports_a_registration_that_fails()
    {
        _exitCodes["/Create"] = 1;

        Assert.Equal(ExitCode.RegistrationFailed, NewInstaller().Install());

        Assert.DoesNotContain(_calls, call => call.StartsWith("/Run"));
    }

    [Fact]
    public void Install_reports_a_task_that_does_not_start()
    {
        _exitCodes["/Run"] = 1;

        Assert.Equal(ExitCode.StartFailed, NewInstaller().Install());
    }

    [Fact]
    public void Install_from_the_install_folder_only_registers_the_task()
    {
        Directory.CreateDirectory(_target);
        File.WriteAllText(Path.Combine(_target, SensorPipe.ExecutableName), "installed exe");

        Assert.Equal(ExitCode.Ok, NewInstaller(_target + Path.DirectorySeparatorChar).Install());

        Assert.Equal("installed exe", File.ReadAllText(Path.Combine(_target, SensorPipe.ExecutableName)));
        Assert.Contains(_calls, call => call.StartsWith("/Create"));
    }

    [Fact]
    public void Uninstall_removes_the_task_and_the_folder()
    {
        NewInstaller().Install();
        _calls.Clear();

        Assert.Equal(ExitCode.Ok, NewInstaller().Uninstall());

        Assert.Equal(new[] { $"/End /TN {TaskName}", $"/Delete /TN {TaskName} /F", $"/Query /TN {TaskName}" }, _calls);
        Assert.False(Directory.Exists(_parent));
        Assert.True(Directory.Exists(Path.Combine(_root, "Program Files")));
    }

    [Fact]
    public void Uninstall_keeps_the_parent_folder_when_something_else_is_in_it()
    {
        NewInstaller().Install();
        Directory.CreateDirectory(Path.Combine(_parent, "App"));

        Assert.Equal(ExitCode.Ok, NewInstaller().Uninstall());

        Assert.False(Directory.Exists(_target));
        Assert.True(Directory.Exists(Path.Combine(_parent, "App")));
    }

    [Fact]
    public void Uninstall_reports_a_task_that_is_still_registered()
    {
        NewInstaller().Install();
        _exitCodes["/Query"] = 0;

        Assert.Equal(ExitCode.TaskStillRegistered, NewInstaller().Uninstall());

        Assert.True(Directory.Exists(_target));
    }

    [Fact]
    public void Uninstall_from_the_install_folder_is_refused()
    {
        NewInstaller().Install();
        _calls.Clear();

        Assert.Equal(ExitCode.RunFromInstallFolder, NewInstaller(_target).Uninstall());

        Assert.Empty(_calls);
        Assert.True(Directory.Exists(_target));
    }

    [Fact]
    public void Uninstall_when_nothing_is_installed_succeeds()
    {
        Assert.Equal(ExitCode.Ok, NewInstaller().Uninstall());
    }
}
