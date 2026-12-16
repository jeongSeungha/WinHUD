namespace WinHud.Core.Sensors;

/// <summary>센서 도우미와 HUD가 함께 쓰는 이름과 값(설계 5절).</summary>
public static class SensorPipe
{
    /// <summary>파이프 이름.</summary>
    public const string Name = "WinHUD.SensorHost";

    /// <summary>도우미의 실행 파일 이름.</summary>
    public const string ExecutableName = "WinHud.SensorHost.exe";

    /// <summary>작업 스케줄러에 등록하는 작업의 이름.</summary>
    public const string TaskName = "WinHUD SensorHost";

    /// <summary>도우미가 메시지를 보내는 간격.</summary>
    public static readonly TimeSpan SendInterval = TimeSpan.FromSeconds(2);

    /// <summary>도우미를 설치하는 폴더. programFiles는 Program Files 폴더의 경로다.</summary>
    public static string InstallDirectory(string programFiles) => Path.Combine(programFiles, "WinHUD", "SensorHost");

    /// <summary>설치된 도우미의 실행 파일. HUD는 파이프의 서버가 이 파일인지 확인한다.</summary>
    public static string InstalledExecutable(string programFiles) =>
        Path.Combine(InstallDirectory(programFiles), ExecutableName);
}
