using System.Xml.Linq;

namespace WinHud.SensorHost.Tests;

public class TaskXmlTests
{
    private const string Exe = @"C:\Program Files\WinHUD\SensorHost\WinHud.SensorHost.exe";
    private const string Sid = "S-1-5-21-1-2-3-1001";

    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    private static XElement Root(string exe = Exe) => XDocument.Parse(TaskXml.Build(exe, Sid)).Root!;

    private static string Text(XElement parent, params string[] path)
    {
        var element = parent;
        foreach (var name in path)
        {
            element = element.Element(Ns + name)!;
        }

        return element.Value;
    }

    [Fact]
    public void Document_is_a_task_definition_declared_as_utf16()
    {
        var xml = TaskXml.Build(Exe, Sid);

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-16\"?>", xml);
        Assert.Equal(Ns + "Task", Root().Name);
        Assert.Equal("1.2", Root().Attribute("version")!.Value);
    }

    [Fact]
    public void Task_starts_at_logon_of_the_given_user()
    {
        var trigger = Assert.Single(Root().Element(Ns + "Triggers")!.Elements());

        Assert.Equal(Ns + "LogonTrigger", trigger.Name);
        Assert.Equal("true", Text(trigger, "Enabled"));
        Assert.Equal(Sid, Text(trigger, "UserId"));
    }

    [Fact]
    public void Task_runs_elevated_in_the_users_own_session()
    {
        var principal = Assert.Single(Root().Element(Ns + "Principals")!.Elements());

        Assert.Equal(Sid, Text(principal, "UserId"));
        Assert.Equal("InteractiveToken", Text(principal, "LogonType"));
        Assert.Equal("HighestAvailable", Text(principal, "RunLevel"));
        Assert.Equal(principal.Attribute("id")!.Value, Root().Element(Ns + "Actions")!.Attribute("Context")!.Value);
    }

    [Fact]
    public void Task_runs_the_executable_with_the_run_argument()
    {
        var action = Assert.Single(Root().Element(Ns + "Actions")!.Elements());

        Assert.Equal(Ns + "Exec", action.Name);
        Assert.Equal(Exe, Text(action, "Command"));
        Assert.Equal("run", Text(action, "Arguments"));
    }

    [Fact]
    public void Task_is_not_stopped_by_a_time_limit_or_battery_power()
    {
        var settings = Root().Element(Ns + "Settings")!;

        Assert.Equal("PT0S", Text(settings, "ExecutionTimeLimit"));
        Assert.Equal("false", Text(settings, "DisallowStartIfOnBatteries"));
        Assert.Equal("false", Text(settings, "StopIfGoingOnBatteries"));
        Assert.Equal("IgnoreNew", Text(settings, "MultipleInstancesPolicy"));
    }

    [Fact]
    public void A_path_with_special_characters_stays_valid_xml()
    {
        const string odd = @"C:\R&D <test>\WinHud.SensorHost.exe";

        Assert.Equal(odd, Text(Root(odd), "Actions", "Exec", "Command"));
    }
}
