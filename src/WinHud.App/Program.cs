using System.IO;
using WinHud.App.Checks;
using WinHud.App.Settings;
using WinHud.App.Shell;
using WinHud.Core.Logging;

namespace WinHud.App;

/// <summary>
/// WinHUD 앱(05 문서 3절). 명령 없이 띄우면 HUD가 뜬다. 창이 없는 명령의 결과는 종료 코드와 로그로 알린다.
/// install: 이 폴더의 파일을 설치 폴더로 복사하고 로그온 때 시작하도록 등록한다.
/// uninstall: 등록과 설치 폴더, 로그를 지운다. 설정과 일정 주소는 남긴다.
/// stop: 돌고 있는 HUD에 끝내라고 알리고 끝날 때까지 기다린다.
/// check: HUD를 정해진 시간 동안 돌리고 본 것을 결과 파일로 남긴다. --fullscreen을 붙이면 전체 화면 HUD를 열어서 본다.
/// </summary>
internal static class Program
{
    private const string LogPrefix = "winhud";

    [STAThread]
    private static int Main(string[] args)
    {
        var command = args.Length == 0 ? "" : args[0];
        var known = args.Length == 0
            || (args.Length == 1 && command is "install" or "uninstall" or "stop")
            || command == "check";
        if (!known)
        {
            return (int)ExitCode.Usage;
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var log = new FileLog(AppPaths.LogDirectory(localAppData), LogPrefix, TimeProvider.System);
        var name = command.Length == 0 ? "hud" : command;

        // 화면 스레드 밖에서 난 예외는 여기로 온다. 로그를 남기고 같은 종료 코드로 끝낸다.
        AppDomain.CurrentDomain.UnhandledException += (_, unhandled) =>
        {
            var text = unhandled.ExceptionObject is Exception error ? ErrorText.Crash(error) : "an error that is not an exception";
            log.Write($"{name}: stopped by {text}");
            Environment.Exit((int)ExitCode.Crashed);
        };
        try
        {
            var code = command switch
            {
                "install" => NewInstaller(localAppData, log).Install(),
                "uninstall" => NewInstaller(localAppData, log).Uninstall(),
                "stop" => Stop(log),
                "check" => Check(args[1..], log),
                _ => RunHud(log),
            };
            return (int)code;
        }
        catch (Exception error)
        {
            // 개요 7절: 처리하지 못한 예외는 로그를 남기고 끝낸다. 스스로 다시 시작하지 않는다.
            log.Write($"{name}: stopped by {ErrorText.Crash(error)}");
            return (int)ExitCode.Crashed;
        }
    }

    // 같은 로그온 세션에서 HUD는 하나만 돈다.
    private static ExitCode RunHud(FileLog log)
    {
        using var instance = AppInstance.TryAcquire();
        if (instance is null)
        {
            return ExitCode.AlreadyRunning;
        }

        return NewHost(log).Run(instance.ExitRequested);
    }

    // HUD를 평소와 같은 경로로 띄워서 본다. 그래서 돌고 있는 HUD가 있으면 돌리지 않는다.
    private static ExitCode Check(string[] arguments, FileLog log)
    {
        var options = CheckOptions.Parse(
            arguments,
            Path.Combine("experiments", "results", "overlay.txt"),
            Path.Combine("experiments", "results", "fullscreen.txt"));
        if (options is null)
        {
            return ExitCode.Usage;
        }

        using var instance = AppInstance.TryAcquire();
        if (instance is null)
        {
            return ExitCode.AlreadyRunning;
        }

        var host = NewHost(log);
        return options.Fullscreen
            ? FullscreenCheckCommand.Run(options, host, instance.ExitRequested)
            : CheckCommand.Run(options, host, instance.ExitRequested);
    }

    private static HudHost NewHost(FileLog log)
    {
        var roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return new HudHost(
            AppPaths.SettingsFile(roamingAppData),
            new SecretStore(AppPaths.SecretsFile(roamingAppData)),
            TimeProvider.System,
            log.Write);
    }

    private static Installer NewInstaller(string localAppData, FileLog log) =>
        new(
            AppContext.BaseDirectory,
            AppPaths.InstallDirectory(localAppData),
            AppPaths.LogDirectory(localAppData),
            new Autostart(),
            StopRunning,
            log.Write,
            Thread.Sleep);

    private static ExitCode Stop(FileLog log)
    {
        if (StopRunning() != StopResult.TimedOut)
        {
            return ExitCode.Ok;
        }

        log.Write("stop: the running HUD did not stop");
        return ExitCode.StillRunning;
    }

    private static StopResult StopRunning() =>
        AppInstance.Stop(AppInstance.DefaultName, AppInstance.StopTimeout, Thread.Sleep);
}
