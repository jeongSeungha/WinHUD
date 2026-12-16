# PC 실험 구현 계획 (계획 2/4)

> **For agentic workers:** REQUIRED SUB-SKILL: Use community-skills:subagent-driven-development (recommended) or community-skills:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 설계 9절의 실험 세 가지를 돌릴 시제품을 만들고, Windows PC에서 돌린 결과를 레포에 기록해 설계를 확정한다.

**Architecture:** 실험 시제품은 `experiments/` 아래의 실행 파일 하나(`WinHud.Experiments`)이고 명령 이름으로 실험을 고른다. 통과 판정에 쓰는 계산(프레임 통계, 센서 판정, 반영 대기)은 화면이나 장치와 분리해 자동 빌드에서 테스트한다. 시제품은 결과를 `experiments/results/`의 글 파일로 남기고, PC의 Claude 세션이 그 파일을 커밋한다.

**Tech Stack:** C#, .NET 10(`net10.0-windows`), WPF(XAML 없이 코드로만), LibreHardwareMonitorLib 0.9.6, PawnIO 2.2.0, xUnit 2.9.3, GitHub Actions(windows-latest)

**Spec:** [docs/design.md](../design.md) 9절 "구현 전에 PC에서 할 실험"

## 전체 계획에서의 위치

| 계획 | 내용 | 상태 |
|---|---|---|
| 1 | 기반과 Core | 구현됨 (PR 1) |
| 2 | PC 실험 시제품 세 가지 (이 문서) | 작성됨 |
| 3 | Windows 수집기와 센서 도우미 | 이 계획의 결과를 보고 작성 |
| 4 | 화면과 앱: WPF 창, 단축키, 트레이, 로그, 일정 주소 저장 | 이 계획의 결과를 보고 작성 |

## 이 문서의 세 부분

| 부분 | 누가 | 어디서 | 작업 |
|---|---|---|---|
| A | Mac의 Claude 세션 | Mac. 확인은 GitHub 자동 빌드 | 1~5: 시제품 작성 |
| B | PC의 Claude 세션 | 실제 Windows PC (가상 머신 아님) | 6~9: 준비, 실험 세 가지, 결과 커밋 |
| C | Mac의 Claude 세션 | Mac | 10: 결과를 설계에 반영, PR |

B 부분은 PC의 세션이 이 문서만 읽고 할 수 있게 썼다. PC의 세션은 "B 부분" 절부터 읽으면 된다.

## Global Constraints

- 브랜치: PR 1이 `develop`에 병합된 뒤 `develop`에서 `feature/pc-experiments`를 만든다. 끝나면 `develop`으로 PR을 올린다. 병합은 사용자가 한다.
- 커밋 메시지는 `type(scope): subject` 한 줄, 영어, 본문과 Co-Authored-By 없음. 이 문서에 적힌 메시지를 그대로 쓴다. 이 문서에 없는 커밋을 하게 되면 메시지를 사용자에게 보여주고 승인받는다.
- Mac에는 .NET을 설치하지 않는다. A 부분의 확인은 푸시한 뒤 `scripts/ci-wait.sh`로 한다.
- 실험은 가상 머신이 아니라 실제 PC에서 돌린다. 센서와 GPU는 가상 머신에서 의미가 없다.
- 일정 게시 주소는 비밀이다. 화면, 결과 파일, 로그, 커밋, 대화에 나오면 안 된다. 사용자만 입력하고, Claude 세션은 그 값을 읽거나 출력하지 않는다. 일정 제목도 결과에 넣지 않는다(실험용으로 만든 제목 `WinHUD-TEST-…`만 예외).
- 사용자가 직접 해야 하는 일: .NET SDK 설치, PawnIO 설치, 관리자 승인 창에서 "예", Outlook에서 캘린더 게시와 일정 만들기, 일정 주소 입력.
- 통과 기준(설계 9절): 실험 1은 60프레임 유지, 실험 2는 CPU 온도와 팬 속도가 읽힘, 실험 3은 30분 안에 반영.
- 테스트 이름은 영어, 화면에 나오는 안내는 한국어.

## 파일 구조

```
experiments/
  WinHud.Experiments/
    WinHud.Experiments.csproj
    Program.cs                    진입점
    Commands.cs                   명령 이름 → 실험
    Options.cs                    명령줄 옵션 읽기
    ProbeReport.cs                결과 파일 형식
    RenderProbe/FrameStats.cs     프레임 통계와 통과 판정
    RenderProbe/DisplayInfo.cs    모니터 해상도와 주사율
    RenderProbe/ProbeWindow.cs    전체 화면 창과 효과
    RenderProbe/RenderCommand.cs  실험 1
    SensorProbe/SensorVerdict.cs  센서 통과 판정
    SensorProbe/SensorsCommand.cs 실험 2
    CalendarProbe/PublishWatch.cs 반영될 때까지 주기적으로 확인
    CalendarProbe/UrlStore.cs     일정 주소를 암호화해 보관
    CalendarProbe/CalendarCommand.cs 실험 3
  WinHud.Experiments.Tests/
    WinHud.Experiments.Tests.csproj
    ProbeReportTests.cs, OptionsTests.cs, CommandsTests.cs
    FrameStatsTests.cs, SensorVerdictTests.cs, PublishWatchTests.cs
  results/                        PC에서 나온 결과 (render.txt, sensors.txt, calendar-1.txt, calendar-2.txt)
```

고치는 파일: `WinHud.slnx`, `.github/workflows/build.yml`, `docs/design.md`

시제품의 종료 코드: 0은 통과, 1은 끝까지 돌았지만 기준 미달, 2는 명령이나 준비가 잘못됨, 3은 도중에 멈춤.

## 시작 전 준비 (Mac)

- [ ] **PR 1 병합 확인과 브랜치 만들기**

```bash
cd /Users/n22602016/project/WinHUD
gh pr view 1 --json state --jq .state
```

Expected: `MERGED`. `OPEN`이면 여기서 멈추고 사용자에게 병합을 요청한다.

```bash
git switch develop
git pull --ff-only
git switch -c feature/pc-experiments
```

- [ ] **설계 문서의 센서 드라이버 설명 고치기**

설계는 LibreHardwareMonitorLib 0.9.6에서 PawnIO와 HAWK를 설정으로 고를 수 있다고 적었지만, 0.9.6에는 PawnIO만 있다. HAWK를 고르는 `HardwareDriver.Kind`는 0.9.7 시험판(2026-12-15 기준 최신 `0.9.7-pre794`)에만 있고 정식판은 아직 없다. `docs/design.md`의 세 군데를 바꾼다. 항목마다 첫 번째 블록이 지금의 글이고 두 번째 블록이 바꾼 뒤의 글이다.

5절 "센서 드라이버"의 두 줄:
```
- `LibreHardwareMonitorLib` 0.9.6을 쓴다. 이 버전은 Defender가 차단하던 WinRing0를 쓰지 않는다.
- 드라이버는 PawnIO를 기본으로 하고 설정으로 HAWK로 바꿀 수 있게 한다. PawnIO는 PC에 한 번 설치해야 한다.
```
```
- `LibreHardwareMonitorLib` 0.9.6을 쓴다. 이 버전은 Defender가 차단하던 WinRing0를 쓰지 않고 PawnIO 드라이버만 쓴다. PawnIO는 PC에 한 번 설치해야 한다.
- HAWK 드라이버는 0.9.7 시험판부터 들어 있고 2026-12-15 기준 정식판은 없다. 9절의 실험에서 PawnIO로 읽히지 않을 때만 시험판으로 올려 다시 해 본다. `sensor.driver` 설정은 그 경우에 쓴다.
```

6절 설정 항목 표의 `sensor.driver` 줄:
```
| `sensor.driver` | `pawnio` | 센서 드라이버(`pawnio`, `hawk`) |
```
```
| `sensor.driver` | `pawnio` | 센서 드라이버(`pawnio`, `hawk`). `hawk`는 라이브러리를 0.9.7 시험판 이상으로 올렸을 때만 동작한다 |
```

9절 표의 두 번째 줄:
```
| PawnIO를 설치하고 도우미 시제품으로 센서를 읽는다 | CPU 온도와 팬 속도가 읽힌다 | HAWK 드라이버로 다시 해 본다. 그래도 안 되면 1단계에서 온도·팬을 뺀다 |
```
```
| PawnIO를 설치하고 도우미 시제품으로 센서를 읽는다 | CPU 온도와 팬 속도가 읽힌다 | 라이브러리를 0.9.7 시험판으로 올려 HAWK 드라이버로 다시 해 본다. 그래도 안 되면 1단계에서 온도·팬을 뺀다 |
```

```bash
git add docs/design.md
git commit -m "docs(design): correct sensor driver availability by library version"
```

- [ ] **이 계획 문서 커밋**

```bash
git add docs/plans/02-experiments.md
git commit -m "docs(plan): add PC experiments plan"
```

---

# A 부분: 시제품 작성 (Mac)

### Task 1: 실험 프로젝트 뼈대, 결과 파일, 명령 표

**Files:**
- Create: `experiments/WinHud.Experiments/WinHud.Experiments.csproj`, `Program.cs`, `Commands.cs`, `Options.cs`, `ProbeReport.cs`
- Create: `experiments/WinHud.Experiments.Tests/WinHud.Experiments.Tests.csproj`
- Modify: `WinHud.slnx`
- Test: `experiments/WinHud.Experiments.Tests/ProbeReportTests.cs`, `OptionsTests.cs`, `CommandsTests.cs`

**Interfaces:**
- Consumes: 없음
- Produces:
  - `static class Commands`: 상수 `Ok = 0`, `NotMet = 1`, `UsageError = 2`, `Crashed = 3`, `static int Run(string[] args, TextWriter output)`. 명령은 `Func<string[], int>`이고 이름 뒤의 인자만 받는다.
  - `static class Options`: `bool Has(string[] args, string name)`, `string? Value(string[] args, string name)`, `int Int(string[] args, string name, int fallback)`
  - `sealed class ProbeReport(string experiment, DateTimeOffset time)`: `void Add(string key, string value)`, `void Add(string key, double value, string format = "0.00")`, `string ToText()`(한 줄에 `key: value`, 줄 끝은 `\n`), `void Save(string path)`(폴더를 만들고 BOM 없는 UTF-8로 쓴다)

WPF 프로젝트에서는 `System.IO`와 `System.Net.Http`가 자동으로 들어오지 않으므로 필요한 파일에 `using`을 직접 적는다.

- [ ] **Step 1: 프로젝트 파일과 진입점 작성**

`experiments/WinHud.Experiments/WinHud.Experiments.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <RootNamespace>WinHud.Experiments</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/WinHud.Core/WinHud.Core.csproj" />
  </ItemGroup>
</Project>
```

`experiments/WinHud.Experiments.Tests/WinHud.Experiments.Tests.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <RootNamespace>WinHud.Experiments.Tests</RootNamespace>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.11.1" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../WinHud.Experiments/WinHud.Experiments.csproj" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
</Project>
```

`WinHud.slnx` 전체를 다음으로 바꾼다.
```xml
<Solution>
  <Folder Name="/experiments/">
    <Project Path="experiments/WinHud.Experiments/WinHud.Experiments.csproj" />
    <Project Path="experiments/WinHud.Experiments.Tests/WinHud.Experiments.Tests.csproj" />
  </Folder>
  <Folder Name="/src/">
    <Project Path="src/WinHud.Core/WinHud.Core.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj" />
  </Folder>
</Solution>
```

`experiments/WinHud.Experiments/Program.cs`
```csharp
using System.Text;

namespace WinHud.Experiments;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            return Commands.Run(args, Console.Out);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("error: " + ex);
            return Commands.Crashed;
        }
    }
}
```

- [ ] **Step 2: 실패하는 테스트 작성**

`experiments/WinHud.Experiments.Tests/ProbeReportTests.cs`
```csharp
using System.Globalization;
using System.Text;

namespace WinHud.Experiments.Tests;

public class ProbeReportTests
{
    private static readonly DateTimeOffset Time = new(2026, 12, 15, 21, 3, 11, TimeSpan.FromHours(9));

    [Fact]
    public void Report_starts_with_the_experiment_and_time()
    {
        var report = new ProbeReport("render", Time);
        report.Add("verdict", "PASS");

        Assert.Equal("experiment: render\ntime: 2026-12-15T21:03:11+09:00\nverdict: PASS\n", report.ToText());
    }

    [Fact]
    public void Numbers_use_a_decimal_point_in_any_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var report = new ProbeReport("render", Time);
            report.Add("averageFps", 59.94);
            report.Add("frames", 1200.0, "0");

            Assert.EndsWith("averageFps: 59.94\nframes: 1200\n", report.ToText());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Save_creates_the_folder_and_writes_utf8_without_a_byte_order_mark()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"winhud-probe-{Guid.NewGuid():N}");
        var path = Path.Combine(folder, "results", "render.txt");
        try
        {
            var report = new ProbeReport("render", Time);
            report.Add("note", "한글");
            report.Save(path);

            var bytes = File.ReadAllBytes(path);
            Assert.Equal((byte)'e', bytes[0]);
            Assert.Equal(report.ToText(), Encoding.UTF8.GetString(bytes));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
```

`experiments/WinHud.Experiments.Tests/OptionsTests.cs`
```csharp
namespace WinHud.Experiments.Tests;

public class OptionsTests
{
    private static readonly string[] Args = { "--smoke", "--out", "a.txt", "--samples", "7", "--bad", "x" };

    [Fact]
    public void Value_returns_the_argument_after_the_name()
    {
        Assert.Equal("a.txt", Options.Value(Args, "--out"));
    }

    [Theory]
    [InlineData("--missing")]
    [InlineData("x")]
    public void Value_is_missing_when_the_name_is_absent_or_last(string name)
    {
        Assert.Null(Options.Value(Args, name));
    }

    [Theory]
    [InlineData("--samples", 7)]
    [InlineData("--missing", 5)]
    [InlineData("--bad", 5)]
    public void Int_parses_the_value_or_falls_back(string name, int expected)
    {
        Assert.Equal(expected, Options.Int(Args, name, 5));
    }

    [Fact]
    public void Has_reports_whether_the_name_is_present()
    {
        Assert.True(Options.Has(Args, "--smoke"));
        Assert.False(Options.Has(Args, "--nope"));
    }
}
```

`experiments/WinHud.Experiments.Tests/CommandsTests.cs`
```csharp
namespace WinHud.Experiments.Tests;

public class CommandsTests
{
    [Fact]
    public void No_arguments_prints_usage_and_reports_a_usage_error()
    {
        var output = new StringWriter();

        var code = Commands.Run(Array.Empty<string>(), output);

        Assert.Equal(Commands.UsageError, code);
        Assert.StartsWith("usage: WinHud.Experiments", output.ToString());
    }

    [Fact]
    public void Unknown_command_prints_usage_and_reports_a_usage_error()
    {
        var output = new StringWriter();

        var code = Commands.Run(new[] { "nope" }, output);

        Assert.Equal(Commands.UsageError, code);
        Assert.StartsWith("usage: WinHud.Experiments", output.ToString());
    }
}
```

- [ ] **Step 3: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add WinHud.slnx experiments
git commit -m "test(experiments): add experiment projects and report tests"
git push -u origin feature/pc-experiments
scripts/ci-wait.sh
```

Expected: 실패. Build 단계에서 `error CS0103: The name 'Commands' does not exist in the current context`가 나온다. Restore 단계가 실패하면 프로젝트 파일의 오류이므로 그것부터 고친다.

- [ ] **Step 4: 구현**

`experiments/WinHud.Experiments/Commands.cs`
```csharp
using System.IO;

namespace WinHud.Experiments;

/// <summary>명령 이름을 실험 시제품에 연결한다.</summary>
public static class Commands
{
    /// <summary>통과 기준을 만족했다.</summary>
    public const int Ok = 0;

    /// <summary>끝까지 돌았지만 통과 기준에 못 미쳤다.</summary>
    public const int NotMet = 1;

    /// <summary>명령이나 준비가 잘못됐다.</summary>
    public const int UsageError = 2;

    /// <summary>도중에 멈췄다.</summary>
    public const int Crashed = 3;

    private static readonly Dictionary<string, Func<string[], int>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
    };

    public static int Run(string[] args, TextWriter output)
    {
        if (args.Length == 0 || !Table.TryGetValue(args[0], out var command))
        {
            output.WriteLine("usage: WinHud.Experiments <" + string.Join("|", Table.Keys.Order()) + "> [options]");
            return UsageError;
        }

        return command(args[1..]);
    }
}
```

`experiments/WinHud.Experiments/Options.cs`
```csharp
using System.Globalization;

namespace WinHud.Experiments;

/// <summary>명령줄에서 `--이름 값` 모양의 옵션을 읽는다.</summary>
public static class Options
{
    public static bool Has(string[] args, string name) => Array.IndexOf(args, name) >= 0;

    public static string? Value(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    public static int Int(string[] args, string name, int fallback) =>
        int.TryParse(Value(args, name), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : fallback;
}
```

`experiments/WinHud.Experiments/ProbeReport.cs`
```csharp
using System.Globalization;
using System.IO;
using System.Text;

namespace WinHud.Experiments;

/// <summary>실험 결과를 한 줄에 `이름: 값` 하나씩 적는 글 파일로 남긴다.</summary>
public sealed class ProbeReport
{
    private readonly List<KeyValuePair<string, string>> _lines = new();

    public ProbeReport(string experiment, DateTimeOffset time)
    {
        Add("experiment", experiment);
        Add("time", time.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
    }

    public void Add(string key, string value) => _lines.Add(new KeyValuePair<string, string>(key, value));

    public void Add(string key, double value, string format = "0.00") =>
        Add(key, value.ToString(format, CultureInfo.InvariantCulture));

    public string ToText()
    {
        var text = new StringBuilder();
        foreach (var line in _lines)
        {
            text.Append(line.Key).Append(": ").Append(line.Value).Append('\n');
        }

        return text.ToString();
    }

    public void Save(string path)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, ToText(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
```

- [ ] **Step 5: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add experiments/WinHud.Experiments
git commit -m "feat(experiments): add probe report, options and command table"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트는 `WinHud.Core.Tests` 143개, `WinHud.Experiments.Tests` 12개.

---

### Task 2: 프레임 통계

**Files:**
- Create: `experiments/WinHud.Experiments/RenderProbe/FrameStats.cs`
- Test: `experiments/WinHud.Experiments.Tests/FrameStatsTests.cs`

**Interfaces:**
- Consumes: 없음
- Produces: `WinHud.Experiments.RenderProbe.FrameStats` (record)
  - `FrameStats(int Frames, double Seconds, double AverageFps, double P99IntervalMs, double MaxIntervalMs, double SlowFramePercent)`
  - `static FrameStats From(IReadOnlyList<TimeSpan> timestamps)`: 프레임이 그려진 시각의 목록에서 계산한다
  - `bool Passes`: 평균 58프레임 이상이고, 25ms보다 긴 프레임이 1% 이하일 때 참
  - 상수 `SlowIntervalMs = 25.0`, `MinAverageFps = 58.0`, `MaxSlowFramePercent = 1.0`

설계의 "60프레임 유지"를 숫자로 옮긴 기준이다. 평균은 측정 오차를 감안해 58로 잡았고, 프레임 하나가 60프레임 간격(16.7ms)의 1.5배인 25ms를 넘으면 느린 프레임으로 센다.

- [ ] **Step 1: 실패하는 테스트 작성**

`experiments/WinHud.Experiments.Tests/FrameStatsTests.cs`
```csharp
using WinHud.Experiments.RenderProbe;

namespace WinHud.Experiments.Tests;

public class FrameStatsTests
{
    private static List<TimeSpan> Timeline(IEnumerable<double> intervalsMs)
    {
        var time = TimeSpan.Zero;
        var result = new List<TimeSpan> { time };
        foreach (var interval in intervalsMs)
        {
            time += TimeSpan.FromMilliseconds(interval);
            result.Add(time);
        }

        return result;
    }

    private static IEnumerable<double> Repeat(double intervalMs, int count) => Enumerable.Repeat(intervalMs, count);

    [Fact]
    public void Steady_ten_millisecond_frames_are_100_fps_and_pass()
    {
        var stats = FrameStats.From(Timeline(Repeat(10, 200)));

        Assert.Equal(201, stats.Frames);
        Assert.Equal(2.0, stats.Seconds, 6);
        Assert.Equal(100.0, stats.AverageFps, 6);
        Assert.Equal(10.0, stats.P99IntervalMs, 6);
        Assert.Equal(10.0, stats.MaxIntervalMs, 6);
        Assert.Equal(0.0, stats.SlowFramePercent, 6);
        Assert.True(stats.Passes);
    }

    [Fact]
    public void Steady_25_fps_fails()
    {
        var stats = FrameStats.From(Timeline(Repeat(40, 50)));

        Assert.Equal(25.0, stats.AverageFps, 6);
        Assert.Equal(100.0, stats.SlowFramePercent, 6);
        Assert.False(stats.Passes);
    }

    [Fact]
    public void Two_percent_slow_frames_fail_even_when_the_average_is_high()
    {
        var stats = FrameStats.From(Timeline(Repeat(16, 98).Concat(Repeat(50, 2))));

        Assert.True(stats.AverageFps >= FrameStats.MinAverageFps);
        Assert.Equal(2.0, stats.SlowFramePercent, 6);
        Assert.False(stats.Passes);
    }

    [Fact]
    public void One_percent_slow_frames_still_pass()
    {
        var stats = FrameStats.From(Timeline(Repeat(16, 99).Concat(Repeat(40, 1))));

        Assert.Equal(1.0, stats.SlowFramePercent, 6);
        Assert.True(stats.Passes);
    }

    [Fact]
    public void Average_below_58_fps_fails_without_any_slow_frame()
    {
        var stats = FrameStats.From(Timeline(Repeat(18, 100)));

        Assert.Equal(0.0, stats.SlowFramePercent, 6);
        Assert.True(stats.AverageFps < FrameStats.MinAverageFps);
        Assert.False(stats.Passes);
    }

    [Fact]
    public void P99_is_the_nearest_rank_and_max_is_the_longest_interval()
    {
        var stats = FrameStats.From(Timeline(Enumerable.Range(1, 100).Select(value => (double)value)));

        Assert.Equal(99.0, stats.P99IntervalMs, 6);
        Assert.Equal(100.0, stats.MaxIntervalMs, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Fewer_than_two_frames_never_pass(int frames)
    {
        var timestamps = Enumerable.Range(0, frames).Select(index => TimeSpan.FromMilliseconds(index * 10.0)).ToList();

        var stats = FrameStats.From(timestamps);

        Assert.Equal(frames, stats.Frames);
        Assert.Equal(0.0, stats.AverageFps, 6);
        Assert.False(stats.Passes);
    }
}
```

- [ ] **Step 2: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add experiments/WinHud.Experiments.Tests/FrameStatsTests.cs
git commit -m "test(experiments): add frame statistics tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0234`로 `WinHud.Experiments` 네임스페이스에 `RenderProbe`가 없다고 나온다.

- [ ] **Step 3: 구현**

`experiments/WinHud.Experiments/RenderProbe/FrameStats.cs`
```csharp
namespace WinHud.Experiments.RenderProbe;

/// <summary>프레임이 그려진 시각의 목록에서 뽑은 통계와 "60프레임 유지" 판정.</summary>
public sealed record FrameStats(
    int Frames,
    double Seconds,
    double AverageFps,
    double P99IntervalMs,
    double MaxIntervalMs,
    double SlowFramePercent)
{
    /// <summary>이보다 긴 프레임은 느린 프레임으로 센다. 60프레임 간격(16.7ms)의 1.5배다.</summary>
    public const double SlowIntervalMs = 25.0;

    public const double MinAverageFps = 58.0;

    public const double MaxSlowFramePercent = 1.0;

    public bool Passes => Frames >= 2 && AverageFps >= MinAverageFps && SlowFramePercent <= MaxSlowFramePercent;

    public static FrameStats From(IReadOnlyList<TimeSpan> timestamps)
    {
        if (timestamps.Count < 2)
        {
            return new FrameStats(timestamps.Count, 0, 0, 0, 0, 0);
        }

        var intervals = new double[timestamps.Count - 1];
        for (var i = 1; i < timestamps.Count; i++)
        {
            intervals[i - 1] = (timestamps[i] - timestamps[i - 1]).TotalMilliseconds;
        }

        var seconds = (timestamps[^1] - timestamps[0]).TotalSeconds;
        var sorted = intervals.OrderBy(value => value).ToArray();
        // 99번째 백분위(최근접 순위): 순위는 개수의 99%를 올림한 값이다.
        var p99 = sorted[(sorted.Length * 99 + 99) / 100 - 1];
        var slow = intervals.Count(value => value > SlowIntervalMs);

        return new FrameStats(
            timestamps.Count,
            seconds,
            seconds > 0 ? intervals.Length / seconds : 0,
            p99,
            sorted[^1],
            100.0 * slow / intervals.Length);
    }
}
```

- [ ] **Step 4: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add experiments/WinHud.Experiments/RenderProbe/FrameStats.cs
git commit -m "feat(experiments): add frame statistics"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Experiments.Tests` 20개.

---

### Task 3: 실험 1 시제품 (전체 화면 창과 프레임 측정)

**Files:**
- Create: `experiments/WinHud.Experiments/RenderProbe/DisplayInfo.cs`, `ProbeWindow.cs`, `RenderCommand.cs`
- Modify: `experiments/WinHud.Experiments/Commands.cs`, `.github/workflows/build.yml`

**Interfaces:**
- Consumes: `FrameStats`, `ProbeReport`, `Options`, `Commands`
- Produces: 명령 `render [--out <파일>] [--smoke]`
  - 주 모니터 전체를 덮는 창을 반투명(`AllowsTransparency`)으로 한 번, 불투명으로 한 번 띄운다. 각 창은 3초 준비 뒤 20초 동안 잰다(`--smoke`는 1초와 2초). Esc로 멈춘다.
  - 결과 파일의 줄: `os`, `renderTier`, `screenPixels`, `refreshRateHz`, `backgroundOpacity`, `measureSeconds`, 창마다 `transparent.…`/`opaque.…`의 `dpiScale`, `frames`, `averageFps`, `p99IntervalMs`, `maxIntervalMs`, `slowFramePercent`, `pass`, 마지막에 `verdict`(`PASS`, `FAIL`, `ABORTED`). 판정은 반투명 창의 결과로 한다.

창의 화면은 XAML 없이 코드로 만든다. 화면 처리는 Mac에서도 자동 빌드에서도 단위 테스트할 수 없어서, 자동 빌드에서 `--smoke`로 실제로 한 번 띄워 죽지 않는지만 본다. 자동 빌드 기계에는 GPU가 없어 판정이 `FAIL`로 나오는 것이 정상이고, 종료 코드 0과 1을 모두 성공으로 친다.

프레임 수는 WPF가 프레임을 그릴 때마다 부르는 `CompositionTarget.Rendering`에서 센다. 애니메이션이 도는 동안 이 값은 실제로 화면에 나간 프레임 수를 따라가지만 화면에 찍힌 프레임을 직접 잰 것은 아니므로, PC에서는 사용자가 눈으로 끊김을 같이 본다.

- [ ] **Step 1: 구현**

`experiments/WinHud.Experiments/RenderProbe/DisplayInfo.cs`
```csharp
using System.Runtime.InteropServices;

namespace WinHud.Experiments.RenderProbe;

/// <summary>주 모니터의 실제 해상도와 주사율을 Windows에 묻는다.</summary>
internal static class DisplayInfo
{
    private const int VerticalRefresh = 116;
    private const int DesktopVerticalResolution = 117;
    private const int DesktopHorizontalResolution = 118;

    public static (int Width, int Height, int RefreshHz) Primary()
    {
        var screen = GetDC(IntPtr.Zero);
        if (screen == IntPtr.Zero)
        {
            return (0, 0, 0);
        }

        try
        {
            return (
                GetDeviceCaps(screen, DesktopHorizontalResolution),
                GetDeviceCaps(screen, DesktopVerticalResolution),
                GetDeviceCaps(screen, VerticalRefresh));
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr deviceContext, int index);
}
```

`experiments/WinHud.Experiments/RenderProbe/ProbeWindow.cs`
```csharp
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace WinHud.Experiments.RenderProbe;

/// <summary>
/// 전체 화면 HUD를 흉내 낸 창. 회전하는 링, 스캔 라인, 테두리가 그려지는 효과를 돌리면서
/// 프레임이 그려진 시각을 모은다. 준비 시간이 지난 뒤부터 정해진 시간만큼 재고 스스로 닫힌다.
/// </summary>
internal sealed class ProbeWindow : Window
{
    private static readonly Brush LineBrush = Frozen(Color.FromRgb(0x3D, 0xE0, 0xE0));
    private static readonly Brush OpaqueBackground = Frozen(Color.FromRgb(0x05, 0x08, 0x0C));
    private static readonly FontFamily Mono = new("Consolas");

    private readonly List<TimeSpan> _frames = new();
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _watchdog;
    private readonly TimeSpan _warmup;
    private readonly TimeSpan _measure;
    private TimeSpan? _lastRenderingTime;
    private bool _finished;

    public ProbeWindow(bool transparent, double backgroundOpacity, TimeSpan warmup, TimeSpan measure)
    {
        _warmup = warmup;
        _measure = measure;

        Title = "WinHUD render probe";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        AllowsTransparency = transparent;
        Background = transparent ? Brushes.Transparent : OpaqueBackground;
        Content = BuildScene(Width, Height, backgroundOpacity);

        // 창이 뜨지 않거나 화면이 그려지지 않는 환경에서도 끝나도록 시간 한도를 둔다.
        _watchdog = new DispatcherTimer { Interval = warmup + measure + TimeSpan.FromSeconds(10) };
        _watchdog.Tick += (_, _) => Finish("watchdog");
        _watchdog.Start();

        ContentRendered += StartMeasuring;
        KeyDown += StopOnEscape;
    }

    /// <summary>준비 시간이 지난 뒤 프레임이 그려진 시각들.</summary>
    public IReadOnlyList<TimeSpan> Frames => _frames;

    /// <summary>측정을 다 하지 못하고 멈춘 이유. 끝까지 쟀으면 null이다.</summary>
    public string? StopReason { get; private set; }

    public double DpiScale { get; private set; } = 1.0;

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Grid BuildScene(double width, double height, double backgroundOpacity)
    {
        var root = new Grid();
        root.Children.Add(new Rectangle { Fill = Brushes.Black, Opacity = backgroundOpacity });

        var canvas = new Canvas { Width = width, Height = height };
        root.Children.Add(canvas);

        AddRing(canvas, width / 2, height / 2, 560, 2, new double[] { 40, 12 }, 24, true);
        AddRing(canvas, width / 2, height / 2, 460, 6, new double[] { 18, 6, 4, 6 }, 14, false);
        AddRing(canvas, width / 2, height / 2, 360, 3, new double[] { 60, 20 }, 9, true);

        var clock = MakeText("12:34:56", 64);
        clock.Width = 400;
        clock.TextAlignment = TextAlignment.Center;
        Canvas.SetLeft(clock, width / 2 - 200);
        Canvas.SetTop(clock, height / 2 - 44);
        canvas.Children.Add(clock);

        var sideHeight = Math.Max(120, height - 420);
        AddPanel(canvas, 60, 140, 520, sideHeight, "HARDWARE");
        AddPanel(canvas, Math.Max(60, width - 580), 140, 520, sideHeight, "NETWORK");
        AddPanel(canvas, 60, Math.Max(140, height - 240), Math.Max(120, width - 120), 180, "TIMELINE");

        AddScanLine(canvas, width, height);
        return root;
    }

    private static void AddRing(Canvas canvas, double centerX, double centerY, double diameter, double thickness, double[] dashes, double secondsPerTurn, bool clockwise)
    {
        var rotate = new RotateTransform();
        var ring = new Ellipse
        {
            Width = diameter,
            Height = diameter,
            Stroke = LineBrush,
            StrokeThickness = thickness,
            StrokeDashArray = new DoubleCollection(dashes),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = rotate,
        };
        Canvas.SetLeft(ring, centerX - diameter / 2);
        Canvas.SetTop(ring, centerY - diameter / 2);
        canvas.Children.Add(ring);

        var turn = new DoubleAnimation(0, clockwise ? 360 : -360, TimeSpan.FromSeconds(secondsPerTurn))
        {
            RepeatBehavior = RepeatBehavior.Forever,
        };
        rotate.BeginAnimation(RotateTransform.AngleProperty, turn);
    }

    private static void AddPanel(Canvas canvas, double left, double top, double panelWidth, double panelHeight, string title)
    {
        // 테두리가 한 바퀴 그려졌다가 지워지기를 되풀이한다. 선 굵기가 1이라 점선 길이의 단위가 화면 단위와 같다.
        var perimeter = 2 * (panelWidth + panelHeight);
        var outline = new Rectangle
        {
            Width = panelWidth,
            Height = panelHeight,
            Stroke = LineBrush,
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection(new[] { perimeter, perimeter }),
        };
        Canvas.SetLeft(outline, left);
        Canvas.SetTop(outline, top);
        canvas.Children.Add(outline);

        var draw = new DoubleAnimation(perimeter, 0, TimeSpan.FromSeconds(2))
        {
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true,
        };
        outline.BeginAnimation(Shape.StrokeDashOffsetProperty, draw);

        var lines = new StackPanel();
        lines.Children.Add(MakeText(title, 18));
        for (var i = 0; i < 8; i++)
        {
            lines.Children.Add(MakeText($"ITEM {i:00}   {(37 + i * 7) % 100,3}%", 14));
        }

        Canvas.SetLeft(lines, left + 16);
        Canvas.SetTop(lines, top + 12);
        canvas.Children.Add(lines);
    }

    private static void AddScanLine(Canvas canvas, double width, double height)
    {
        var move = new TranslateTransform();
        var line = new Rectangle
        {
            Width = width,
            Height = 2,
            Fill = LineBrush,
            Opacity = 0.35,
            RenderTransform = move,
        };
        canvas.Children.Add(line);

        var sweep = new DoubleAnimation(0, height, TimeSpan.FromSeconds(3))
        {
            RepeatBehavior = RepeatBehavior.Forever,
        };
        move.BeginAnimation(TranslateTransform.YProperty, sweep);
    }

    private static TextBlock MakeText(string text, double size) => new()
    {
        Text = text,
        Foreground = LineBrush,
        FontFamily = Mono,
        FontSize = size,
    };

    private void StartMeasuring(object? sender, EventArgs e)
    {
        if (PresentationSource.FromVisual(this)?.CompositionTarget is { } target)
        {
            DpiScale = target.TransformToDevice.M11;
        }

        _clock.Start();
        CompositionTarget.Rendering += CountFrame;
    }

    private void StopOnEscape(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Finish("escape");
        }
    }

    private void CountFrame(object? sender, EventArgs e)
    {
        if (_finished)
        {
            return;
        }

        // 한 프레임에 두 번 불리는 경우가 있어서 프레임의 시각이 바뀌었을 때만 센다.
        var renderingTime = ((RenderingEventArgs)e).RenderingTime;
        if (renderingTime == _lastRenderingTime)
        {
            return;
        }

        _lastRenderingTime = renderingTime;

        var now = _clock.Elapsed;
        if (now < _warmup)
        {
            return;
        }

        if (now <= _warmup + _measure)
        {
            _frames.Add(now);
            return;
        }

        Finish(null);
    }

    private void Finish(string? stopReason)
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        StopReason = stopReason;
        _watchdog.Stop();
        CompositionTarget.Rendering -= CountFrame;
        Dispatcher.BeginInvoke(new Action(Close));
    }
}
```

`experiments/WinHud.Experiments/RenderProbe/RenderCommand.cs`
```csharp
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace WinHud.Experiments.RenderProbe;

/// <summary>실험 1: 전체 화면 창을 반투명과 불투명으로 한 번씩 띄워 프레임을 잰다.</summary>
internal static class RenderCommand
{
    /// <summary>설정 `fullscreen.opacity`의 기본값과 같다.</summary>
    private const double BackgroundOpacity = 0.75;

    public static int Run(string[] args)
    {
        var smoke = Options.Has(args, "--smoke");
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "render.txt");
        var warmup = TimeSpan.FromSeconds(smoke ? 1 : 3);
        var measure = TimeSpan.FromSeconds(smoke ? 2 : 20);

        var pending = new Queue<(string Name, bool Transparent)>();
        pending.Enqueue(("transparent", true));
        pending.Enqueue(("opaque", false));
        var shown = new List<(string Name, ProbeWindow Window)>();
        var renderTier = 0;

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        void ShowNext()
        {
            var stopped = shown.Count > 0 && shown[^1].Window.StopReason is not null;
            if (stopped || pending.Count == 0)
            {
                app.Shutdown();
                return;
            }

            var (name, transparent) = pending.Dequeue();
            var window = new ProbeWindow(transparent, BackgroundOpacity, warmup, measure);
            shown.Add((name, window));
            window.Closed += (_, _) => ShowNext();
            window.Show();
            window.Activate();
        }

        app.Startup += (_, _) =>
        {
            renderTier = RenderCapability.Tier >> 16;
            ShowNext();
        };
        app.Run();

        var report = new ProbeReport("render", DateTimeOffset.Now);
        report.Add("os", Environment.OSVersion.VersionString);
        report.Add("renderTier", renderTier.ToString(CultureInfo.InvariantCulture));
        var display = DisplayInfo.Primary();
        report.Add("screenPixels", string.Create(CultureInfo.InvariantCulture, $"{display.Width}x{display.Height}"));
        report.Add("refreshRateHz", display.RefreshHz.ToString(CultureInfo.InvariantCulture));
        report.Add("backgroundOpacity", BackgroundOpacity);
        report.Add("measureSeconds", measure.TotalSeconds, "0");

        var verdict = "ABORTED";
        var stoppedEarly = false;
        foreach (var (name, window) in shown)
        {
            if (window.StopReason is { } reason)
            {
                report.Add(name + ".stopped", reason);
                stoppedEarly = true;
                continue;
            }

            var stats = FrameStats.From(window.Frames);
            report.Add(name + ".dpiScale", window.DpiScale);
            report.Add(name + ".frames", stats.Frames.ToString(CultureInfo.InvariantCulture));
            report.Add(name + ".averageFps", stats.AverageFps, "0.0");
            report.Add(name + ".p99IntervalMs", stats.P99IntervalMs, "0.0");
            report.Add(name + ".maxIntervalMs", stats.MaxIntervalMs, "0.0");
            report.Add(name + ".slowFramePercent", stats.SlowFramePercent);
            report.Add(name + ".pass", stats.Passes ? "yes" : "no");
            if (name == "transparent")
            {
                verdict = stats.Passes ? "PASS" : "FAIL";
            }
        }

        if (stoppedEarly)
        {
            verdict = "ABORTED";
        }

        report.Add("verdict", verdict);
        report.Save(outPath);
        Console.Write(report.ToText());

        return verdict switch
        {
            "PASS" => Commands.Ok,
            "FAIL" => Commands.NotMet,
            _ => Commands.Crashed,
        };
    }
}
```

`experiments/WinHud.Experiments/Commands.cs` 전체를 다음으로 바꾼다. 달라지는 것은 표에 `render`가 들어가는 것뿐이다.
```csharp
using System.IO;

namespace WinHud.Experiments;

/// <summary>명령 이름을 실험 시제품에 연결한다.</summary>
public static class Commands
{
    /// <summary>통과 기준을 만족했다.</summary>
    public const int Ok = 0;

    /// <summary>끝까지 돌았지만 통과 기준에 못 미쳤다.</summary>
    public const int NotMet = 1;

    /// <summary>명령이나 준비가 잘못됐다.</summary>
    public const int UsageError = 2;

    /// <summary>도중에 멈췄다.</summary>
    public const int Crashed = 3;

    private static readonly Dictionary<string, Func<string[], int>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["render"] = RenderProbe.RenderCommand.Run,
    };

    public static int Run(string[] args, TextWriter output)
    {
        if (args.Length == 0 || !Table.TryGetValue(args[0], out var command))
        {
            output.WriteLine("usage: WinHud.Experiments <" + string.Join("|", Table.Keys.Order()) + "> [options]");
            return UsageError;
        }

        return command(args[1..]);
    }
}
```

`.github/workflows/build.yml` 전체를 다음으로 바꾼다. 달라지는 것은 마지막 단계가 붙는 것뿐이다.
```yaml
name: build

on:
  push:

permissions:
  contents: read

jobs:
  build-test:
    runs-on: windows-latest
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          dotnet-version: 10.0.x
      - name: Restore
        run: dotnet restore WinHud.slnx
      - name: Build
        run: dotnet build WinHud.slnx --configuration Release --no-restore
      - name: Test
        run: dotnet test WinHud.slnx --configuration Release --no-build
      - name: Smoke-run render probe
        timeout-minutes: 3
        run: |
          dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- render --smoke --out artifacts/smoke-render.txt
          if ($LASTEXITCODE -gt 1) { exit $LASTEXITCODE }
          exit 0
```

- [ ] **Step 2: 커밋하고 자동 빌드에서 빌드와 시험 실행을 확인**

```bash
git add experiments/WinHud.Experiments .github/workflows/build.yml
git commit -m "feat(experiments): add render probe with CI smoke run"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Experiments.Tests`는 그대로 20개.

시험 실행이 찍은 결과를 본다.

```bash
gh run view "$(gh run list --commit "$(git rev-parse HEAD)" --limit 1 --json databaseId --jq '.[0].databaseId')" --log | grep -E 'experiment: |renderTier: |\.frames: |\.averageFps: |\.stopped: |verdict: '
```

Expected: `experiment: render`, `transparent.frames:`와 `opaque.frames:`에 0보다 큰 수, `verdict: PASS` 또는 `verdict: FAIL`.

`transparent.stopped: watchdog`과 `verdict: ABORTED`가 나오거나 이 단계가 3분 한도에 걸려 실패하면 자동 빌드 기계가 창을 띄우거나 그리지 못하는 것이다. 그때는 사용자에게 알리고, `build.yml`에서 "Smoke-run render probe" 단계를 지우는 새 커밋을 만든다. 메시지 `ci(build): drop render smoke run on headless runner`는 이 문서의 승인 목록에 없으므로 사용자에게 승인받는다. 그 밖의 예외로 죽으면 코드의 오류이므로 로그를 읽고 고친다.

---

### Task 4: 실험 2 시제품 (센서 읽기)

**Files:**
- Create: `experiments/WinHud.Experiments/SensorProbe/SensorVerdict.cs`, `SensorsCommand.cs`
- Modify: `experiments/WinHud.Experiments/WinHud.Experiments.csproj`, `Commands.cs`, `.github/workflows/build.yml`
- Test: `experiments/WinHud.Experiments.Tests/SensorVerdictTests.cs`

**Interfaces:**
- Consumes: `ProbeReport`, `Options`, `Commands`, `WinHud.Core.Sensors.SensorKind`, `SensorSample`, `SensorMessage`
- Produces:
  - `WinHud.Experiments.SensorProbe.ProbeSensor(string Id, string HardwareType, string Hardware, string Name, SensorKind Kind, float? Value)` (record)
  - `SensorVerdict(bool CpuTemperature, bool MotherboardFan, bool GpuFan)` (record), `static SensorVerdict From(IReadOnlyList<ProbeSensor> sensors)`, `bool Passes`
  - 명령 `sensors [--out <파일>] [--samples <횟수>]`: 2초 간격으로 5번(기본) 읽고 마지막 값을 기록한다. 결과 파일의 줄: `elevated`, `pawnIo`, `library`, `samples`, 센서마다 `sensor`, `pipeMessageSensors`, `pipeMessageChars`, `pipeMessageParses`, `cpuTemperature`, `motherboardFan`, `gpuFan`, `verdict`.

판정: CPU 온도는 종류가 `Cpu`인 하드웨어의 온도 센서 값이 0도 초과 150도 미만일 때 읽힌 것으로 본다. 팬은 값이 0보다 클 때만 읽힌 것으로 본다(꽂지 않은 팬 단자는 0으로 나온다). 통과는 CPU 온도와 메인보드 쪽 팬(`SuperIO`, `EmbeddedController`, `Motherboard`, `Cooler`)이 둘 다 읽힐 때다. GPU 팬은 드라이버 없이도 읽히므로 따로 적기만 한다.

LibreHardwareMonitorLib 0.9.6에 대해 소스에서 확인한 것: `Computer`의 `IsCpuEnabled`, `IsMotherboardEnabled`, `IsGpuEnabled`를 켜고 `Open()`한 뒤 방문자(`IVisitor`)로 `Update()`를 불러 값을 갱신한다. PawnIO가 없으면 예외 없이 값이 비어 나온다. PawnIO 설치 여부는 레지스트리 `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO`의 `DisplayVersion`으로 알 수 있다.

- [ ] **Step 1: 실패하는 테스트 작성**

`experiments/WinHud.Experiments.Tests/SensorVerdictTests.cs`
```csharp
using WinHud.Core.Sensors;
using WinHud.Experiments.SensorProbe;

namespace WinHud.Experiments.Tests;

public class SensorVerdictTests
{
    private static ProbeSensor Temperature(string hardwareType, float? value) =>
        new("/id", hardwareType, "Hardware", "Temperature", SensorKind.Temperature, value);

    private static ProbeSensor Fan(string hardwareType, float? value) =>
        new("/id", hardwareType, "Hardware", "Fan", SensorKind.Fan, value);

    [Fact]
    public void Cpu_temperature_and_a_motherboard_fan_pass()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f), Fan("SuperIO", 920f) });

        Assert.True(verdict.CpuTemperature);
        Assert.True(verdict.MotherboardFan);
        Assert.False(verdict.GpuFan);
        Assert.True(verdict.Passes);
    }

    [Fact]
    public void Without_a_fan_the_verdict_fails()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f) });

        Assert.True(verdict.CpuTemperature);
        Assert.False(verdict.MotherboardFan);
        Assert.False(verdict.Passes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0f)]
    [InlineData(200f)]
    public void Implausible_cpu_temperature_is_not_counted(float? value)
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", value), Fan("SuperIO", 920f) });

        Assert.False(verdict.CpuTemperature);
        Assert.False(verdict.Passes);
    }

    [Fact]
    public void Temperature_on_other_hardware_is_not_a_cpu_temperature()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("GpuNvidia", 60f), Fan("SuperIO", 920f) });

        Assert.False(verdict.CpuTemperature);
    }

    [Fact]
    public void Gpu_fan_alone_is_reported_but_does_not_pass()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f), Fan("GpuNvidia", 1200f) });

        Assert.True(verdict.GpuFan);
        Assert.False(verdict.MotherboardFan);
        Assert.False(verdict.Passes);
    }

    [Fact]
    public void Stopped_fan_is_not_counted()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f), Fan("SuperIO", 0f) });

        Assert.False(verdict.MotherboardFan);
    }

    [Theory]
    [InlineData("SuperIO")]
    [InlineData("EmbeddedController")]
    [InlineData("Motherboard")]
    [InlineData("Cooler")]
    public void Fans_on_motherboard_side_hardware_count(string hardwareType)
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Fan(hardwareType, 800f) });

        Assert.True(verdict.MotherboardFan);
    }
}
```

- [ ] **Step 2: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add experiments/WinHud.Experiments.Tests/SensorVerdictTests.cs
git commit -m "test(experiments): add sensor verdict tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0234`로 `WinHud.Experiments` 네임스페이스에 `SensorProbe`가 없다고 나온다.

- [ ] **Step 3: 구현**

`experiments/WinHud.Experiments/WinHud.Experiments.csproj` 전체를 다음으로 바꾼다.
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <RootNamespace>WinHud.Experiments</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="LibreHardwareMonitorLib" Version="0.9.6" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/WinHud.Core/WinHud.Core.csproj" />
  </ItemGroup>
</Project>
```

`experiments/WinHud.Experiments/SensorProbe/SensorVerdict.cs`
```csharp
using WinHud.Core.Sensors;

namespace WinHud.Experiments.SensorProbe;

/// <summary>시제품이 읽은 센서 하나.</summary>
public sealed record ProbeSensor(string Id, string HardwareType, string Hardware, string Name, SensorKind Kind, float? Value);

/// <summary>실험 2의 통과 판정. CPU 온도와 메인보드 쪽 팬이 둘 다 읽혀야 통과다.</summary>
public sealed record SensorVerdict(bool CpuTemperature, bool MotherboardFan, bool GpuFan)
{
    private static readonly string[] MotherboardSide = { "SuperIO", "EmbeddedController", "Motherboard", "Cooler" };

    public bool Passes => CpuTemperature && MotherboardFan;

    public static SensorVerdict From(IReadOnlyList<ProbeSensor> sensors)
    {
        var cpuTemperature = false;
        var motherboardFan = false;
        var gpuFan = false;
        foreach (var sensor in sensors)
        {
            if (sensor.Kind == SensorKind.Temperature)
            {
                cpuTemperature |= sensor.HardwareType == "Cpu" && sensor.Value is > 0 and < 150;
            }
            else if (sensor.Value is > 0)
            {
                motherboardFan |= Array.IndexOf(MotherboardSide, sensor.HardwareType) >= 0;
                gpuFan |= sensor.HardwareType.StartsWith("Gpu", StringComparison.Ordinal);
            }
        }

        return new SensorVerdict(cpuTemperature, motherboardFan, gpuFan);
    }
}
```

`experiments/WinHud.Experiments/SensorProbe/SensorsCommand.cs`
```csharp
using System.Globalization;
using System.IO;
using System.Security.Principal;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;
using WinHud.Core.Sensors;

namespace WinHud.Experiments.SensorProbe;

/// <summary>실험 2: LibreHardwareMonitor로 온도와 팬 속도를 읽어 본다. 관리자 권한으로 돌려야 한다.</summary>
internal static class SensorsCommand
{
    private static readonly TimeSpan SampleGap = TimeSpan.FromSeconds(2);

    public static int Run(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "sensors.txt");
        var samples = Math.Max(1, Options.Int(args, "--samples", 5));

        var report = new ProbeReport("sensors", DateTimeOffset.Now);
        report.Add("elevated", IsElevated() ? "yes" : "no");
        report.Add("pawnIo", PawnIoVersion() ?? "not installed");
        report.Add("library", "LibreHardwareMonitorLib " + typeof(Computer).Assembly.GetName().Version);
        report.Add("samples", samples.ToString(CultureInfo.InvariantCulture));

        var sensors = Read(samples);
        foreach (var sensor in sensors)
        {
            var kind = sensor.Kind == SensorKind.Temperature ? "temperature" : "fan";
            var value = sensor.Value is { } number ? number.ToString("0.0", CultureInfo.InvariantCulture) : "none";
            report.Add("sensor", $"[{sensor.HardwareType}] {sensor.Hardware} | {sensor.Name} | {kind} | {value}");
        }

        AddPipeCheck(report, sensors);

        var verdict = SensorVerdict.From(sensors);
        report.Add("cpuTemperature", verdict.CpuTemperature ? "yes" : "no");
        report.Add("motherboardFan", verdict.MotherboardFan ? "yes" : "no");
        report.Add("gpuFan", verdict.GpuFan ? "yes" : "no");
        report.Add("verdict", verdict.Passes ? "PASS" : "FAIL");
        report.Save(outPath);
        Console.Write(report.ToText());

        return verdict.Passes ? Commands.Ok : Commands.NotMet;
    }

    private static List<ProbeSensor> Read(int samples)
    {
        var computer = new Computer { IsCpuEnabled = true, IsMotherboardEnabled = true, IsGpuEnabled = true };
        var visitor = new UpdateVisitor();
        var latest = new List<ProbeSensor>();

        computer.Open();
        try
        {
            for (var i = 0; i < samples; i++)
            {
                if (i > 0)
                {
                    Thread.Sleep(SampleGap);
                }

                computer.Accept(visitor);
                latest = new List<ProbeSensor>();
                foreach (var hardware in computer.Hardware)
                {
                    Collect(hardware, latest);
                }
            }
        }
        finally
        {
            computer.Close();
        }

        return latest;
    }

    private static void Collect(IHardware hardware, List<ProbeSensor> result)
    {
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType is SensorType.Temperature or SensorType.Fan)
            {
                result.Add(new ProbeSensor(
                    sensor.Identifier.ToString(),
                    hardware.HardwareType.ToString(),
                    hardware.Name,
                    sensor.Name,
                    sensor.SensorType == SensorType.Temperature ? SensorKind.Temperature : SensorKind.Fan,
                    sensor.Value));
            }
        }

        foreach (var child in hardware.SubHardware)
        {
            Collect(child, result);
        }
    }

    /// <summary>읽은 값이 도우미와 HUD 사이의 메시지 형식(계획 1의 SensorMessage)에 실리는지 본다.</summary>
    private static void AddPipeCheck(ProbeReport report, List<ProbeSensor> sensors)
    {
        var samples = new List<SensorSample>();
        foreach (var sensor in sensors)
        {
            if (sensor.Value is { } value && float.IsFinite(value) && samples.Count < SensorMessage.MaxSensors)
            {
                samples.Add(new SensorSample(Clip(sensor.Id), sensor.Kind, Clip(sensor.Hardware + " " + sensor.Name), value));
            }
        }

        var line = new SensorMessage(DateTimeOffset.Now, samples).ToLine();
        report.Add("pipeMessageSensors", samples.Count.ToString(CultureInfo.InvariantCulture));
        report.Add("pipeMessageChars", line.Length.ToString(CultureInfo.InvariantCulture));
        report.Add("pipeMessageParses", SensorMessage.TryParse(line, out _) ? "yes" : "no");
    }

    private static string Clip(string text) =>
        text.Length <= SensorMessage.MaxTextLength ? text : text[..SensorMessage.MaxTextLength];

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static string? PawnIoVersion()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            if (key?.GetValue("DisplayVersion") is string version)
            {
                return version;
            }
        }

        return null;
    }

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);

        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();
            foreach (var child in hardware.SubHardware)
            {
                child.Accept(this);
            }
        }

        public void VisitSensor(ISensor sensor)
        {
        }

        public void VisitParameter(IParameter parameter)
        {
        }
    }
}
```

`experiments/WinHud.Experiments/Commands.cs`의 표를 다음으로 바꾼다. 다른 줄은 그대로 둔다.
```csharp
    private static readonly Dictionary<string, Func<string[], int>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["render"] = RenderProbe.RenderCommand.Run,
        ["sensors"] = SensorProbe.SensorsCommand.Run,
    };
```

`.github/workflows/build.yml`의 맨 끝에 다음 단계를 덧붙인다. 들여쓰기는 앞 단계와 같다.
```yaml
      - name: Smoke-run sensor probe
        timeout-minutes: 3
        run: |
          dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- sensors --samples 1 --out artifacts/smoke-sensors.txt
          if ($LASTEXITCODE -gt 1) { exit $LASTEXITCODE }
          exit 0
```

Task 3에서 "Smoke-run render probe" 단계를 지웠더라도 이 단계는 넣는다. 화면을 쓰지 않기 때문이다.

- [ ] **Step 4: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add experiments/WinHud.Experiments .github/workflows/build.yml
git commit -m "feat(experiments): add sensor probe with CI smoke run"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Experiments.Tests` 32개.

```bash
gh run view "$(gh run list --commit "$(git rev-parse HEAD)" --limit 1 --json databaseId --jq '.[0].databaseId')" --log | grep -E 'experiment: sensors|pawnIo: |pipeMessageParses: |verdict: '
```

Expected: `experiment: sensors`, `pawnIo: not installed`, `pipeMessageParses: yes`, 센서 쪽의 `verdict: FAIL`. 자동 빌드 기계에는 PawnIO가 없으므로 `FAIL`이 정상이다. 예외로 죽으면 로그를 읽고 고친다. 자동 빌드 기계(가상 머신)에서만 나는 라이브러리 내부의 예외라면 이 단계를 지우고 사용자에게 알린다(메시지 `ci(build): drop sensor smoke run on virtual runner`를 승인받는다).

---

### Task 5: 실험 3 시제품 (일정 반영 시간)

**Files:**
- Create: `experiments/WinHud.Experiments/CalendarProbe/PublishWatch.cs`, `UrlStore.cs`, `CalendarCommand.cs`
- Modify: `experiments/WinHud.Experiments/Commands.cs`
- Test: `experiments/WinHud.Experiments.Tests/PublishWatchTests.cs`

**Interfaces:**
- Consumes: `ProbeReport`, `Options`, `Commands`, `WinHud.Core.Online.CalendarClient.ParseDay`
- Produces:
  - `WinHud.Experiments.CalendarProbe.WatchResult(bool Found, TimeSpan Elapsed, int Polls, int FailedPolls)` (record), `bool WithinLimit(TimeSpan limit)`
  - `static Task<WatchResult> PublishWatch.RunAsync(Func<CancellationToken, Task<bool>> probe, Func<TimeSpan, CancellationToken, Task> delay, TimeProvider time, TimeSpan interval, TimeSpan timeout, CancellationToken cancellationToken)`: `probe`가 참을 돌려줄 때까지 `interval`마다 부른다. 지난 시간이 `timeout` 이상이면 못 찾은 것으로 끝낸다. `probe`가 `HttpRequestException`, `FormatException`, 시간 초과를 던지면 실패한 확인으로 세고 계속한다.
  - 명령 `calendar-set`: 사용자가 붙여넣은 주소를 DPAPI(현재 사용자)로 암호화해 `%APPDATA%\WinHUD\experiment-calendar.dat`에 저장한다. 주소를 화면에 다시 찍지 않는다.
  - 명령 `calendar-check`: 저장된 주소에서 받아 계획 1의 `CalendarClient`로 오늘 일정을 해석해 본다. 개수만 찍는다.
  - 명령 `calendar-watch --marker <제목> [--out <파일>] [--interval-sec 60] [--timeout-min 45]`: 제목이 `<제목>`인 일정이 오늘이나 내일 일정에 나타날 때까지 기다린다. 30분 안이면 통과다.
  - 명령 `calendar-clear`: 저장한 주소를 지운다.

실험용 주소 파일은 본 구현의 `secrets.dat`와 따로 둔다. 본 구현의 저장 형식은 계획 4에서 정한다.

주소를 받는 요청은 본 구현과 같게 아무 헤더 없이 보낸다. HUD가 실제로 보게 될 지연을 재기 위해서다.

- [ ] **Step 1: 실패하는 테스트 작성**

`experiments/WinHud.Experiments.Tests/PublishWatchTests.cs`
```csharp
using Microsoft.Extensions.Time.Testing;
using WinHud.Experiments.CalendarProbe;

namespace WinHud.Experiments.Tests;

public class PublishWatchTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(45);
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(30);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));

    /// <summary>기다리는 대신 가짜 시계를 그만큼 돌린다.</summary>
    private Task Delay(TimeSpan duration, CancellationToken cancellationToken)
    {
        _time.Advance(duration);
        return Task.CompletedTask;
    }

    /// <summary>몇 번째 확인인지(1부터)를 받아 찾았는지 돌려주는 함수로 감시를 돌린다.</summary>
    private Task<WatchResult> Run(Func<int, bool> foundOnPoll, CancellationToken cancellationToken = default)
    {
        var poll = 0;
        return PublishWatch.RunAsync(_ => Task.FromResult(foundOnPoll(++poll)), Delay, _time, Interval, Timeout, cancellationToken);
    }

    [Fact]
    public async Task Found_on_the_first_poll_takes_no_time()
    {
        var result = await Run(_ => true);

        Assert.Equal(new WatchResult(true, TimeSpan.Zero, 1, 0), result);
        Assert.True(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Found_on_a_later_poll_reports_the_time_waited()
    {
        var result = await Run(poll => poll == 4);

        Assert.Equal(new WatchResult(true, TimeSpan.FromMinutes(3), 4, 0), result);
    }

    [Fact]
    public async Task Found_exactly_at_the_limit_is_within_it()
    {
        var result = await Run(poll => poll == 31);

        Assert.Equal(TimeSpan.FromMinutes(30), result.Elapsed);
        Assert.True(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Found_after_the_limit_is_not_within_it()
    {
        var result = await Run(poll => poll == 32);

        Assert.True(result.Found);
        Assert.Equal(TimeSpan.FromMinutes(31), result.Elapsed);
        Assert.False(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Never_found_stops_at_the_timeout()
    {
        var result = await Run(_ => false);

        Assert.Equal(new WatchResult(false, Timeout, 46, 0), result);
        Assert.False(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Failed_polls_are_counted_and_do_not_stop_the_watch()
    {
        var result = await Run(poll => poll switch
        {
            1 => throw new HttpRequestException("down"),
            2 => throw new FormatException("not a calendar"),
            3 => throw new TaskCanceledException("timed out"),
            _ => true,
        });

        Assert.Equal(new WatchResult(true, TimeSpan.FromMinutes(3), 4, 3), result);
    }

    [Fact]
    public async Task Cancellation_stops_the_watch()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(_ => false, cancellation.Token));
    }
}
```

- [ ] **Step 2: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add experiments/WinHud.Experiments.Tests/PublishWatchTests.cs
git commit -m "test(experiments): add publish watch tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0234`로 `WinHud.Experiments` 네임스페이스에 `CalendarProbe`가 없다고 나온다.

- [ ] **Step 3: 구현**

`experiments/WinHud.Experiments/CalendarProbe/PublishWatch.cs`
```csharp
using System.Net.Http;

namespace WinHud.Experiments.CalendarProbe;

public sealed record WatchResult(bool Found, TimeSpan Elapsed, int Polls, int FailedPolls)
{
    public bool WithinLimit(TimeSpan limit) => Found && Elapsed <= limit;
}

/// <summary>무언가가 나타날 때까지 일정한 간격으로 확인하고, 걸린 시간을 돌려준다.</summary>
public static class PublishWatch
{
    public static async Task<WatchResult> RunAsync(
        Func<CancellationToken, Task<bool>> probe,
        Func<TimeSpan, CancellationToken, Task> delay,
        TimeProvider time,
        TimeSpan interval,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var start = time.GetUtcNow();
        var polls = 0;
        var failedPolls = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            polls++;
            try
            {
                if (await probe(cancellationToken).ConfigureAwait(false))
                {
                    return new WatchResult(true, time.GetUtcNow() - start, polls, failedPolls);
                }
            }
            catch (Exception ex) when (IsFailedPoll(ex, cancellationToken))
            {
                failedPolls++;
            }

            var elapsed = time.GetUtcNow() - start;
            if (elapsed >= timeout)
            {
                return new WatchResult(false, elapsed, polls, failedPolls);
            }

            await delay(interval, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>받지 못했거나 해석하지 못한 확인은 실패로 세고 계속한다. 사용자가 취소한 것은 실패가 아니다.</summary>
    private static bool IsFailedPoll(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or FormatException
        || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
```

`experiments/WinHud.Experiments/CalendarProbe/UrlStore.cs`
```csharp
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace WinHud.Experiments.CalendarProbe;

/// <summary>
/// 실험에 쓸 일정 게시 주소를 DPAPI(현재 사용자)로 암호화해 레포 밖에 둔다.
/// 주소는 비밀이므로 이 클래스 밖에서는 화면이나 파일에 찍지 않는다.
/// </summary>
internal static class UrlStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "WinHUD",
        "experiment-calendar.dat");

    public static void Save(string url)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var secret = ProtectedData.Protect(Encoding.UTF8.GetBytes(url), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(FilePath, secret);
    }

    public static Uri? Load()
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        var plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser);
        return Uri.TryCreate(Encoding.UTF8.GetString(plain), UriKind.Absolute, out var uri) ? uri : null;
    }

    public static bool Clear()
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }

        File.Delete(FilePath);
        return true;
    }
}
```

`experiments/WinHud.Experiments/CalendarProbe/CalendarCommand.cs`
```csharp
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using WinHud.Core.Online;

namespace WinHud.Experiments.CalendarProbe;

/// <summary>실험 3: Outlook에 넣은 일정이 게시 주소에 나타나기까지 걸리는 시간을 잰다.</summary>
internal static class CalendarCommand
{
    private const string NoAddress = "저장된 일정 주소가 없습니다. 사용자가 자기 터미널에서 calendar-set을 먼저 실행해야 합니다.";

    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(30);

    public static int Set(string[] args)
    {
        Console.Write("Outlook에서 받은 ICS 게시 주소를 붙여넣고 Enter를 누르세요: ");
        var text = Console.ReadLine()?.Trim();
        ClearScreen();

        if (string.IsNullOrEmpty(text))
        {
            Console.WriteLine("입력이 없습니다. 이 명령은 사용자가 자기 터미널에서 직접 실행해야 합니다.");
            return Commands.UsageError;
        }

        if (text.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text["webcal://".Length..];
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            Console.WriteLine("https로 시작하는 주소가 아닙니다. 저장하지 않았습니다.");
            return Commands.UsageError;
        }

        UrlStore.Save(uri.AbsoluteUri);
        Console.WriteLine("저장했습니다. 주소는 화면과 결과 파일에 표시하지 않습니다.");
        return Commands.Ok;
    }

    public static int Check(string[] args)
    {
        try
        {
            var uri = UrlStore.Load();
            if (uri is null)
            {
                Console.WriteLine(NoAddress);
                return Commands.UsageError;
            }

            using var http = NewClient();
            var clock = Stopwatch.StartNew();
            var ics = http.GetStringAsync(uri).GetAwaiter().GetResult();
            clock.Stop();

            var items = CalendarClient.ParseDay(ics, DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);
            Console.WriteLine("fetch: ok");
            Console.WriteLine("fetchMs: " + clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("chars: " + ics.Length.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("eventsToday: " + items.Count.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("allDayToday: " + items.Count(item => item.IsAllDay).ToString(CultureInfo.InvariantCulture));
            return Commands.Ok;
        }
        catch (Exception ex)
        {
            Console.WriteLine("fetch: failed (" + Describe(ex) + ")");
            return Commands.NotMet;
        }
    }

    public static int Watch(string[] args)
    {
        var marker = Options.Value(args, "--marker");
        if (string.IsNullOrWhiteSpace(marker))
        {
            Console.WriteLine("usage: calendar-watch --marker <일정 제목> [--out <파일>] [--interval-sec 60] [--timeout-min 45]");
            return Commands.UsageError;
        }

        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "calendar.txt");
        var interval = TimeSpan.FromSeconds(Math.Max(10, Options.Int(args, "--interval-sec", 60)));
        var timeout = TimeSpan.FromMinutes(Math.Max(1, Options.Int(args, "--timeout-min", 45)));
        var started = DateTimeOffset.Now;

        WatchResult result;
        try
        {
            var uri = UrlStore.Load();
            if (uri is null)
            {
                Console.WriteLine(NoAddress);
                return Commands.UsageError;
            }

            using var http = NewClient();
            var poll = 0;

            async Task<bool> Probe(CancellationToken cancellationToken)
            {
                poll++;
                try
                {
                    var ics = await http.GetStringAsync(uri, cancellationToken).ConfigureAwait(false);
                    var today = DateOnly.FromDateTime(DateTime.Now);
                    var found = HasMarker(ics, today, marker) || HasMarker(ics, today.AddDays(1), marker);
                    Console.WriteLine($"poll {poll} {DateTime.Now:HH:mm:ss} {(found ? "found" : "not yet")}");
                    return found;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"poll {poll} {DateTime.Now:HH:mm:ss} failed ({Describe(ex)})");
                    throw;
                }
            }

            result = PublishWatch
                .RunAsync(Probe, (duration, token) => Task.Delay(duration, token), TimeProvider.System, interval, timeout, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            Console.WriteLine("watch: failed (" + Describe(ex) + ")");
            return Commands.Crashed;
        }

        var pass = result.WithinLimit(Limit);
        var report = new ProbeReport("calendar", started);
        report.Add("marker", marker);
        report.Add("intervalSeconds", interval.TotalSeconds, "0");
        report.Add("limitMinutes", Limit.TotalMinutes, "0");
        report.Add("found", result.Found ? "yes" : "no");
        report.Add("elapsedMinutes", result.Elapsed.TotalMinutes, "0.0");
        report.Add("polls", result.Polls.ToString(CultureInfo.InvariantCulture));
        report.Add("failedPolls", result.FailedPolls.ToString(CultureInfo.InvariantCulture));
        report.Add("verdict", pass ? "PASS" : "FAIL");
        report.Save(outPath);
        Console.Write(report.ToText());

        return pass ? Commands.Ok : Commands.NotMet;
    }

    public static int Clear(string[] args)
    {
        Console.WriteLine(UrlStore.Clear() ? "저장해 둔 주소를 지웠습니다." : "저장된 주소가 없습니다.");
        return Commands.Ok;
    }

    private static HttpClient NewClient() => new() { Timeout = TimeSpan.FromSeconds(30) };

    private static bool HasMarker(string ics, DateOnly day, string marker)
    {
        foreach (var item in CalendarClient.ParseDay(ics, day, TimeZoneInfo.Local))
        {
            if (string.Equals(item.Title.Trim(), marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>예외의 메시지에는 주소가 섞일 수 있어서 종류와 HTTP 상태만 알린다.</summary>
    private static string Describe(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: { } status } => "http " + ((int)status).ToString(CultureInfo.InvariantCulture),
        FormatException => "응답이 ICS 형식이 아님",
        _ => ex.GetType().Name,
    };

    private static void ClearScreen()
    {
        if (Console.IsOutputRedirected)
        {
            return;
        }

        try
        {
            Console.Clear();
        }
        catch (IOException)
        {
        }
    }
}
```

`experiments/WinHud.Experiments/Commands.cs`의 표를 다음으로 바꾼다. 다른 줄은 그대로 둔다.
```csharp
    private static readonly Dictionary<string, Func<string[], int>> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["render"] = RenderProbe.RenderCommand.Run,
        ["sensors"] = SensorProbe.SensorsCommand.Run,
        ["calendar-set"] = CalendarProbe.CalendarCommand.Set,
        ["calendar-check"] = CalendarProbe.CalendarCommand.Check,
        ["calendar-watch"] = CalendarProbe.CalendarCommand.Watch,
        ["calendar-clear"] = CalendarProbe.CalendarCommand.Clear,
    };
```

`ProtectedData`는 WPF가 딸려 오는 Windows 데스크톱 런타임에 들어 있다. 자동 빌드가 `error CS0103` 또는 `CS0246`으로 `ProtectedData`를 찾지 못한다고 하면 `WinHud.Experiments.csproj`의 패키지 목록에 `<PackageReference Include="System.Security.Cryptography.ProtectedData" Version="10.0.16" />`을 넣는다.

- [ ] **Step 4: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add experiments/WinHud.Experiments
git commit -m "feat(experiments): add calendar probe"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Experiments.Tests` 39개, `WinHud.Core.Tests` 143개.

여기까지 끝나면 사용자에게 A 부분이 끝났고 PC에서 B 부분을 시작할 수 있다고 알린다.

---

# B 부분: PC에서 실험 (PC의 Claude 세션)

이 부분은 Windows PC에서 연 Claude 세션이 실행한다. 이 레포는 WinHUD(아이언맨의 자비스 같은 HUD를 Windows에 띄우는 프로그램)이고, 본 구현 전에 설계가 맞는지 실험 세 가지로 확인하는 단계다. 시제품 코드는 이미 `feature/pc-experiments` 브랜치에 있다. 할 일은 빌드하고, 실험을 돌리고, 나온 결과 파일을 커밋해 푸시하는 것이다.

**지킬 것**

- 가상 머신이 아니라 사용자가 실제로 쓰는 PC에서 한다. 모니터는 QHD 한 대다.
- 커밋하기 전에 메시지 전체를 사용자에게 보여주고 승인받는다. 메시지는 한 줄, 영어, `type(scope): subject`, 본문과 Co-Authored-By 없음. 아래에 적힌 메시지를 쓴다.
- 커밋 전에 `git config user.email`이 사용자의 개인 GitHub 계정 메일인지 사용자에게 확인한다.
- 일정 게시 주소는 비밀이다. 묻지 않고, 읽지 않고, 출력하지 않는다. `%APPDATA%\WinHUD\experiment-calendar.dat`를 열거나 풀지 않는다. 주소 입력은 사용자가 자기 터미널에서 한다.
- 설치(.NET SDK, PawnIO)와 관리자 승인은 사용자가 직접 한다. 명령을 알려주고 끝났다는 답을 기다린다.
- 명령은 PowerShell 기준으로 적었다. 셸이 bash면 `dotnet`과 `git` 명령은 그대로 쓰고, `Start-Process`처럼 PowerShell에만 있는 명령은 `powershell.exe -NoProfile -Command "…"`로 감싼다.
- 시제품이 예외로 죽으면 원인을 찾아 고친다(community-skills:systematic-debugging). 고친 것은 `fix(experiments): …` 메시지로 사용자 승인을 받아 커밋한다. 통과 기준이나 측정 방법은 바꾸지 않는다.
- 통과하지 못한 실험은 결과를 그대로 기록하고 멈춘다. 대안으로 넘어갈지는 사용자가 정한다.

### Task 6: PC 준비

**Files:** 없음

- [ ] **Step 1: .NET 10 SDK 확인**

```powershell
dotnet --version
```

Expected: `10.`으로 시작하는 버전. 명령이 없거나 버전이 낮으면 사용자에게 다음을 직접 실행해 달라고 하고, 새 터미널에서 다시 확인한다.

```powershell
winget install Microsoft.DotNet.SDK.10
```

- [ ] **Step 2: 레포 받기**

이미 받아 두었으면 그 폴더에서 `git fetch`만 한다.

```powershell
git clone https://github.com/jeongSeungha/WinHUD.git
cd WinHUD
git switch feature/pc-experiments
git pull --ff-only
```

- [ ] **Step 3: 빌드와 테스트**

```powershell
dotnet build WinHud.slnx --configuration Release
dotnet test WinHud.slnx --configuration Release --no-build
```

Expected: 빌드는 경고 0개, 오류 0개. 테스트는 `WinHud.Core.Tests` 143개와 `WinHud.Experiments.Tests` 39개가 모두 통과.

### Task 7: 실험 1 (전체 화면 반투명 창의 프레임)

**Files:**
- Create: `experiments/results/render.txt` (시제품이 만든다)

통과 기준: 반투명 창에서 평균 58프레임 이상이고 25ms보다 긴 프레임이 1% 이하이며(`verdict: PASS`), 사용자가 보기에 끊김이 없다.

- [ ] **Step 1: 사용자에게 알리기**

실험을 시작하면 화면 전체가 약 50초 동안 HUD 모양의 창으로 덮인다(반투명 23초, 불투명 23초). 그동안 링이 도는 것과 위에서 아래로 내려오는 선이 끊기는지 봐 달라고 한다. 게임이나 영상 변환처럼 무거운 작업은 끄고, 평소 쓰는 창들은 그대로 둔다. Esc를 누르면 멈춘다. 사용자가 준비됐다고 하면 다음으로 간다.

- [ ] **Step 2: 실행**

레포 폴더에서 실행한다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- render --out experiments/results/render.txt
```

Expected: 창 두 개가 차례로 떴다 닫히고 결과가 찍힌다. `screenPixels: 2560x1440`, `renderTier: 2`, `transparent.averageFps`와 `opaque.averageFps`에 수치, 마지막 줄 `verdict:`.

`screenPixels`가 `2560x1440`이 아니거나 `renderTier`가 2가 아니면 조건이 설계와 다른 것이므로 사용자에게 알리고 어떻게 할지 묻는다.

- [ ] **Step 3: 사용자의 관찰을 결과에 덧붙이기**

사용자에게 반투명 창(먼저 뜬 창)과 불투명 창(나중에 뜬 창)이 각각 부드러웠는지 묻는다. 답을 `smooth` 또는 `stutter`로 적는다.

```powershell
Add-Content experiments/results/render.txt "visual.transparent: smooth"
Add-Content experiments/results/render.txt "visual.opaque: smooth"
```

- [ ] **Step 4: 커밋**

```powershell
git add experiments/results/render.txt
git commit -m "docs(experiments): record render probe result"
```

### Task 8: 실험 2 (PawnIO로 센서 읽기)

**Files:**
- Create: `experiments/results/sensors.txt` (시제품이 만든다)

통과 기준: CPU 온도와 메인보드 쪽 팬 속도가 읽힌다(`verdict: PASS`).

결과 파일에는 CPU, 메인보드, GPU의 모델 이름이 들어간다. 커밋하기 전에 사용자에게 이 점을 알린다.

- [ ] **Step 1: PawnIO 설치 (사용자)**

PawnIO는 센서를 읽는 데 쓰는 커널 드라이버다. 사용자에게 다음 중 하나로 직접 설치해 달라고 한다. 공식 배포처는 https://pawnio.eu 이고 소스는 https://github.com/namazso/PawnIO 다.

```powershell
winget install namazso.PawnIO
```

- [ ] **Step 2: 관리자 권한으로 실행**

시제품이 관리자 권한으로 돌아야 한다. 아래 명령은 관리자 승인 창을 띄운다. 사용자에게 "예"를 눌러 달라고 한다. 새 창이 약 10초 떴다가 닫힌다.

```powershell
$exe = (Resolve-Path experiments/WinHud.Experiments/bin/Release/net10.0-windows/WinHud.Experiments.exe).Path
$out = Join-Path (Get-Location) 'experiments\results\sensors.txt'
Start-Process -FilePath $exe -ArgumentList 'sensors', '--out', "`"$out`"" -Verb RunAs -Wait
Get-Content $out
```

Expected: `elevated: yes`, `pawnIo: 2.2.0`(또는 그 뒤 버전), `sensor:` 줄 여러 개, `pipeMessageParses: yes`, `cpuTemperature: yes`, `motherboardFan: yes`, `verdict: PASS`.

- [ ] **Step 3: 통과하지 못했을 때**

- `elevated: no`: 승인 창에서 "예"를 누르지 않은 것이다. Step 2를 다시 한다.
- `pawnIo: not installed`: Step 1이 끝나지 않았다. 설치를 확인하고 다시 한다.
- `cpuTemperature: no` 또는 `motherboardFan: no`: 결과를 그대로 두고 Step 4로 가서 커밋한 뒤 멈추고 사용자에게 보고한다. 설계의 다음 수는 라이브러리를 `0.9.7-pre794`로 올려 HAWK 드라이버로 다시 해 보는 것인데, HAWK는 아직 평가하지 않은 다른 커널 드라이버(BlackSharp.Driver)를 PC에 올리므로 사용자가 하겠다고 할 때만 한다. 하게 되면 바꿀 것은 두 가지다: `WinHud.Experiments.csproj`의 `LibreHardwareMonitorLib` 버전을 `0.9.7-pre794`로, `SensorsCommand.Read`의 `computer.Open();` 바로 앞에 `LibreHardwareMonitor.KernelDriver.HardwareDriver.Kind = LibreHardwareMonitor.KernelDriver.HardwareDriverKind.Hawk;` 한 줄. 결과는 `experiments/results/sensors-hawk.txt`에 따로 남긴다.

- [ ] **Step 4: 커밋**

```powershell
git add experiments/results/sensors.txt
git commit -m "docs(experiments): record sensor probe result"
```

### Task 9: 실험 3 (Outlook 일정이 게시 주소에 반영되는 시간)

**Files:**
- Create: `experiments/results/calendar-1.txt`, `experiments/results/calendar-2.txt` (시제품이 만든다)

통과 기준: Outlook에 넣은 일정이 30분 안에 게시 주소에 나타난다(`verdict: PASS`). 두 번 재서 둘 다 통과해야 한다.

- [ ] **Step 1: 캘린더 게시와 주소 저장 (사용자)**

사용자에게 다음을 직접 해 달라고 한다.

1. Outlook 웹(https://outlook.live.com)에 개인 계정으로 들어간다.
2. 설정 → 캘린더 → 공유 캘린더 → "캘린더 게시"에서 캘린더를 고르고 권한을 "모든 세부 정보를 볼 수 있음"으로 한 뒤 게시한다.
3. 나온 링크 두 개 중 ICS 링크를 복사한다. 이 주소는 아는 사람 누구나 일정을 읽을 수 있으니 다른 곳에 붙여넣지 않는다.
4. Claude가 아닌 자기 PowerShell 창을 열어 레포 폴더에서 아래 명령을 실행하고, 물음에 주소를 붙여넣는다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- calendar-set
```

사용자가 "저장했습니다"가 나왔다고 하면 다음으로 간다.

- [ ] **Step 2: 주소가 읽히는지 확인**

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- calendar-check
```

Expected: `fetch: ok`, `eventsToday:`에 숫자. 사용자에게 오늘 일정 개수가 맞는지 묻는다.

`fetch: failed (응답이 ICS 형식이 아님)`이면 HTML 링크를 넣은 것이다. Step 1의 3번부터 다시 한다. `fetch: failed (http 404)` 같은 값이면 주소가 틀렸거나 게시가 취소된 것이다.

- [ ] **Step 3: 첫 번째 측정**

제목을 정한다. `WinHUD-TEST-` 뒤에 지금 시각 네 자리를 붙인다(예: 21시 5분이면 `WinHUD-TEST-2105`). 사용자에게 Outlook에서 이 제목 그대로 오늘 일정을 하나 만들어 달라고 한다. 시간은 지금부터 1시간 뒤, 길이는 30분이면 된다. 사용자가 저장했다고 하면 바로 실행한다. 최대 45분 걸리므로 백그라운드로 돌린다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- calendar-watch --marker WinHUD-TEST-2105 --out experiments/results/calendar-1.txt
```

Expected: 1분마다 `poll N HH:mm:ss not yet`이 찍히다가 `found`가 나오고, `elapsedMinutes:`에 걸린 시간, `verdict: PASS`.

- [ ] **Step 4: 두 번째 측정**

첫 번째가 끝나면 새 제목(지금 시각)으로 Step 3을 한 번 더 한다. 결과는 `experiments/results/calendar-2.txt`에 남긴다.

- [ ] **Step 5: 정리**

저장해 둔 주소를 지운다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- calendar-clear
```

사용자에게 Outlook에서 실험용 일정 두 개를 지워도 된다고 알린다. 게시는 본 구현에서 계속 쓰므로 그대로 둔다.

- [ ] **Step 6: 커밋하고 푸시**

```powershell
git add experiments/results/calendar-1.txt experiments/results/calendar-2.txt
git commit -m "docs(experiments): record calendar probe result"
git push
```

푸시한 뒤 사용자에게 세 실험의 `verdict`를 한 줄씩 보고하고, Mac의 세션에서 C 부분을 이어가면 된다고 알린다.

---

# C 부분: 결과를 설계에 반영 (Mac)

### Task 10: 결과 기록과 PR

**Files:**
- Modify: `docs/design.md`

- [ ] **Step 1: 결과 받기**

```bash
cd /Users/n22602016/project/WinHUD
git switch feature/pc-experiments
git pull --ff-only
ls experiments/results
```

Expected: `render.txt`, `sensors.txt`, `calendar-1.txt`, `calendar-2.txt`. 네 파일을 읽는다.

- [ ] **Step 2: 설계 9절에 결과 적기**

`docs/design.md` 9절의 표 아래에 다음 소제목과 표를 넣는다. 날짜는 각 결과 파일의 `time`, 수치는 결과 파일의 값이다.

```
### 실험 결과

| 실험 | 날짜 | 결과 | 결정 |
|---|---|---|---|
| 전체 화면 반투명 창 | (render.txt의 날짜) | 반투명 평균 (transparent.averageFps)프레임, 느린 프레임 (transparent.slowFramePercent)%, 눈으로 보기에 (visual.transparent). 불투명 평균 (opaque.averageFps)프레임 | (아래 규칙) |
| PawnIO 센서 | (sensors.txt의 날짜) | PawnIO (pawnIo), CPU 온도 (cpuTemperature), 메인보드 팬 (motherboardFan), GPU 팬 (gpuFan) | (아래 규칙) |
| Outlook 게시 주소 | (calendar-1.txt의 날짜) | 반영까지 (calendar-1의 elapsedMinutes)분, (calendar-2의 elapsedMinutes)분 | (아래 규칙) |

원자료는 `experiments/results/`에 있다.
```

"결정" 칸에 적을 말:

| 실험 | 결과 | 결정 칸 | 설계의 다른 곳 |
|---|---|---|---|
| 1 | `verdict: PASS`이고 `visual.transparent: smooth` | 반투명 바탕 유지 | 4절의 "9절의 실험에서 성능이 나오지 않으면 불투명으로 바꾼다."를 "9절의 실험에서 60프레임이 유지되는 것을 확인했다."로 바꾼다 |
| 1 | 반투명은 통과하지 못했고 불투명은 `opaque.pass: yes` | 전체 화면 바탕을 불투명으로 변경 | 4절의 "바탕은 어두운 반투명이라 뒤쪽 창이 흐리게 비쳐 보인다. 9절의 실험에서 성능이 나오지 않으면 불투명으로 바꾼다."를 "바탕은 불투명한 어두운 색이다. 9절의 실험에서 반투명 창이 60프레임을 유지하지 못했다."로 바꾸고, 6절 설정 표에서 `fullscreen.opacity` 줄을 지운다. 4절 스타일 항목의 "어두운 반투명 바탕에 청록 계열의 얇은 선."을 "어두운 바탕에 청록 계열의 얇은 선. 오버레이의 바탕은 반투명이다."로 바꾼다. `HudSettings`에서 이 설정을 없애는 것은 계획 4의 작업으로 9절 결과 표 아래에 한 줄 적어 둔다 |
| 1 | 둘 다 통과하지 못함 | 적지 않는다 | 멈추고 사용자와 원인을 본다 |
| 2 | `verdict: PASS` | PawnIO 사용 | 없음 |
| 2 | 통과하지 못함 | 사용자가 정한 대로 | 멈추고 사용자와 정한다(HAWK로 다시 해 보기, 온도·팬을 1단계에서 빼기) |
| 3 | 두 번 다 `verdict: PASS` | 게시 주소(ICS) 방식 유지 | 없음 |
| 3 | 한 번이라도 통과하지 못함 | 사용자가 정한 대로 | 멈추고 사용자와 정한다(조회 주기와 기대치를 바꾸기, Graph API 연동을 다시 검토하기) |

- [ ] **Step 3: 커밋하고 푸시**

```bash
git add docs/design.md
git commit -m "docs(design): record PC experiment results"
git push
scripts/ci-wait.sh
```

Expected: 통과.

- [ ] **Step 4: PR 만들기**

본문의 "결과" 아래 세 줄은 Step 2에서 적은 결정을 한 줄씩 옮긴다.

```bash
gh pr create --base develop --head feature/pc-experiments \
  --title "feat(experiments): add PC experiment probes and results" \
  --body "$(cat <<'EOF'
## 요약

- 설계 9절의 실험 세 가지를 돌리는 시제품(`experiments/WinHud.Experiments`)을 추가했습니다.
- PC에서 돌린 결과를 `experiments/results/`에 남기고 설계 문서 9절에 반영했습니다.
- 계획 문서: `docs/plans/02-experiments.md`

## 결과

- 전체 화면 반투명 창:
- PawnIO 센서:
- Outlook 게시 주소:

## 확인

- 자동 빌드에서 단위 테스트 통과 (Core 143개, 실험 39개)

## 다음

- 계획 3: Windows 수집기와 센서 도우미
- 계획 4: 화면과 앱

🤖 Generated with [Claude Code](https://claude.com/claude-code)
EOF
)"
```

PR을 연 뒤 자동 빌드 상태를 확인한다. 병합은 사용자가 한다.

---

## 계획에서 정한 것 (설계 문서에 없던 세부)

- 실험 시제품은 `experiments/`에 두고 실험이 끝난 뒤에도 기록으로 남긴다. 본 구현(`src/`)은 이 코드를 참조하지 않는다.
- "60프레임 유지"는 평균 58프레임 이상, 25ms보다 긴 프레임 1% 이하, 눈으로 보기에 끊김 없음의 세 가지로 본다. 한 창마다 3초 준비 뒤 20초를 잰다.
- 실험 1은 반투명 창과 불투명 창을 둘 다 잰다. 반투명이 안 될 때 불투명이 되는지를 같이 알기 위해서다.
- 실험 1의 화면은 본 구현의 화면이 아니라 비슷한 부하를 주는 흉내다: 회전하는 링 세 개, 스캔 라인, 테두리가 그려지는 패널 세 개, 글자 약 30줄.
- 실험 2의 통과는 CPU 온도와 메인보드 쪽 팬이 둘 다 읽히는 것이다. GPU 팬만 읽히는 경우는 통과로 치지 않는다.
- 실험 2에서 읽는 것은 CPU, 메인보드, GPU다. 수랭 컨트롤러 같은 별도 장치는 읽지 않는다.
- HAWK 드라이버로 다시 해 보는 것은 자동으로 하지 않고 사용자가 정한다. 시험판 라이브러리와 평가하지 않은 커널 드라이버를 쓰게 되기 때문이다.
- 실험 3은 두 번 잰다. 1분마다 확인하고 45분까지 기다린다.
- 실험용 일정 주소는 `%APPDATA%\WinHUD\experiment-calendar.dat`에 DPAPI로 암호화해 두고 실험이 끝나면 지운다. 본 구현의 `secrets.dat` 형식은 계획 4에서 정한다.
- 자동 빌드에서 실험 1과 2의 시제품을 짧게 실제로 돌려 본다. 통과 여부는 보지 않고 죽지 않는지만 본다.
