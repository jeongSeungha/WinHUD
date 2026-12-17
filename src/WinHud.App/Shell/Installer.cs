using System.IO;
using System.Security;

namespace WinHud.App.Shell;

/// <summary>
/// 앱을 설치하고 제거한다(05 문서 3절). 사용자 폴더와 사용자의 레지스트리만 쓰므로 관리자 권한이 필요 없다.
/// 설치는 파일을 복사하고 자동 시작을 등록하는 데까지다. HUD를 띄우지는 않는다.
/// </summary>
internal sealed class Installer
{
    // 방금 멈춘 HUD의 파일이 풀릴 때까지 기다리는 한도: 250ms씩 40번, 10초.
    private const int Attempts = 40;
    private static readonly TimeSpan RetryGap = TimeSpan.FromMilliseconds(250);

    private readonly string _source;
    private readonly string _target;
    private readonly string _logs;
    private readonly Autostart _autostart;
    private readonly Func<StopResult> _stopRunning;
    private readonly Action<string> _log;
    private readonly Action<TimeSpan> _sleep;

    public Installer(
        string sourceDirectory,
        string targetDirectory,
        string logDirectory,
        Autostart autostart,
        Func<StopResult> stopRunning,
        Action<string> log,
        Action<TimeSpan> sleep)
    {
        _source = sourceDirectory;
        _target = targetDirectory;
        _logs = logDirectory;
        _autostart = autostart;
        _stopRunning = stopRunning;
        _log = log;
        _sleep = sleep;
    }

    public ExitCode Install()
    {
        // 돌고 있는 HUD를 멈춘다. 돌고 있으면 파일을 덮어쓸 수 없다.
        if (_stopRunning() == StopResult.TimedOut)
        {
            _log("install: the running HUD did not stop");
            return ExitCode.StillRunning;
        }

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

        try
        {
            _autostart.Enable(Path.Combine(_target, AppPaths.ExecutableName));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            _log($"install: registering autostart failed ({error.GetType().Name})");
            return ExitCode.RegistrationFailed;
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

        if (_stopRunning() == StopResult.TimedOut)
        {
            _log("uninstall: the running HUD did not stop");
            return ExitCode.StillRunning;
        }

        try
        {
            _autostart.Disable();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            _log($"uninstall: removing autostart failed ({error.GetType().Name})");
            return ExitCode.RegistrationFailed;
        }

        try
        {
            RemoveDirectory(_target);
            RemoveDirectory(_logs);

            // 로그 폴더의 위(WinHUD)가 비었으면 그것도 지운다. 설치 폴더의 위(Programs)는 여러 프로그램이 함께 쓰므로 남긴다.
            var data = Path.GetDirectoryName(Trim(_logs));
            if (data is not null && Directory.Exists(data) && !Directory.EnumerateFileSystemEntries(data).Any())
            {
                Directory.Delete(data);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log($"uninstall: removing the folders failed ({error.GetType().Name})");
            return ExitCode.FolderNotRemoved;
        }

        // 여기서는 로그를 쓰지 않는다. 쓰면 방금 지운 로그 폴더가 다시 생긴다.
        return ExitCode.Ok;
    }

    private static bool SameDirectory(string first, string second) =>
        string.Equals(Trim(first), Trim(second), StringComparison.OrdinalIgnoreCase);

    private static string Trim(string directory) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));

    // 이 실행 파일이 있는 폴더를 통째로 복사한다.
    private void CopyFiles()
    {
        foreach (var file in Directory.EnumerateFiles(_source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(_target, Path.GetRelativePath(_source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Retry(() => File.Copy(file, destination, overwrite: true));
        }
    }

    private void RemoveDirectory(string directory)
    {
        if (Directory.Exists(directory))
        {
            Retry(() => Directory.Delete(directory, recursive: true));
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
