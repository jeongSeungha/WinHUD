using System.Text.Json;
using Microsoft.Extensions.AI;

namespace WinHud.Experiments.Assistant.Chat;

/// <summary>
/// 실험에 쓰는 도구 일곱 개(문서 08 5절). 설계 07의 세 묶음에서 골랐다.
/// 실제로는 아무것도 하지 않고 지어낸 값을 돌려준다.
/// 결과는 문자열, 정수, 실수, 참거짓, 목록, 사전만 쓴다. 두 형식이 모두 적을 수 있는 값이다.
/// </summary>
internal static class FakeTools
{
    public const string ReadMetrics = "read_metrics";
    public const string ListProcesses = "list_processes";
    public const string ReadAgenda = "read_agenda";
    public const string ReadMedia = "read_media";
    public const string OpenApp = "open_app";
    public const string SetVolume = "set_volume";
    public const string Remember = "remember";

    private const string NoArguments = """{"type":"object","properties":{}}""";

    public static IReadOnlyList<AIFunctionDeclaration> All { get; } = new[]
    {
        Declare(ReadMetrics, "CPU, 그래픽카드, 메모리, 네트워크의 현재 수치와 온도를 읽는다.", NoArguments),
        Declare(ListProcesses, "CPU를 많이 쓰는 프로세스를 읽는다.", NoArguments),
        Declare(ReadAgenda, "오늘 남은 일정을 읽는다.", NoArguments),
        Declare(ReadMedia, "지금 재생 중인 음악이나 영상을 읽는다.", NoArguments),
        Declare(
            OpenApp,
            "허용된 앱 하나를 연다.",
            """{"type":"object","properties":{"name":{"type":"string","description":"열 앱의 이름","enum":["메모장","계산기","브라우저","음악"]}},"required":["name"]}"""),
        Declare(
            SetVolume,
            "PC의 음량을 정한다.",
            """{"type":"object","properties":{"percent":{"type":"integer","description":"0부터 100까지의 음량"}},"required":["percent"]}"""),
        Declare(
            Remember,
            "사용자에 대해 기억할 한 문장을 기억 파일에 적는다.",
            """{"type":"object","properties":{"text":{"type":"string","description":"기억할 한 문장"}},"required":["text"]}"""),
    };

    public static List<AITool> AsTools() => All.Cast<AITool>().ToList();

    public static object Run(string name, IReadOnlyDictionary<string, object?> arguments, FakePc pc) => name switch
    {
        ReadMetrics => new Dictionary<string, object?>
        {
            ["cpu_percent"] = 37,
            ["cpu_temperature_c"] = 71,
            ["gpu_percent"] = 62,
            ["gpu_temperature_c"] = 58,
            ["memory_used_gb"] = 18.4,
            ["memory_total_gb"] = 32,
            ["download_mbps"] = 12.5,
            ["upload_mbps"] = 1.2,
        },
        ListProcesses => new Dictionary<string, object?>
        {
            ["top_by_cpu"] = new List<object?>
            {
                Process("HandBrake", 41.5),
                Process("Chrome", 8.2),
                Process("Discord", 2.1),
            },
        },
        ReadAgenda => new Dictionary<string, object?>
        {
            ["events"] = new List<object?>
            {
                new Dictionary<string, object?> { ["time"] = "14:00", ["title"] = pc.FirstEventTitle },
                new Dictionary<string, object?> { ["time"] = "19:30", ["title"] = "헬스장" },
            },
        },
        ReadMedia => new Dictionary<string, object?>
        {
            ["state"] = "playing",
            ["title"] = pc.MediaTitle,
            ["artist"] = "Example Band",
        },
        OpenApp => new Dictionary<string, object?> { ["ok"] = true, ["name"] = arguments.GetValueOrDefault("name") },
        SetVolume => new Dictionary<string, object?> { ["ok"] = true, ["percent"] = arguments.GetValueOrDefault("percent") },
        Remember => new Dictionary<string, object?> { ["ok"] = true },
        _ => new Dictionary<string, object?> { ["error"] = "unknown tool" },
    };

    private static Dictionary<string, object?> Process(string name, double cpu) =>
        new() { ["name"] = name, ["cpu_percent"] = cpu };

    private static AIFunctionDeclaration Declare(string name, string description, string schema)
    {
        using var document = JsonDocument.Parse(schema);
        return AIFunctionFactory.CreateDeclaration(name, description, document.RootElement.Clone());
    }
}
