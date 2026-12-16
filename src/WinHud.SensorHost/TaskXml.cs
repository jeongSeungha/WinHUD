using System.Xml.Linq;

namespace WinHud.SensorHost;

/// <summary>작업 스케줄러에 등록할 작업 정의를 만든다. `schtasks /Create /XML`에 넘긴다.</summary>
internal static class TaskXml
{
    private const string PrincipalId = "Author";

    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    /// <summary>
    /// userSid의 사용자가 로그온할 때 그 사용자의 세션에서 가장 높은 권한으로 executablePath를 `run` 인자와 함께 시작한다.
    /// 계정 이름 대신 SID를 적어서 이름에 어떤 글자가 들어 있어도 같은 방식으로 다룬다.
    /// </summary>
    public static string Build(string executablePath, string userSid)
    {
        var task = new XElement(
            Ns + "Task",
            new XAttribute("version", "1.2"),
            new XElement(
                Ns + "RegistrationInfo",
                new XElement(Ns + "Description", "WinHUD sensor helper. Reads temperatures and fan speeds for the HUD.")),
            new XElement(
                Ns + "Triggers",
                new XElement(
                    Ns + "LogonTrigger",
                    new XElement(Ns + "Enabled", "true"),
                    new XElement(Ns + "UserId", userSid))),
            new XElement(
                Ns + "Principals",
                new XElement(
                    Ns + "Principal",
                    new XAttribute("id", PrincipalId),
                    new XElement(Ns + "UserId", userSid),
                    new XElement(Ns + "LogonType", "InteractiveToken"),
                    new XElement(Ns + "RunLevel", "HighestAvailable"))),
            new XElement(
                Ns + "Settings",
                new XElement(Ns + "MultipleInstancesPolicy", "IgnoreNew"),
                new XElement(Ns + "DisallowStartIfOnBatteries", "false"),
                new XElement(Ns + "StopIfGoingOnBatteries", "false"),
                new XElement(Ns + "ExecutionTimeLimit", "PT0S")),
            new XElement(
                Ns + "Actions",
                new XAttribute("Context", PrincipalId),
                new XElement(
                    Ns + "Exec",
                    new XElement(Ns + "Command", executablePath),
                    new XElement(Ns + "Arguments", "run"))));

        // 파일은 UTF-16으로 저장한다(Installer). 선언도 거기에 맞춘다.
        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>" + Environment.NewLine + task;
    }
}
