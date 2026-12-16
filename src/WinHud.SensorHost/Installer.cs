using System.Text;
using WinHud.Core.Sensors;

namespace WinHud.SensorHost;

/// <summary>
/// 도우미를 설치하고 제거한다. 관리자 권한으로 돌린다.
/// 설치 폴더(Program Files 아래) 밖에는 아무것도 쓰지 않는다. 작업 정의 파일도 설치 폴더에 썼다가 지운다.
/// </summary>
internal sealed class Installer
{
    private const string LogFolder = "logs";
    private const string TaskFile = "task.xml";

    // 방금 멈춘 도우미의 파일이 풀릴 때까지 기다리는 한도: 250ms씩 40번, 10초.
    private const int Attempts = 40;
    private static readonly TimeSpan RetryGap = TimeSpan.FromMilliseconds(250);

    private readonly string _source;
    private readonly string _target;
    private readonly string _userSid;
    private readonly Func<IReadOnlyList<string>, int> _schtasks;
    private readonly Action<string> _log;
    private readonly Action<TimeSpan> _sleep;

    public Installer(
        string sourceDirectory,
        string targetDirectory,
        string userSid,
        Func<IReadOnlyList<string>, int> schtasks,
        Action<string> log,
        Action<TimeSpan> sleep)
    {
        _source = sourceDirectory;
        _target = targetDirectory;
        _userSid = userSid;
        _schtasks = schtasks;
        _log = log;
        _sleep = sleep;
    }

    public ExitCode Install()
    {
        // 돌고 있는 도우미를 멈춘다. 돌고 있으면 파일을 덮어쓸 수 없다. 등록된 작업이 없으면 실패하는데 그래도 된다.
        _schtasks(["/End", "/TN", SensorPipe.TaskName]);

        if (!SameDirectory(_source, _target))
        {
            try
            {
                CopyFiles();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _log($"install: copying the files failed ({error.GetType().Name})");
                return ExitCode.CopyFailed;
            }
        }

        var taskFile = Path.Combine(_target, TaskFile);
        File.WriteAllText(taskFile, TaskXml.Build(Path.Combine(_target, SensorPipe.ExecutableName), _userSid), Encoding.Unicode);
        int created;
        try
        {
            created = _schtasks(["/Create", "/TN", SensorPipe.TaskName, "/XML", taskFile, "/F"]);
        }
        finally
        {
            File.Delete(taskFile);
        }

        if (created != 0)
        {
            _log($"install: registering the task failed (schtasks exit code {created})");
            return ExitCode.RegistrationFailed;
        }

        var started = _schtasks(["/Run", "/TN", SensorPipe.TaskName]);
        if (started != 0)
        {
            _log($"install: starting the task failed (schtasks exit code {started})");
            return ExitCode.StartFailed;
        }

        _log("install: done");
        return ExitCode.Ok;
    }

    public ExitCode Uninstall()
    {
        if (SameDirectory(_source, _target))
        {
            _log("uninstall: run it from the build output; the installed copy cannot remove itself");
            return ExitCode.RunFromInstallFolder;
        }

        // 작업이 없으면 둘 다 실패하는데 그래도 된다. 없어졌는지는 바로 아래에서 확인한다.
        _schtasks(["/End", "/TN", SensorPipe.TaskName]);
        _schtasks(["/Delete", "/TN", SensorPipe.TaskName, "/F"]);
        if (_schtasks(["/Query", "/TN", SensorPipe.TaskName]) == 0)
        {
            _log("uninstall: the task is still registered");
            return ExitCode.TaskStillRegistered;
        }

        try
        {
            if (Directory.Exists(_target))
            {
                Retry(() => Directory.Delete(_target, recursive: true));
            }

            // 설치 폴더의 위(WinHUD)가 비었으면 그것도 지운다.
            var parent = Path.GetDirectoryName(Trim(_target));
            if (parent is not null && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
            {
                Directory.Delete(parent);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log($"uninstall: removing the folder failed ({error.GetType().Name})");
            return ExitCode.FolderNotRemoved;
        }

        return ExitCode.Ok;
    }

    private static bool SameDirectory(string first, string second) =>
        string.Equals(Trim(first), Trim(second), StringComparison.OrdinalIgnoreCase);

    private static string Trim(string directory) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));

    // 이 실행 파일이 있는 폴더를 통째로 복사한다. 로그 폴더는 뺀다.
    private void CopyFiles()
    {
        foreach (var file in Directory.EnumerateFiles(_source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(_source, file);
            if (relative.StartsWith(LogFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var destination = Path.Combine(_target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Retry(() => File.Copy(file, destination, overwrite: true));
        }
    }

    private void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception error) when ((error is IOException or UnauthorizedAccessException) && attempt < Attempts)
            {
                _sleep(RetryGap);
            }
        }
    }
}
