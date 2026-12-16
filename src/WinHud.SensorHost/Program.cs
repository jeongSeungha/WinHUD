using System.Diagnostics;
using System.Security.Principal;
using WinHud.Core.Logging;
using WinHud.Core.Sensors;

namespace WinHud.SensorHost;

/// <summary>
/// 센서 도우미. 관리자 권한으로 돌고, 창이 없고, 결과는 로그 파일과 종료 코드로만 알린다.
/// run: 센서를 읽어 파이프로 내보낸다. 작업 스케줄러가 로그온 때 이 명령으로 시작한다.
/// install: 이 폴더의 파일을 설치 폴더로 복사하고 작업 스케줄러에 등록한 뒤 시작한다.
/// uninstall: 작업과 설치 폴더를 지운다.
/// 설정 파일을 읽지 않고 네트워크를 쓰지 않는다.
/// </summary>
internal static class Program
{
    private const string LogFolder = "logs";
    private const string LogPrefix = "sensorhost";

    private static int Main(string[] args)
    {
        var command = args.Length == 1 ? args[0] : "";
        if (command is not ("run" or "install" or "uninstall"))
        {
            return (int)ExitCode.Usage;
        }

        if (!IsElevated())
        {
            return (int)ExitCode.NotElevated;
        }

        var here = AppContext.BaseDirectory;
        var installDirectory = SensorPipe.InstallDirectory(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

        // run은 실행 파일 옆에 로그를 남긴다. 설치된 도우미라면 그곳이 설치 폴더다.
        // install과 uninstall은 어디서 돌리든 설치 폴더에 남긴다. 관리자 권한으로 사용자 폴더에 쓰지 않기 위해서다.
        var log = new FileLog(Path.Combine(command == "run" ? here : installDirectory, LogFolder), LogPrefix, TimeProvider.System);
        try
        {
            var code = command switch
            {
                "run" => Run(log),
                "install" => NewInstaller(here, installDirectory, log).Install(),
                _ => NewInstaller(here, installDirectory, log).Uninstall(),
            };
            return (int)code;
        }
        catch (Exception error)
        {
            // 설계 7절: 처리하지 못한 예외는 로그를 남기고 끝낸다. 스스로 다시 시작하지 않는다.
            log.Write($"{command}: stopped by {error.GetType().Name}: {WithoutUserFolder(error.Message)}");
            return (int)ExitCode.Crashed;
        }
    }

    // 예외 메시지에 사용자 폴더의 경로가 들어 있으면 계정 이름이 로그에 남는다. 그 부분을 바꿔 적는다.
    private static string WithoutUserFolder(string text)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return profile.Length == 0 ? text : text.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
    }

    private static ExitCode Run(FileLog log)
    {
        SensorPipeServer server;
        try
        {
            server = new SensorPipeServer(
                SensorPipe.Name,
                SensorPipe.SendInterval,
                SensorPipeServer.DefaultWriteTimeout,
                TimeProvider.System,
                log.Write);
        }
        catch (PipeNameTakenException)
        {
            // 설계 5절: 같은 이름의 파이프가 이미 있으면 시작하지 않고 로그를 남긴다.
            log.Write("run: a pipe with this name already exists; not starting");
            return ExitCode.PipeNameTaken;
        }

        using (server)
        using (var sensors = new HardwareSensors())
        {
            var first = sensors.Read();
            var pawnIo = HardwareSensors.PawnIoVersion() ?? "not installed";
            log.Write($"run: started with {first.Count} sensors ({HardwareSensors.LibraryVersion}, PawnIO {pawnIo})");
            server.RunAsync(sensors.Read, CancellationToken.None).GetAwaiter().GetResult();
        }

        return ExitCode.Ok;
    }

    private static Installer NewInstaller(string here, string installDirectory, FileLog log)
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new Installer(here, installDirectory, identity.User!.Value, RunSchtasks, log.Write, Thread.Sleep);
    }

    private static int RunSchtasks(IReadOnlyList<string> arguments)
    {
        // 이름만 주면 PATH에서 찾는다. 관리자 권한으로 엉뚱한 파일을 실행하지 않도록 전체 경로로 실행한다.
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        process.WaitForExit();
        return process.ExitCode;
    }

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
