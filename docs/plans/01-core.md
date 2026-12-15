# 기반과 Core 구현 계획 (계획 1/4)

> **For agentic workers:** REQUIRED SUB-SKILL: Use community-skills:subagent-driven-development (recommended) or community-skills:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 솔루션 뼈대와 푸시할 때 도는 자동 빌드를 만들고, Windows 없이 테스트되는 `WinHud.Core` 라이브러리를 완성한다.

**Architecture:** `WinHud.Core`는 플랫폼에 의존하지 않는 net10.0 라이브러리다. 수집기가 읽은 값은 `PollScheduler`가 주기에 맞춰 `SnapshotStore`에 넣고, 화면은 저장소만 본다. 시간은 `TimeProvider`, 인터넷은 `HttpClient`로 받아서 테스트에서 가짜로 바꾼다.

**Tech Stack:** C#, .NET 10, xUnit 2.9.3, Microsoft.Extensions.TimeProvider.Testing 10.11.1, Ical.Net 5.2.4, GitHub Actions(windows-latest)

**Spec:** [docs/design.md](../design.md)

## 전체 계획에서의 위치

| 계획 | 내용 | 상태 |
|---|---|---|
| 1 | 기반과 Core (이 문서) | 작성됨 |
| 2 | PC 실험 시제품 세 가지 (설계 9절) | 계획 1 뒤에 작성 |
| 3 | Windows 수집기와 센서 도우미 | 계획 2의 결과를 보고 작성 |
| 4 | 화면과 앱: WPF 창, 단축키, 트레이, 로그, 일정 주소 저장 | 계획 2의 결과를 보고 작성 |

계획 2의 실험 결과에 따라 설계가 바뀔 수 있어서 계획 3과 4는 미리 쓰지 않는다.

## Global Constraints

- 대상 프레임워크는 `net10.0`이다. `WinHud.Core`에는 Windows 전용 API를 쓰지 않는다.
- 이 Mac에는 .NET을 설치하지 않는다. 빌드와 테스트는 GitHub Actions에서만 돈다. 각 단계의 확인은 푸시한 뒤 `scripts/ci-wait.sh`로 한다. 한 번에 몇 분 걸린다.
- 브랜치: `main`에서 `develop`을 만들고, 작업은 `feature/core-foundation`에서 한다. 끝나면 `develop`으로 PR을 올린다. 병합은 사용자가 한다.
- 커밋 메시지는 `type(scope): subject` 한 줄, 영어, 본문과 Co-Authored-By 없음. 이 문서에 적힌 메시지를 그대로 쓴다.
- 이력은 항목마다 최근 120개. 실패 후 재시도 간격은 실패할 때마다 두 배, 최대 1분. 값이 주기의 3배 넘게 갱신되지 않으면 오래된 값이다.
- 설정 기본값: `overlay.edge=right`, `overlay.offsetY=120`, `overlay.opacity=0.6`, `overlay.hideOnFullscreenApp=true`, `fullscreen.opacity=0.75`, `hotkey=Ctrl+Alt+H`, `thresholds.warn=80`, `thresholds.critical=95`, `ping.host=1.1.1.1`, `sensor.driver=pawnio`, 날씨 좌표는 없음.
- 일정 주소, 개인 좌표 같은 개인 값은 레포에 넣지 않는다. 테스트 자료는 지어낸 값만 쓴다.
- 일정 주소와 일정 제목은 로그와 예외 메시지에 넣지 않는다.
- 테스트 이름은 영어, 화면에 나오는 문자열은 한국어.

## 파일 구조

```
.gitattributes
.gitignore
global.json
Directory.Build.props
WinHud.slnx
settings.example.json
scripts/ci-wait.sh
.github/workflows/build.yml
src/WinHud.Core/
  WinHud.Core.csproj
  Metrics/MetricKey.cs          항목 이름과 값의 타입
  Metrics/MetricReading.cs      값 하나: 수치, 시각, 상태
  Metrics/SnapshotStore.cs      최신 값, 마지막 성공 값, 이력 120개, 변경 알림
  Metrics/IMetricSource.cs      수집기의 공통 모양
  Metrics/MetricSource.cs       값 하나를 읽어 저장소에 넣는 수집기 기반 클래스
  Metrics/PollScheduler.cs      구독한 수집기만 주기대로 읽고 실패하면 간격을 늘림
  Display/Thresholds.cs         경고 색 판정
  Display/Freshness.cs          오래된 값 판정
  Display/DisplayFormat.cs      표시 형식
  Sensors/SensorMessage.cs      도우미와 HUD 사이의 메시지 형식과 검증
  Settings/HudSettings.cs       설정 값과 기본값
  Settings/SettingsLoader.cs    설정 파일 읽기와 검증
  Online/WeatherReport.cs       날씨 값과 날씨 코드 설명
  Online/WeatherClient.cs       Open-Meteo 조회와 해석
  Online/AgendaItem.cs          일정 하나
  Online/CalendarClient.cs      ICS 조회와 해석
tests/WinHud.Core.Tests/
  WinHud.Core.Tests.csproj
  StubHandler.cs                가짜 HTTP 응답
  Fixtures/openmeteo-forecast.json
  Fixtures/outlook-calendar.ics
  Metrics/…Tests.cs, Display/…Tests.cs, Sensors/…Tests.cs, Settings/…Tests.cs, Online/…Tests.cs
```

## 시작 전 준비

- [ ] **브랜치 만들기**

```bash
cd /Users/n22602016/project/WinHUD
git switch -c develop main
git push -u origin develop
git switch -c feature/core-foundation
```

- [ ] **설계 문서를 결정에 맞게 고치기**

구현을 시작했고 Mac에 .NET을 설치하지 않기로 했으므로 `docs/design.md`의 일곱 군데를 바꾼다. 각 항목의 첫 줄을 찾아 둘째 줄로 바꾼다.

머리말의 상태:
```
- 상태: 설계 완료, 구현은 시작하지 않음 (시작 시기 미정)
- 상태: 구현 중 (2026-12-15 시작). 구현 계획은 docs/plans/에 있다.
```

1절 결정 요약의 개발 환경:
```
| 개발 환경 | Mac에서 작성, GitHub로 올린 뒤 Windows PC에서 빌드·실행 |
| 개발 환경 | Mac에서 작성(Mac에는 .NET을 설치하지 않음), GitHub에 올리면 자동 빌드가 테스트를 돌리고, 실행은 Windows PC에서 함 |
```

3절 프로젝트의 첫 문장:
```
Mac에서 테스트되는 부분과 Windows에서만 도는 부분을 프로젝트 단위로 나눈다.
Windows 없이 테스트되는 부분과 Windows에서만 도는 부분을 프로젝트 단위로 나눈다.
```

3절 프로젝트 표의 머리:
```
| 프로젝트 | 대상 | 역할 | Mac에서 테스트 |
| 프로젝트 | 대상 | 역할 | Windows 없이 테스트 |
```

8절의 첫 소제목. 바꾼 소제목 바로 아래에 "Mac에는 .NET을 설치하지 않으므로 이 테스트는 아래의 자동 빌드에서 돈다."를 한 문단으로 넣는다.
```
### Mac에서 자동 테스트 (`WinHud.Core.Tests`)
### 자동 테스트 (`WinHud.Core.Tests`)
```

8절 "푸시할 때 자동 빌드"의 본문:
```
GitHub Actions의 Windows 환경에서 전체 솔루션을 빌드하고 테스트를 돌린다. Mac에서 쓴 WPF 코드가 컴파일되는지 PC로 가기 전에 확인하는 용도다.
GitHub Actions의 Windows 환경에서 전체 솔루션을 빌드하고 테스트를 돌린다. 위의 자동 테스트가 도는 곳이고, Mac에서 쓴 WPF 코드가 컴파일되는지 PC로 가기 전에 확인하는 용도이기도 하다.
```

11절의 .NET 10 SDK:
```
| .NET 10 SDK | 빌드와 테스트 | Mac과 PC 양쪽에 설치한다. 2026-12-15 기준 Mac에는 설치되어 있지 않다 |
| .NET 10 SDK | 빌드와 테스트 | PC에 설치한다. Mac에는 설치하지 않고 GitHub 자동 빌드를 쓴다 |
```

```bash
git add docs/design.md
git commit -m "docs(design): record CI-only testing and start of implementation"
```

- [ ] **이 계획 문서 커밋**

```bash
git add docs/plans/01-core.md
git commit -m "docs(plan): add core foundation implementation plan"
```

---

### Task 1: 솔루션 뼈대, 자동 빌드, MetricKey와 MetricReading

**Files:**
- Create: `.gitattributes`, `.gitignore`, `global.json`, `Directory.Build.props`, `WinHud.slnx`, `scripts/ci-wait.sh`, `.github/workflows/build.yml`
- Create: `src/WinHud.Core/WinHud.Core.csproj`, `src/WinHud.Core/Metrics/MetricKey.cs`, `src/WinHud.Core/Metrics/MetricReading.cs`
- Create: `tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj`
- Test: `tests/WinHud.Core.Tests/Metrics/MetricReadingTests.cs`

**Interfaces:**
- Consumes: 없음
- Produces:
  - `WinHud.Core.Metrics.MetricKey<T>(string Name)` (record)
  - `enum ReadingStatus { Ok, Failed, Unsupported }`
  - `readonly record struct MetricReading<T>(T? Value, DateTimeOffset Time, ReadingStatus Status)`, 정적 생성 `Ok(T value, DateTimeOffset time)`, `Failed(DateTimeOffset time)`, `Unsupported(DateTimeOffset time)`, 속성 `bool IsOk`
  - `scripts/ci-wait.sh`: 현재 커밋의 자동 빌드가 끝날 때까지 기다린다. 통과하면 테스트 요약 줄을 출력하고 0을, 실패하면 실패 로그의 끝부분을 출력하고 1을 돌려준다

- [ ] **Step 1: 뼈대 파일 작성**

`.gitattributes`
```
* text=auto
*.sh text eol=lf
```

`.gitignore`
```
bin/
obj/
.vs/
*.user
TestResults/
.DS_Store
```

`global.json`
```json
{
  "sdk": {
    "version": "10.0.100",
    "rollForward": "latestFeature"
  }
}
```

`Directory.Build.props`
```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
```

`WinHud.slnx`
```xml
<Solution>
  <Folder Name="/src/">
    <Project Path="src/WinHud.Core/WinHud.Core.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj" />
  </Folder>
</Solution>
```

`src/WinHud.Core/WinHud.Core.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <RootNamespace>WinHud.Core</RootNamespace>
  </PropertyGroup>
</Project>
```

`tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <RootNamespace>WinHud.Core.Tests</RootNamespace>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.11.1" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/WinHud.Core/WinHud.Core.csproj" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
    <None Update="Fixtures/**/*" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
```

`.github/workflows/build.yml`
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
```

`scripts/ci-wait.sh`
```bash
#!/usr/bin/env bash
# 현재 커밋의 GitHub Actions 실행이 끝날 때까지 기다린다.
# 통과하면 테스트 요약 줄을 출력하고 0을, 실패하면 실패 로그의 끝부분을 출력하고 1을 돌려준다.
set -euo pipefail

sha="$(git rev-parse HEAD)"
id=""
for _ in $(seq 1 30); do
  id="$(gh run list --commit "$sha" --limit 1 --json databaseId --jq '.[0].databaseId // empty')"
  [ -n "$id" ] && break
  sleep 2
done

if [ -z "$id" ]; then
  echo "no workflow run found for $sha" >&2
  exit 2
fi

if gh run watch "$id" --exit-status --interval 10 >/dev/null; then
  gh run view "$id" --log | grep -E 'Passed!|Failed!|Test summary:' | tail -n 3 || true
  echo "run $id passed"
else
  gh run view "$id" --log-failed | tail -n 100
  exit 1
fi
```

실행 권한을 준다.

```bash
chmod +x scripts/ci-wait.sh
```

- [ ] **Step 2: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Metrics/MetricReadingTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricReadingTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 15, 12, 0, 0, TimeSpan.FromHours(9));

    [Fact]
    public void Ok_carries_value_time_and_ok_status()
    {
        var reading = MetricReading<double>.Ok(23.5, Noon);

        Assert.Equal(23.5, reading.Value);
        Assert.Equal(Noon, reading.Time);
        Assert.Equal(ReadingStatus.Ok, reading.Status);
        Assert.True(reading.IsOk);
    }

    [Fact]
    public void Failed_has_no_value_and_failed_status()
    {
        var reading = MetricReading<string>.Failed(Noon);

        Assert.Null(reading.Value);
        Assert.Equal(Noon, reading.Time);
        Assert.Equal(ReadingStatus.Failed, reading.Status);
        Assert.False(reading.IsOk);
    }

    [Fact]
    public void Unsupported_has_unsupported_status()
    {
        var reading = MetricReading<double>.Unsupported(Noon);

        Assert.Equal(ReadingStatus.Unsupported, reading.Status);
        Assert.False(reading.IsOk);
    }

    [Fact]
    public void Keys_with_the_same_name_are_equal()
    {
        Assert.Equal(new MetricKey<double>("cpu.total"), new MetricKey<double>("cpu.total"));
        Assert.NotEqual(new MetricKey<double>("cpu.total"), new MetricKey<double>("gpu.total"));
    }
}
```

- [ ] **Step 3: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add .gitattributes .gitignore global.json Directory.Build.props WinHud.slnx scripts .github src tests
git commit -m "chore(build): add solution skeleton and CI workflow"
git push -u origin feature/core-foundation
scripts/ci-wait.sh
```

Expected: 실패. Build 단계에서 `error CS0234`로 `WinHud.Core` 네임스페이스에 `Metrics`가 없다고 나온다. Restore 단계나 워크플로 자체가 실패하면 뼈대 파일의 오류이므로 그것부터 고친다.

- [ ] **Step 4: 구현**

`src/WinHud.Core/Metrics/MetricKey.cs`
```csharp
namespace WinHud.Core.Metrics;

/// <summary>항목의 이름. 타입 인자가 그 항목의 값 타입을 정한다.</summary>
public sealed record MetricKey<T>(string Name);
```

`src/WinHud.Core/Metrics/MetricReading.cs`
```csharp
namespace WinHud.Core.Metrics;

public enum ReadingStatus
{
    Ok,
    Failed,
    Unsupported,
}

/// <summary>값 하나. 수치, 읽은 시각, 상태를 함께 가진다.</summary>
public readonly record struct MetricReading<T>(T? Value, DateTimeOffset Time, ReadingStatus Status)
{
    public bool IsOk => Status == ReadingStatus.Ok;

    public static MetricReading<T> Ok(T value, DateTimeOffset time) => new(value, time, ReadingStatus.Ok);

    public static MetricReading<T> Failed(DateTimeOffset time) => new(default, time, ReadingStatus.Failed);

    public static MetricReading<T> Unsupported(DateTimeOffset time) => new(default, time, ReadingStatus.Unsupported);
}
```

- [ ] **Step 5: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/Metrics
git commit -m "feat(core): add metric key and reading types"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 4개.

---

### Task 2: SnapshotStore

**Files:**
- Create: `src/WinHud.Core/Metrics/SnapshotStore.cs`
- Test: `tests/WinHud.Core.Tests/Metrics/SnapshotStoreTests.cs`

**Interfaces:**
- Consumes: `MetricKey<T>`, `MetricReading<T>`
- Produces: `sealed class SnapshotStore`
  - `const int HistoryCapacity = 120`
  - `void Publish<T>(MetricKey<T> key, MetricReading<T> reading)`
  - `bool TryGetLatest<T>(MetricKey<T> key, out MetricReading<T> reading)`
  - `bool TryGetLastOk<T>(MetricKey<T> key, out MetricReading<T> reading)`: 마지막으로 성공한 값. 이력에서 밀려나도 남는다. 인터넷이 끊겼을 때 날씨와 일정의 마지막 값과 받은 시각을 보여주는 데 쓴다.
  - `IReadOnlyList<MetricReading<T>> History<T>(MetricKey<T> key)` (오래된 것부터)
  - `event Action<string>? Changed` (인자는 항목 이름)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Metrics/SnapshotStoreTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class SnapshotStoreTests
{
    private static readonly MetricKey<double> Cpu = new("cpu.total");
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static MetricReading<double> At(int second, double value) =>
        MetricReading<double>.Ok(value, Start.AddSeconds(second));

    [Fact]
    public void Latest_is_missing_before_anything_is_published()
    {
        var store = new SnapshotStore();

        Assert.False(store.TryGetLatest(Cpu, out _));
        Assert.Empty(store.History(Cpu));
    }

    [Fact]
    public void Latest_returns_the_most_recent_reading()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        store.Publish(Cpu, At(1, 20));

        Assert.True(store.TryGetLatest(Cpu, out var latest));
        Assert.Equal(At(1, 20), latest);
    }

    [Fact]
    public void History_is_ordered_oldest_first()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        store.Publish(Cpu, At(1, 20));
        store.Publish(Cpu, At(2, 30));

        Assert.Equal(new List<double> { 10, 20, 30 }, store.History(Cpu).Select(r => r.Value).ToList());
    }

    [Fact]
    public void History_keeps_only_the_latest_120_readings()
    {
        var store = new SnapshotStore();
        for (var i = 0; i < SnapshotStore.HistoryCapacity + 5; i++)
        {
            store.Publish(Cpu, At(i, i));
        }

        var history = store.History(Cpu);
        Assert.Equal(120, history.Count);
        Assert.Equal(At(5, 5), history[0]);
        Assert.Equal(At(124, 124), history[^1]);
    }

    [Fact]
    public void Failed_readings_are_kept_in_history()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        store.Publish(Cpu, MetricReading<double>.Failed(Start.AddSeconds(1)));

        Assert.True(store.TryGetLatest(Cpu, out var latest));
        Assert.Equal(ReadingStatus.Failed, latest.Status);
        Assert.Equal(2, store.History(Cpu).Count);
    }

    [Fact]
    public void Last_ok_is_missing_until_a_reading_succeeds()
    {
        var store = new SnapshotStore();
        Assert.False(store.TryGetLastOk(Cpu, out _));

        store.Publish(Cpu, MetricReading<double>.Failed(Start));

        Assert.False(store.TryGetLastOk(Cpu, out _));
    }

    [Fact]
    public void Last_ok_survives_any_number_of_later_failures()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        for (var i = 1; i <= SnapshotStore.HistoryCapacity + 5; i++)
        {
            store.Publish(Cpu, MetricReading<double>.Failed(Start.AddSeconds(i)));
        }

        Assert.True(store.TryGetLastOk(Cpu, out var lastOk));
        Assert.Equal(At(0, 10), lastOk);
        Assert.True(store.TryGetLatest(Cpu, out var latest));
        Assert.Equal(ReadingStatus.Failed, latest.Status);
    }

    [Fact]
    public void Changed_is_raised_with_the_metric_name()
    {
        var store = new SnapshotStore();
        var names = new List<string>();
        store.Changed += names.Add;

        store.Publish(Cpu, At(0, 10));

        Assert.Equal(new List<string> { "cpu.total" }, names);
    }

    [Fact]
    public void Reusing_a_name_with_another_value_type_is_rejected()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        var clash = new MetricKey<string>("cpu.total");

        Assert.Throws<InvalidOperationException>(
            () => store.Publish(clash, MetricReading<string>.Ok("x", Start)));
    }
}
```

- [ ] **Step 2: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add tests/WinHud.Core.Tests/Metrics/SnapshotStoreTests.cs
git commit -m "test(core): add snapshot store tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0246`으로 `SnapshotStore`를 찾을 수 없다고 나온다.

- [ ] **Step 3: 구현**

`src/WinHud.Core/Metrics/SnapshotStore.cs`
```csharp
namespace WinHud.Core.Metrics;

/// <summary>항목별 최신 값, 마지막으로 성공한 값, 최근 이력을 보관하고, 값이 들어오면 알린다.</summary>
public sealed class SnapshotStore
{
    public const int HistoryCapacity = 120;

    private readonly object _gate = new();
    private readonly Dictionary<string, object> _series = new();

    /// <summary>값이 새로 들어올 때마다 항목 이름과 함께 불린다. 값을 넣은 스레드에서 불린다.</summary>
    public event Action<string>? Changed;

    public void Publish<T>(MetricKey<T> key, MetricReading<T> reading)
    {
        lock (_gate)
        {
            var series = Find(key);
            if (series is null)
            {
                series = new Series<T>();
                _series[key.Name] = series;
            }

            if (series.Items.Count == HistoryCapacity)
            {
                series.Items.RemoveAt(0);
            }

            series.Items.Add(reading);
            if (reading.IsOk)
            {
                series.LastOk = reading;
            }
        }

        Changed?.Invoke(key.Name);
    }

    public bool TryGetLatest<T>(MetricKey<T> key, out MetricReading<T> reading)
    {
        lock (_gate)
        {
            var series = Find(key);
            if (series is not null && series.Items.Count > 0)
            {
                reading = series.Items[^1];
                return true;
            }
        }

        reading = default;
        return false;
    }

    /// <summary>마지막으로 성공한 값. 그 뒤에 실패가 이어져 이력에서 밀려나도 남아 있다.</summary>
    public bool TryGetLastOk<T>(MetricKey<T> key, out MetricReading<T> reading)
    {
        lock (_gate)
        {
            var series = Find(key);
            if (series is not null && series.LastOk.HasValue)
            {
                reading = series.LastOk.Value;
                return true;
            }
        }

        reading = default;
        return false;
    }

    public IReadOnlyList<MetricReading<T>> History<T>(MetricKey<T> key)
    {
        lock (_gate)
        {
            var series = Find(key);
            return series is null ? Array.Empty<MetricReading<T>>() : series.Items.ToArray();
        }
    }

    private Series<T>? Find<T>(MetricKey<T> key)
    {
        if (!_series.TryGetValue(key.Name, out var existing))
        {
            return null;
        }

        return existing as Series<T>
            ?? throw new InvalidOperationException($"Metric '{key.Name}' already holds a different value type.");
    }

    private sealed class Series<T>
    {
        public List<MetricReading<T>> Items { get; } = new();

        public MetricReading<T>? LastOk { get; set; }
    }
}
```

- [ ] **Step 4: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/Metrics/SnapshotStore.cs
git commit -m "feat(core): add snapshot store with capped history"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 13개.

---

### Task 3: 수집기 모양과 PollScheduler

**Files:**
- Create: `src/WinHud.Core/Metrics/IMetricSource.cs`, `src/WinHud.Core/Metrics/MetricSource.cs`, `src/WinHud.Core/Metrics/PollScheduler.cs`
- Test: `tests/WinHud.Core.Tests/Metrics/PollSchedulerTests.cs`, `tests/WinHud.Core.Tests/Metrics/MetricSourceTests.cs`

**Interfaces:**
- Consumes: `MetricKey<T>`, `MetricReading<T>`, `SnapshotStore`
- Produces:
  - `interface IMetricSource { string Name { get; } TimeSpan Interval { get; } Task PollAsync(CancellationToken cancellationToken); void PublishFailed(); void PublishUnsupported(); }`
  - `abstract class MetricSource<T> : IMetricSource`, 생성자 `(MetricKey<T> key, TimeSpan interval, SnapshotStore store, TimeProvider time)`, 구현할 것은 `protected abstract Task<T> ReadAsync(CancellationToken cancellationToken)`. 읽기 실패는 예외로 알리고, 지원하지 않는 환경이면 `NotSupportedException`을 던진다.
  - `sealed class PollScheduler`
    - 생성자 `(IEnumerable<IMetricSource> sources, TimeProvider time)`
    - `IDisposable Subscribe(string sourceName)`: 구독자가 있는 수집기만 읽는다. 모르는 이름이면 `ArgumentException`.
    - `Task TickAsync(CancellationToken cancellationToken = default)`: 지금 읽을 때가 된 수집기를 읽기 시작하고, 이번에 시작한 읽기가 모두 끝나면 완료된다.
    - `Task RunAsync(CancellationToken cancellationToken)`: 250ms마다 `TickAsync`를 부른다. 취소되면 조용히 끝난다.
    - `static TimeSpan RetryDelay(TimeSpan interval, int failures)`
    - `event Action<string, Exception>? PollFailed`
    - `static readonly TimeSpan MaxRetryDelay`(1분), `TickPeriod`(250ms)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Metrics/PollSchedulerTests.cs`
```csharp
using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class PollSchedulerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _time = new(Start);

    private sealed class FakeSource : IMetricSource
    {
        private int _polls;

        public FakeSource(string name, TimeSpan interval)
        {
            Name = name;
            Interval = interval;
        }

        public string Name { get; }
        public TimeSpan Interval { get; }
        public int Polls => Volatile.Read(ref _polls);
        public int FailedPublished { get; private set; }
        public int UnsupportedPublished { get; private set; }
        public Exception? Error { get; set; }
        public TaskCompletionSource? Gate { get; set; }

        public async Task PollAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _polls);
            if (Gate is { } gate)
            {
                await gate.Task;
            }

            if (Error is { } error)
            {
                throw error;
            }
        }

        public void PublishFailed() => FailedPublished++;

        public void PublishUnsupported() => UnsupportedPublished++;
    }

    private PollScheduler SchedulerFor(FakeSource source) => new(new IMetricSource[] { source }, _time);

    [Fact]
    public async Task Unsubscribed_source_is_not_polled()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);

        await scheduler.TickAsync();

        Assert.Equal(0, source.Polls);
    }

    [Fact]
    public async Task Subscribed_source_is_polled_on_the_first_tick()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("cpu");

        await scheduler.TickAsync();

        Assert.Equal(1, source.Polls);
    }

    [Fact]
    public async Task Source_is_polled_again_only_after_its_interval()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("cpu");
        await scheduler.TickAsync();

        _time.Advance(TimeSpan.FromMilliseconds(900));
        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);
    }

    [Fact]
    public async Task Failure_is_published_reported_and_retried_with_doubling_delay()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1)) { Error = new InvalidOperationException("boom") };
        var scheduler = SchedulerFor(source);
        var reported = new List<string>();
        scheduler.PollFailed += (name, _) => reported.Add(name);
        using var subscription = scheduler.Subscribe("cpu");

        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);
        Assert.Equal(1, source.FailedPublished);
        Assert.Equal(new List<string> { "cpu" }, reported);

        _time.Advance(TimeSpan.FromMilliseconds(1900));
        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(3900));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await scheduler.TickAsync();
        Assert.Equal(3, source.Polls);
        Assert.Equal(3, source.FailedPublished);
    }

    [Fact]
    public async Task Success_after_failures_returns_to_the_normal_interval()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1)) { Error = new InvalidOperationException("boom") };
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("cpu");
        await scheduler.TickAsync();

        source.Error = null;
        _time.Advance(TimeSpan.FromSeconds(2));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(3, source.Polls);
    }

    [Fact]
    public async Task Unsupported_source_is_published_once_and_never_polled_again()
    {
        var source = new FakeSource("gpu", TimeSpan.FromSeconds(1)) { Error = new NotSupportedException() };
        var scheduler = SchedulerFor(source);
        var reported = new List<string>();
        scheduler.PollFailed += (name, _) => reported.Add(name);
        using var subscription = scheduler.Subscribe("gpu");

        await scheduler.TickAsync();
        _time.Advance(TimeSpan.FromMinutes(10));
        await scheduler.TickAsync();

        Assert.Equal(1, source.Polls);
        Assert.Equal(1, source.UnsupportedPublished);
        Assert.Equal(0, source.FailedPublished);
        Assert.Empty(reported);
    }

    [Fact]
    public async Task Polling_stops_when_the_last_subscription_is_disposed()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);
        var first = scheduler.Subscribe("cpu");
        var second = scheduler.Subscribe("cpu");
        await scheduler.TickAsync();

        first.Dispose();
        first.Dispose();
        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        second.Dispose();
        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);
    }

    [Fact]
    public async Task A_poll_still_running_is_not_started_twice()
    {
        var gate = new TaskCompletionSource();
        var source = new FakeSource("ping", TimeSpan.FromSeconds(1)) { Gate = gate };
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("ping");

        var firstTick = scheduler.TickAsync();
        _time.Advance(TimeSpan.FromSeconds(5));
        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);

        gate.SetResult();
        await firstTick;
        source.Gate = null;
        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);
    }

    [Fact]
    public void Subscribing_to_an_unknown_source_is_rejected()
    {
        var scheduler = SchedulerFor(new FakeSource("cpu", TimeSpan.FromSeconds(1)));

        Assert.Throws<ArgumentException>(() => scheduler.Subscribe("nope"));
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(1, 2, 4)]
    [InlineData(1, 5, 32)]
    [InlineData(1, 6, 60)]
    [InlineData(1, 40, 60)]
    [InlineData(5, 3, 40)]
    [InlineData(900, 1, 60)]
    public void Retry_delay_doubles_per_failure_and_is_capped_at_one_minute(int intervalSeconds, int failures, int expectedSeconds)
    {
        var delay = PollScheduler.RetryDelay(TimeSpan.FromSeconds(intervalSeconds), failures);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), delay);
    }

    [Fact]
    public async Task RunAsync_polls_subscribed_sources_until_cancelled()
    {
        var source = new FakeSource("cpu", TimeSpan.FromHours(1));
        var scheduler = new PollScheduler(new IMetricSource[] { source }, TimeProvider.System);
        using var subscription = scheduler.Subscribe("cpu");
        using var cancellation = new CancellationTokenSource();

        var run = scheduler.RunAsync(cancellation.Token);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (source.Polls == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        cancellation.Cancel();
        await run;

        Assert.Equal(1, source.Polls);
    }
}
```

`tests/WinHud.Core.Tests/Metrics/MetricSourceTests.cs`
```csharp
using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricSourceTests
{
    private static readonly MetricKey<double> Cpu = new("cpu.total");
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _time = new(Start);
    private readonly SnapshotStore _store = new();

    private sealed class ScriptedSource : MetricSource<double>
    {
        public ScriptedSource(SnapshotStore store, TimeProvider time)
            : base(Cpu, TimeSpan.FromSeconds(1), store, time)
        {
        }

        public Func<double> Next { get; set; } = () => 0.0;

        protected override Task<double> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Next());
    }

    [Fact]
    public void Name_and_interval_come_from_the_constructor()
    {
        var source = new ScriptedSource(_store, _time);

        Assert.Equal("cpu.total", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    [Fact]
    public async Task Poll_publishes_an_ok_reading_stamped_with_the_current_time()
    {
        var source = new ScriptedSource(_store, _time) { Next = () => 42.0 };
        _time.Advance(TimeSpan.FromSeconds(3));

        await source.PollAsync(CancellationToken.None);

        Assert.True(_store.TryGetLatest(Cpu, out var reading));
        Assert.Equal(MetricReading<double>.Ok(42.0, Start.AddSeconds(3)), reading);
    }

    [Fact]
    public void PublishFailed_and_PublishUnsupported_record_the_status()
    {
        var source = new ScriptedSource(_store, _time);

        source.PublishFailed();
        Assert.True(_store.TryGetLatest(Cpu, out var failed));
        Assert.Equal(ReadingStatus.Failed, failed.Status);

        source.PublishUnsupported();
        Assert.True(_store.TryGetLatest(Cpu, out var unsupported));
        Assert.Equal(ReadingStatus.Unsupported, unsupported.Status);
    }

    [Fact]
    public async Task Scheduler_turns_a_read_error_into_a_failed_reading_and_recovers()
    {
        var source = new ScriptedSource(_store, _time) { Next = () => throw new IOException("counter gone") };
        var scheduler = new PollScheduler(new IMetricSource[] { source }, _time);
        using var subscription = scheduler.Subscribe("cpu.total");

        await scheduler.TickAsync();
        Assert.True(_store.TryGetLatest(Cpu, out var failed));
        Assert.Equal(ReadingStatus.Failed, failed.Status);

        source.Next = () => 7.0;
        _time.Advance(TimeSpan.FromSeconds(2));
        await scheduler.TickAsync();
        Assert.True(_store.TryGetLatest(Cpu, out var recovered));
        Assert.Equal(MetricReading<double>.Ok(7.0, Start.AddSeconds(2)), recovered);
    }
}
```

- [ ] **Step 2: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add tests/WinHud.Core.Tests/Metrics/PollSchedulerTests.cs tests/WinHud.Core.Tests/Metrics/MetricSourceTests.cs
git commit -m "test(core): add metric source and poll scheduler tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0246`으로 `IMetricSource`, `MetricSource<>`, `PollScheduler`를 찾을 수 없다고 나온다.

- [ ] **Step 3: 구현**

`src/WinHud.Core/Metrics/IMetricSource.cs`
```csharp
namespace WinHud.Core.Metrics;

/// <summary>수집기의 공통 모양. 한 수집기는 항목 하나를 맡는다.</summary>
public interface IMetricSource
{
    string Name { get; }

    TimeSpan Interval { get; }

    /// <summary>값을 읽어 저장소에 넣는다. 읽지 못하면 예외를 던지고, 이 환경에서 지원되지 않으면 NotSupportedException을 던진다.</summary>
    Task PollAsync(CancellationToken cancellationToken);

    void PublishFailed();

    void PublishUnsupported();
}
```

`src/WinHud.Core/Metrics/MetricSource.cs`
```csharp
namespace WinHud.Core.Metrics;

/// <summary>값 하나를 읽어 저장소에 넣는 수집기의 기반 클래스.</summary>
public abstract class MetricSource<T> : IMetricSource
{
    private readonly SnapshotStore _store;
    private readonly TimeProvider _time;

    protected MetricSource(MetricKey<T> key, TimeSpan interval, SnapshotStore store, TimeProvider time)
    {
        Key = key;
        Interval = interval;
        _store = store;
        _time = time;
    }

    public MetricKey<T> Key { get; }

    public string Name => Key.Name;

    public TimeSpan Interval { get; }

    public async Task PollAsync(CancellationToken cancellationToken)
    {
        var value = await ReadAsync(cancellationToken).ConfigureAwait(false);
        _store.Publish(Key, MetricReading<T>.Ok(value, _time.GetUtcNow()));
    }

    public void PublishFailed() => _store.Publish(Key, MetricReading<T>.Failed(_time.GetUtcNow()));

    public void PublishUnsupported() => _store.Publish(Key, MetricReading<T>.Unsupported(_time.GetUtcNow()));

    protected abstract Task<T> ReadAsync(CancellationToken cancellationToken);
}
```

`src/WinHud.Core/Metrics/PollScheduler.cs`
```csharp
namespace WinHud.Core.Metrics;

/// <summary>
/// 구독자가 있는 수집기만 주기에 맞춰 읽는다. 수집기는 서로 독립해서 돌고,
/// 읽기에 실패하면 간격을 두 배씩 늘려 다시 시도한다.
/// </summary>
public sealed class PollScheduler
{
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan TickPeriod = TimeSpan.FromMilliseconds(250);

    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries;
    private readonly TimeProvider _time;

    public PollScheduler(IEnumerable<IMetricSource> sources, TimeProvider time)
    {
        _time = time;
        _entries = sources.ToDictionary(source => source.Name, source => new Entry(source));
    }

    /// <summary>수집기가 읽기에 실패했을 때 수집기 이름과 예외를 알린다. 로그용이다.</summary>
    public event Action<string, Exception>? PollFailed;

    public static TimeSpan RetryDelay(TimeSpan interval, int failures)
    {
        var ticks = interval.Ticks * Math.Pow(2, Math.Min(failures, 32));
        return ticks >= MaxRetryDelay.Ticks ? MaxRetryDelay : TimeSpan.FromTicks((long)ticks);
    }

    public IDisposable Subscribe(string sourceName)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(sourceName, out var entry))
            {
                throw new ArgumentException($"Unknown metric source '{sourceName}'.", nameof(sourceName));
            }

            if (entry.Subscribers == 0)
            {
                entry.NextDue = _time.GetUtcNow();
            }

            entry.Subscribers++;
            return new Subscription(this, entry);
        }
    }

    public Task TickAsync(CancellationToken cancellationToken = default)
    {
        var due = new List<Entry>();
        var now = _time.GetUtcNow();
        lock (_gate)
        {
            foreach (var entry in _entries.Values)
            {
                if (entry.Subscribers > 0 && !entry.Running && !entry.Unsupported && entry.NextDue <= now)
                {
                    entry.Running = true;
                    due.Add(entry);
                }
            }
        }

        var polls = new List<Task>(due.Count);
        foreach (var entry in due)
        {
            polls.Add(PollEntryAsync(entry, cancellationToken));
        }

        return Task.WhenAll(polls);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TickPeriod, _time);
        try
        {
            do
            {
                _ = TickAsync(cancellationToken);
            }
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task PollEntryAsync(Entry entry, CancellationToken cancellationToken)
    {
        var outcome = Outcome.Failed;
        Exception? failure = null;
        try
        {
            await entry.Source.PollAsync(cancellationToken).ConfigureAwait(false);
            outcome = Outcome.Ok;
        }
        catch (NotSupportedException)
        {
            outcome = Outcome.Unsupported;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = Outcome.Canceled;
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        try
        {
            if (outcome == Outcome.Failed)
            {
                entry.Source.PublishFailed();
                if (failure is not null)
                {
                    PollFailed?.Invoke(entry.Source.Name, failure);
                }
            }
            else if (outcome == Outcome.Unsupported)
            {
                entry.Source.PublishUnsupported();
            }
        }
        finally
        {
            Complete(entry, outcome);
        }
    }

    private void Complete(Entry entry, Outcome outcome)
    {
        var now = _time.GetUtcNow();
        lock (_gate)
        {
            entry.Running = false;
            switch (outcome)
            {
                case Outcome.Ok:
                    entry.Failures = 0;
                    entry.NextDue = now + entry.Source.Interval;
                    break;
                case Outcome.Failed:
                    entry.Failures++;
                    entry.NextDue = now + RetryDelay(entry.Source.Interval, entry.Failures);
                    break;
                case Outcome.Unsupported:
                    entry.Unsupported = true;
                    break;
                case Outcome.Canceled:
                    break;
            }
        }
    }

    private enum Outcome
    {
        Ok,
        Failed,
        Unsupported,
        Canceled,
    }

    private sealed class Entry
    {
        public Entry(IMetricSource source) => Source = source;

        public IMetricSource Source { get; }
        public int Subscribers { get; set; }
        public int Failures { get; set; }
        public DateTimeOffset NextDue { get; set; }
        public bool Running { get; set; }
        public bool Unsupported { get; set; }
    }

    private sealed class Subscription : IDisposable
    {
        private readonly Entry _entry;
        private PollScheduler? _owner;

        public Subscription(PollScheduler owner, Entry entry)
        {
            _owner = owner;
            _entry = entry;
        }

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            if (owner is null)
            {
                return;
            }

            lock (owner._gate)
            {
                _entry.Subscribers--;
            }
        }
    }
}
```

- [ ] **Step 4: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/Metrics/IMetricSource.cs src/WinHud.Core/Metrics/MetricSource.cs src/WinHud.Core/Metrics/PollScheduler.cs
git commit -m "feat(core): add metric sources and poll scheduler"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 34개.

---

### Task 4: 표시 규칙 (경고 색, 오래된 값, 표시 형식)

**Files:**
- Create: `src/WinHud.Core/Display/Thresholds.cs`, `src/WinHud.Core/Display/Freshness.cs`, `src/WinHud.Core/Display/DisplayFormat.cs`
- Test: `tests/WinHud.Core.Tests/Display/DisplayRulesTests.cs`

**Interfaces:**
- Consumes: 없음
- Produces:
  - `enum ThresholdLevel { Normal, Warn, Critical }`
  - `static ThresholdLevel Thresholds.Classify(double percent, double warn, double critical)`
  - `static bool Freshness.IsStale(DateTimeOffset readingTime, TimeSpan interval, DateTimeOffset now)`
  - `DisplayFormat.Missing`(`"—"`), `static string Percent(double value)`, `Temperature(double celsius)`, `Rate(double bytesPerSecond)`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Display/DisplayRulesTests.cs`
```csharp
using WinHud.Core.Display;

namespace WinHud.Core.Tests.Display;

public class DisplayRulesTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0.0, ThresholdLevel.Normal)]
    [InlineData(79.9, ThresholdLevel.Normal)]
    [InlineData(80.0, ThresholdLevel.Warn)]
    [InlineData(94.9, ThresholdLevel.Warn)]
    [InlineData(95.0, ThresholdLevel.Critical)]
    [InlineData(100.0, ThresholdLevel.Critical)]
    public void Usage_is_classified_against_warn_and_critical(double percent, ThresholdLevel expected)
    {
        Assert.Equal(expected, Thresholds.Classify(percent, warn: 80, critical: 95));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3000, false)]
    [InlineData(3001, true)]
    public void Reading_is_stale_once_older_than_three_intervals(int ageMilliseconds, bool expected)
    {
        var now = Start.AddMilliseconds(ageMilliseconds);

        Assert.Equal(expected, Freshness.IsStale(Start, TimeSpan.FromSeconds(1), now));
    }

    [Theory]
    [InlineData(23.4, "23%")]
    [InlineData(99.5, "100%")]
    [InlineData(0.0, "0%")]
    public void Percent_is_rounded_to_a_whole_number(double value, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Percent(value));
    }

    [Theory]
    [InlineData(47.6, "48°")]
    [InlineData(41.0, "41°")]
    public void Temperature_is_rounded_to_a_whole_degree(double value, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Temperature(value));
    }

    [Theory]
    [InlineData(0.0, "0 B/s")]
    [InlineData(-5.0, "0 B/s")]
    [InlineData(512.0, "512 B/s")]
    [InlineData(1023.9, "1.0 KB/s")]
    [InlineData(1536.0, "1.5 KB/s")]
    [InlineData(2202009.6, "2.1 MB/s")]
    [InlineData(3221225472.0, "3.0 GB/s")]
    [InlineData(5497558138880.0, "5120.0 GB/s")]
    public void Rate_picks_the_largest_fitting_unit(double bytesPerSecond, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Rate(bytesPerSecond));
    }

    [Fact]
    public void Missing_value_is_shown_as_a_dash()
    {
        Assert.Equal("—", DisplayFormat.Missing);
    }
}
```

- [ ] **Step 2: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add tests/WinHud.Core.Tests/Display
git commit -m "test(core): add display rule tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0234`로 `WinHud.Core` 네임스페이스에 `Display`가 없다고 나온다.

- [ ] **Step 3: 구현**

`src/WinHud.Core/Display/Thresholds.cs`
```csharp
namespace WinHud.Core.Display;

public enum ThresholdLevel
{
    Normal,
    Warn,
    Critical,
}

/// <summary>사용률을 경고 단계로 나눈다. 화면이 이 단계로 색을 고른다.</summary>
public static class Thresholds
{
    public static ThresholdLevel Classify(double percent, double warn, double critical)
    {
        if (percent >= critical)
        {
            return ThresholdLevel.Critical;
        }

        return percent >= warn ? ThresholdLevel.Warn : ThresholdLevel.Normal;
    }
}
```

`src/WinHud.Core/Display/Freshness.cs`
```csharp
namespace WinHud.Core.Display;

/// <summary>값이 주기의 3배 넘게 갱신되지 않았는지 판정한다. 오래된 값은 화면에서 흐리게 보인다.</summary>
public static class Freshness
{
    public const int StaleFactor = 3;

    public static bool IsStale(DateTimeOffset readingTime, TimeSpan interval, DateTimeOffset now) =>
        now - readingTime > interval * StaleFactor;
}
```

`src/WinHud.Core/Display/DisplayFormat.cs`
```csharp
using System.Globalization;

namespace WinHud.Core.Display;

/// <summary>화면에 쓰는 문자열 형식.</summary>
public static class DisplayFormat
{
    public const string Missing = "—";

    private static readonly string[] RateUnits = { "B/s", "KB/s", "MB/s", "GB/s" };

    public static string Percent(double value) => Whole(value) + "%";

    public static string Temperature(double celsius) => Whole(celsius) + "°";

    public static string Rate(double bytesPerSecond)
    {
        var value = Math.Max(0, bytesPerSecond);
        var unit = 0;
        while (value >= 1023.5 && unit < RateUnits.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = unit == 0 ? "0" : "0.0";
        return value.ToString(format, CultureInfo.InvariantCulture) + " " + RateUnits[unit];
    }

    private static string Whole(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
}
```

- [ ] **Step 4: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/Display
git commit -m "feat(core): add threshold, freshness and display format rules"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 57개.

---

### Task 5: SensorMessage

**Files:**
- Create: `src/WinHud.Core/Sensors/SensorMessage.cs`
- Test: `tests/WinHud.Core.Tests/Sensors/SensorMessageTests.cs`

**Interfaces:**
- Consumes: 없음
- Produces:
  - `enum SensorKind { Temperature, Fan }`
  - `sealed record SensorSample(string Id, SensorKind Kind, string Name, double Value)`
  - `sealed record SensorMessage(DateTimeOffset Time, IReadOnlyList<SensorSample> Sensors)`
    - `const int Version = 1`, `MaxSensors = 128`, `MaxTextLength = 128`, `MaxLineLength = 262144`
    - `string ToLine()`: 줄바꿈 없는 JSON 한 줄
    - `static bool TryParse(string? line, out SensorMessage? message)`: 형식이 맞지 않거나 한도를 넘으면 `false`

설계 문서에는 한도의 숫자가 없어서 이 계획에서 정한다. 센서는 128개, `id`와 `name`은 각 128자, 한 줄은 262144자(256KB)다. 줄 한도는 앞의 두 한도를 꽉 채운 메시지가 가장 길게 직렬화되어도 넘지 않는 크기로 잡았고, 테스트가 그것을 확인한다.

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Sensors/SensorMessageTests.cs`
```csharp
using WinHud.Core.Sensors;

namespace WinHud.Core.Tests.Sensors;

public class SensorMessageTests
{
    private const string DesignExample =
        """{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"cpu-package","kind":"temperature","name":"CPU Package","value":48.0}]}""";

    private static readonly DateTimeOffset Time = new(2026, 12, 15, 12, 34, 56, TimeSpan.FromHours(9));

    [Fact]
    public void Example_from_the_design_document_is_parsed()
    {
        Assert.True(SensorMessage.TryParse(DesignExample, out var message));

        Assert.Equal(Time, message!.Time);
        var sample = Assert.Single(message.Sensors);
        Assert.Equal(new SensorSample("cpu-package", SensorKind.Temperature, "CPU Package", 48.0), sample);
    }

    [Fact]
    public void Message_survives_a_round_trip_as_a_single_line()
    {
        var samples = new List<SensorSample>
        {
            new SensorSample("cpu-package", SensorKind.Temperature, "CPU Package", 48.5),
            new SensorSample("fan-1", SensorKind.Fan, "CPU 팬", 920),
        };
        var original = new SensorMessage(Time, samples);

        var line = original.ToLine();

        Assert.DoesNotContain("\n", line);
        Assert.DoesNotContain("\r", line);
        Assert.True(SensorMessage.TryParse(line, out var parsed));
        Assert.Equal(original.Time, parsed!.Time);
        Assert.Equal(samples, parsed.Sensors.ToList());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"time":"2026-12-15T12:34:56+09:00","sensors":[]}""")]
    [InlineData("""{"v":2,"time":"2026-12-15T12:34:56+09:00","sensors":[]}""")]
    [InlineData("""{"v":1,"sensors":[]}""")]
    [InlineData("""{"v":1,"time":"yesterday","sensors":[]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00"}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":{}}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"","kind":"fan","name":"Fan","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"voltage","name":"V","value":1}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","name":"Fan","value":"fast"}]}""")]
    [InlineData("""{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"a","kind":"fan","value":1}]}""")]
    public void Malformed_lines_are_rejected(string? line)
    {
        Assert.False(SensorMessage.TryParse(line, out var message));
        Assert.Null(message);
    }

    [Fact]
    public void Line_longer_than_the_limit_is_rejected()
    {
        var padding = new string(' ', SensorMessage.MaxLineLength);

        Assert.False(SensorMessage.TryParse(DesignExample + padding, out _));
    }

    [Fact]
    public void More_sensors_than_the_limit_is_rejected()
    {
        var samples = Enumerable.Range(0, SensorMessage.MaxSensors + 1)
            .Select(i => new SensorSample($"s{i}", SensorKind.Fan, "F", i))
            .ToList();
        var line = new SensorMessage(Time, samples).ToLine();

        Assert.False(SensorMessage.TryParse(line, out _));
    }

    [Fact]
    public void Text_longer_than_the_limit_is_rejected()
    {
        var longName = new string('n', SensorMessage.MaxTextLength + 1);
        var samples = new List<SensorSample> { new SensorSample("a", SensorKind.Fan, longName, 1) };
        var line = new SensorMessage(Time, samples).ToLine();

        Assert.False(SensorMessage.TryParse(line, out _));
    }

    [Fact]
    public void Largest_allowed_message_fits_within_the_line_limit()
    {
        var text = new string('팬', SensorMessage.MaxTextLength);
        var samples = Enumerable.Range(0, SensorMessage.MaxSensors)
            .Select(_ => new SensorSample(text, SensorKind.Temperature, text, -123456.789012345))
            .ToList();

        var line = new SensorMessage(Time, samples).ToLine();

        Assert.InRange(line.Length, 1, SensorMessage.MaxLineLength);
        Assert.True(SensorMessage.TryParse(line, out var parsed));
        Assert.Equal(SensorMessage.MaxSensors, parsed!.Sensors.Count);
    }
}
```

- [ ] **Step 2: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add tests/WinHud.Core.Tests/Sensors
git commit -m "test(core): add sensor message tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0234`로 `WinHud.Core` 네임스페이스에 `Sensors`가 없다고 나온다.

- [ ] **Step 3: 구현**

`src/WinHud.Core/Sensors/SensorMessage.cs`
```csharp
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace WinHud.Core.Sensors;

public enum SensorKind
{
    Temperature,
    Fan,
}

public sealed record SensorSample(string Id, SensorKind Kind, string Name, double Value);

/// <summary>
/// 센서 도우미가 HUD로 보내는 메시지. 파이프에는 한 줄에 JSON 하나로 싣는다.
/// HUD는 받은 줄을 믿지 않는 입력으로 다루므로 TryParse가 한도와 형식을 검사한다.
/// </summary>
public sealed record SensorMessage(DateTimeOffset Time, IReadOnlyList<SensorSample> Sensors)
{
    public const int Version = 1;
    public const int MaxSensors = 128;
    public const int MaxTextLength = 128;

    /// <summary>한 줄의 길이 한도(문자 수). 위 두 한도를 꽉 채운 메시지도 이 길이를 넘지 않는다.</summary>
    public const int MaxLineLength = 256 * 1024;

    private const string TemperatureName = "temperature";
    private const string FanName = "fan";

    public string ToLine()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("v", Version);
            writer.WriteString("time", Time);
            writer.WriteStartArray("sensors");
            foreach (var sensor in Sensors)
            {
                writer.WriteStartObject();
                writer.WriteString("id", sensor.Id);
                writer.WriteString("kind", sensor.Kind == SensorKind.Temperature ? TemperatureName : FanName);
                writer.WriteString("name", sensor.Name);
                writer.WriteNumber("value", sensor.Value);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static bool TryParse(string? line, [NotNullWhen(true)] out SensorMessage? message)
    {
        message = null;
        if (string.IsNullOrWhiteSpace(line) || line.Length > MaxLineLength)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!root.TryGetProperty("v", out var version)
                || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var versionNumber)
                || versionNumber != Version)
            {
                return false;
            }

            if (!root.TryGetProperty("time", out var timeElement)
                || timeElement.ValueKind != JsonValueKind.String
                || !timeElement.TryGetDateTimeOffset(out var time))
            {
                return false;
            }

            if (!root.TryGetProperty("sensors", out var sensorsElement)
                || sensorsElement.ValueKind != JsonValueKind.Array
                || sensorsElement.GetArrayLength() > MaxSensors)
            {
                return false;
            }

            var sensors = new List<SensorSample>(sensorsElement.GetArrayLength());
            foreach (var item in sensorsElement.EnumerateArray())
            {
                var sample = ParseSample(item);
                if (sample is null)
                {
                    return false;
                }

                sensors.Add(sample);
            }

            message = new SensorMessage(time, sensors);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static SensorSample? ParseSample(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var id = ReadText(item, "id");
        var kindName = ReadText(item, "kind");
        var name = ReadText(item, "name");
        if (id is null || kindName is null || name is null)
        {
            return null;
        }

        if (!item.TryGetProperty("value", out var valueElement)
            || valueElement.ValueKind != JsonValueKind.Number
            || !valueElement.TryGetDouble(out var value)
            || !double.IsFinite(value))
        {
            return null;
        }

        if (kindName == TemperatureName)
        {
            return new SensorSample(id, SensorKind.Temperature, name, value);
        }

        if (kindName == FanName)
        {
            return new SensorSample(id, SensorKind.Fan, name, value);
        }

        return null;
    }

    private static string? ReadText(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = element.GetString();
        if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
        {
            return null;
        }

        return text;
    }
}
```

- [ ] **Step 4: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/Sensors
git commit -m "feat(core): add sensor pipe message format and validation"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 78개.

---

### Task 6: 설정

**Files:**
- Create: `settings.example.json`, `src/WinHud.Core/Settings/HudSettings.cs`, `src/WinHud.Core/Settings/SettingsLoader.cs`
- Modify: `tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj` (예시 파일을 테스트 출력으로 복사)
- Test: `tests/WinHud.Core.Tests/Settings/SettingsLoaderTests.cs`

**Interfaces:**
- Consumes: 없음
- Produces:
  - `enum OverlayEdge { Right, Left }`, `enum SensorDriver { PawnIo, Hawk }`
  - `sealed record OverlaySettings(OverlayEdge Edge, int OffsetY, double Opacity, bool HideOnFullscreenApp)`
  - `sealed record FullscreenSettings(double Opacity)`
  - `sealed record ThresholdSettings(double Warn, double Critical)`
  - `sealed record WeatherLocation(double Latitude, double Longitude)`
  - `sealed record HudSettings(OverlaySettings Overlay, FullscreenSettings Fullscreen, string Hotkey, ThresholdSettings Thresholds, WeatherLocation? Weather, string PingHost, SensorDriver SensorDriver)`, 정적 속성 `HudSettings.Default`
  - `sealed record SettingsLoadResult(HudSettings Settings, bool FileUnreadable, IReadOnlyList<string> InvalidKeys)`
  - `static SettingsLoadResult SettingsLoader.Parse(string json)`, `SettingsLoader.LoadFile(string path)`

규칙: 파일이 없으면 기본값이고 경고는 없다. 파일을 해석할 수 없으면 전부 기본값이고 `FileUnreadable`이 참이다(화면이 경고 한 줄을 띄우는 데 쓴다). 값 하나가 잘못되면 그 값만 기본값을 쓰고 `InvalidKeys`에 `overlay.opacity` 같은 이름을 넣는다(로그에 남기는 데 쓴다). `thresholds.warn`이 `thresholds.critical`보다 작지 않으면 둘 다 기본값을 쓰고 `thresholds`를 넣는다. 날씨 좌표는 둘 다 맞아야 쓰고, 하나만 있거나 범위를 벗어나면 좌표 없음으로 하고 `weather`를 넣는다.

- [ ] **Step 1: 예시 설정 파일 작성과 테스트 프로젝트 수정**

`settings.example.json` (좌표는 서울시청의 공개 좌표로, 예시다)
```json
{
  "overlay": {
    "edge": "right",
    "offsetY": 120,
    "opacity": 0.6,
    "hideOnFullscreenApp": true
  },
  "fullscreen": {
    "opacity": 0.75
  },
  "hotkey": "Ctrl+Alt+H",
  "thresholds": {
    "warn": 80,
    "critical": 95
  },
  "weather": {
    "latitude": 37.5665,
    "longitude": 126.978
  },
  "ping": {
    "host": "1.1.1.1"
  },
  "sensor": {
    "driver": "pawnio"
  }
}
```

`tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj`의 마지막 `ItemGroup`을 다음으로 바꾼다.
```xml
  <ItemGroup>
    <Using Include="Xunit" />
    <None Update="Fixtures/**/*" CopyToOutputDirectory="PreserveNewest" />
    <None Include="../../settings.example.json" Link="Fixtures/settings.example.json" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
```

- [ ] **Step 2: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Settings/SettingsLoaderTests.cs`
```csharp
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Settings;

public class SettingsLoaderTests
{
    [Fact]
    public void Defaults_match_the_design_document()
    {
        var expected = new HudSettings(
            new OverlaySettings(OverlayEdge.Right, 120, 0.6, true),
            new FullscreenSettings(0.75),
            "Ctrl+Alt+H",
            new ThresholdSettings(80, 95),
            null,
            "1.1.1.1",
            SensorDriver.PawnIo);

        Assert.Equal(expected, HudSettings.Default);
    }

    [Fact]
    public void Empty_object_gives_defaults_without_warnings()
    {
        var result = SettingsLoader.Parse("{}");

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
    }

    [Fact]
    public void Every_setting_can_be_overridden()
    {
        var result = SettingsLoader.Parse(
            """
            {
              // 주석과 마지막 쉼표를 허용한다
              "overlay": { "edge": "LEFT", "offsetY": 200, "opacity": 0.4, "hideOnFullscreenApp": false },
              "fullscreen": { "opacity": 0.9 },
              "hotkey": "Ctrl+Shift+J",
              "thresholds": { "warn": 70, "critical": 90 },
              "weather": { "latitude": 35.1796, "longitude": 129.0756 },
              "ping": { "host": "8.8.8.8" },
              "sensor": { "driver": "hawk" },
            }
            """);

        var expected = new HudSettings(
            new OverlaySettings(OverlayEdge.Left, 200, 0.4, false),
            new FullscreenSettings(0.9),
            "Ctrl+Shift+J",
            new ThresholdSettings(70, 90),
            new WeatherLocation(35.1796, 129.0756),
            "8.8.8.8",
            SensorDriver.Hawk);
        Assert.Equal(expected, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("42")]
    public void Unreadable_content_gives_defaults_and_flags_the_file(string json)
    {
        var result = SettingsLoader.Parse(json);

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.True(result.FileUnreadable);
    }

    [Theory]
    [InlineData("""{ "overlay": { "opacity": 1.5 } }""", "overlay.opacity")]
    [InlineData("""{ "overlay": { "opacity": "half" } }""", "overlay.opacity")]
    [InlineData("""{ "overlay": { "edge": "top" } }""", "overlay.edge")]
    [InlineData("""{ "overlay": { "offsetY": -1 } }""", "overlay.offsetY")]
    [InlineData("""{ "overlay": { "offsetY": 12.5 } }""", "overlay.offsetY")]
    [InlineData("""{ "overlay": { "hideOnFullscreenApp": "yes" } }""", "overlay.hideOnFullscreenApp")]
    [InlineData("""{ "overlay": 3 }""", "overlay")]
    [InlineData("""{ "fullscreen": { "opacity": -0.1 } }""", "fullscreen.opacity")]
    [InlineData("""{ "hotkey": "" }""", "hotkey")]
    [InlineData("""{ "hotkey": 7 }""", "hotkey")]
    [InlineData("""{ "thresholds": { "warn": 120 } }""", "thresholds.warn")]
    [InlineData("""{ "thresholds": { "warn": 90, "critical": 85 } }""", "thresholds")]
    [InlineData("""{ "thresholds": { "warn": 97 } }""", "thresholds")]
    [InlineData("""{ "weather": { "latitude": 37.5 } }""", "weather")]
    [InlineData("""{ "weather": { "latitude": 91, "longitude": 127 } }""", "weather")]
    [InlineData("""{ "weather": { "latitude": "37.5", "longitude": 127 } }""", "weather")]
    [InlineData("""{ "ping": { "host": "" } }""", "ping.host")]
    [InlineData("""{ "sensor": { "driver": "winring0" } }""", "sensor.driver")]
    public void Invalid_value_falls_back_to_its_default_and_is_reported(string json, string expectedKey)
    {
        var result = SettingsLoader.Parse(json);

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Equal(expectedKey, Assert.Single(result.InvalidKeys));
    }

    [Fact]
    public void One_invalid_value_does_not_discard_the_valid_ones()
    {
        var result = SettingsLoader.Parse("""{ "overlay": { "opacity": 9, "offsetY": 300 }, "ping": { "host": "9.9.9.9" } }""");

        Assert.Equal(0.6, result.Settings.Overlay.Opacity);
        Assert.Equal(300, result.Settings.Overlay.OffsetY);
        Assert.Equal("9.9.9.9", result.Settings.PingHost);
        Assert.Equal("overlay.opacity", Assert.Single(result.InvalidKeys));
    }

    [Fact]
    public void Missing_file_gives_defaults_without_flagging_it()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winhud-missing-{Guid.NewGuid():N}.json");

        var result = SettingsLoader.LoadFile(path);

        Assert.Equal(HudSettings.Default, result.Settings);
        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
    }

    [Fact]
    public void Existing_file_is_read_and_parsed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winhud-settings-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "ping": { "host": "9.9.9.9" } }""");
        try
        {
            var result = SettingsLoader.LoadFile(path);

            Assert.Equal("9.9.9.9", result.Settings.PingHost);
            Assert.False(result.FileUnreadable);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Example_file_in_the_repository_is_valid()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "settings.example.json");

        var result = SettingsLoader.LoadFile(path);

        Assert.False(result.FileUnreadable);
        Assert.Empty(result.InvalidKeys);
        Assert.Equal(HudSettings.Default with { Weather = new WeatherLocation(37.5665, 126.978) }, result.Settings);
    }
}
```

- [ ] **Step 3: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add settings.example.json tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj tests/WinHud.Core.Tests/Settings
git commit -m "test(core): add settings loader tests and example file"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0234`로 `WinHud.Core` 네임스페이스에 `Settings`가 없다고 나온다.

- [ ] **Step 4: 구현**

`src/WinHud.Core/Settings/HudSettings.cs`
```csharp
namespace WinHud.Core.Settings;

public enum OverlayEdge
{
    Right,
    Left,
}

public enum SensorDriver
{
    PawnIo,
    Hawk,
}

public sealed record OverlaySettings(OverlayEdge Edge, int OffsetY, double Opacity, bool HideOnFullscreenApp);

public sealed record FullscreenSettings(double Opacity);

public sealed record ThresholdSettings(double Warn, double Critical);

public sealed record WeatherLocation(double Latitude, double Longitude);

public sealed record HudSettings(
    OverlaySettings Overlay,
    FullscreenSettings Fullscreen,
    string Hotkey,
    ThresholdSettings Thresholds,
    WeatherLocation? Weather,
    string PingHost,
    SensorDriver SensorDriver)
{
    public static HudSettings Default { get; } = new(
        new OverlaySettings(OverlayEdge.Right, 120, 0.6, true),
        new FullscreenSettings(0.75),
        "Ctrl+Alt+H",
        new ThresholdSettings(80, 95),
        null,
        "1.1.1.1",
        SensorDriver.PawnIo);
}

/// <summary>
/// 설정을 읽은 결과. FileUnreadable이면 파일 전체를 해석하지 못해 기본값을 쓴 것이고,
/// InvalidKeys에는 잘못되어 기본값으로 바뀐 항목의 이름이 들어 있다.
/// </summary>
public sealed record SettingsLoadResult(HudSettings Settings, bool FileUnreadable, IReadOnlyList<string> InvalidKeys);
```

`src/WinHud.Core/Settings/SettingsLoader.cs`
```csharp
using System.Text.Json;

namespace WinHud.Core.Settings;

/// <summary>설정 파일을 읽고 검증한다. 어떤 입력에도 예외를 던지지 않고 쓸 수 있는 설정을 돌려준다.</summary>
public static class SettingsLoader
{
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly Dictionary<string, OverlayEdge> EdgeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["right"] = OverlayEdge.Right,
        ["left"] = OverlayEdge.Left,
    };

    private static readonly Dictionary<string, SensorDriver> DriverNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pawnio"] = SensorDriver.PawnIo,
        ["hawk"] = SensorDriver.Hawk,
    };

    public static SettingsLoadResult LoadFile(string path)
    {
        if (!File.Exists(path))
        {
            return new SettingsLoadResult(HudSettings.Default, false, Array.Empty<string>());
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Unreadable();
        }

        return Parse(json);
    }

    public static SettingsLoadResult Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, Options);
        }
        catch (JsonException)
        {
            return Unreadable();
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Unreadable();
            }

            var invalid = new List<string>();
            var defaults = HudSettings.Default;

            var overlay = Section(root, "overlay", invalid);
            var fullscreen = Section(root, "fullscreen", invalid);
            var thresholds = Section(root, "thresholds", invalid);
            var weather = Section(root, "weather", invalid);
            var ping = Section(root, "ping", invalid);
            var sensor = Section(root, "sensor", invalid);

            var settings = new HudSettings(
                new OverlaySettings(
                    ReadChoice(overlay, "edge", "overlay.edge", EdgeNames, defaults.Overlay.Edge, invalid),
                    ReadInt(overlay, "offsetY", "overlay.offsetY", 0, 10000, defaults.Overlay.OffsetY, invalid),
                    ReadDouble(overlay, "opacity", "overlay.opacity", 0, 1, defaults.Overlay.Opacity, invalid),
                    ReadBool(overlay, "hideOnFullscreenApp", "overlay.hideOnFullscreenApp", defaults.Overlay.HideOnFullscreenApp, invalid)),
                new FullscreenSettings(
                    ReadDouble(fullscreen, "opacity", "fullscreen.opacity", 0, 1, defaults.Fullscreen.Opacity, invalid)),
                ReadText(root, "hotkey", "hotkey", 64, defaults.Hotkey, invalid),
                ReadThresholds(thresholds, defaults.Thresholds, invalid),
                ReadWeather(weather, invalid),
                ReadText(ping, "host", "ping.host", 253, defaults.PingHost, invalid),
                ReadChoice(sensor, "driver", "sensor.driver", DriverNames, defaults.SensorDriver, invalid));

            return new SettingsLoadResult(settings, false, invalid);
        }
    }

    private static SettingsLoadResult Unreadable() =>
        new(HudSettings.Default, true, Array.Empty<string>());

    private static JsonElement? Section(JsonElement root, string name, List<string> invalid)
    {
        if (!root.TryGetProperty(name, out var element))
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            invalid.Add(name);
            return null;
        }

        return element;
    }

    private static bool TryGet(JsonElement? section, string name, out JsonElement element)
    {
        element = default;
        return section.HasValue && section.Value.TryGetProperty(name, out element);
    }

    private static bool TryNumber(JsonElement element, double min, double max, out double value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number
            && element.TryGetDouble(out value)
            && value >= min
            && value <= max;
    }

    private static double ReadDouble(JsonElement? section, string name, string path, double min, double max, double fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (TryNumber(element, min, max, out var value))
        {
            return value;
        }

        invalid.Add(path);
        return fallback;
    }

    private static int ReadInt(JsonElement? section, string name, string path, int min, int max, int fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out var value)
            && value >= min
            && value <= max)
        {
            return value;
        }

        invalid.Add(path);
        return fallback;
    }

    private static bool ReadBool(JsonElement? section, string name, string path, bool fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return element.GetBoolean();
        }

        invalid.Add(path);
        return fallback;
    }

    private static string ReadText(JsonElement? section, string name, string path, int maxLength, string fallback, List<string> invalid)
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (!string.IsNullOrWhiteSpace(text) && text.Length <= maxLength)
            {
                return text;
            }
        }

        invalid.Add(path);
        return fallback;
    }

    private static T ReadChoice<T>(JsonElement? section, string name, string path, Dictionary<string, T> choices, T fallback, List<string> invalid)
        where T : struct
    {
        if (!TryGet(section, name, out var element))
        {
            return fallback;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (text is not null && choices.TryGetValue(text, out var value))
            {
                return value;
            }
        }

        invalid.Add(path);
        return fallback;
    }

    private static ThresholdSettings ReadThresholds(JsonElement? section, ThresholdSettings fallback, List<string> invalid)
    {
        var warn = ReadDouble(section, "warn", "thresholds.warn", 0, 100, fallback.Warn, invalid);
        var critical = ReadDouble(section, "critical", "thresholds.critical", 0, 100, fallback.Critical, invalid);
        if (warn >= critical)
        {
            invalid.Add("thresholds");
            return fallback;
        }

        return new ThresholdSettings(warn, critical);
    }

    private static WeatherLocation? ReadWeather(JsonElement? section, List<string> invalid)
    {
        var hasLatitude = TryGet(section, "latitude", out var latitudeElement);
        var hasLongitude = TryGet(section, "longitude", out var longitudeElement);
        if (!hasLatitude && !hasLongitude)
        {
            return null;
        }

        if (hasLatitude
            && hasLongitude
            && TryNumber(latitudeElement, -90, 90, out var latitude)
            && TryNumber(longitudeElement, -180, 180, out var longitude))
        {
            return new WeatherLocation(latitude, longitude);
        }

        invalid.Add("weather");
        return null;
    }
}
```

- [ ] **Step 5: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/Settings
git commit -m "feat(core): add settings model and tolerant loader"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 107개.

---

### Task 7: 날씨 (Open-Meteo)

**Files:**
- Create: `src/WinHud.Core/Online/WeatherReport.cs`, `src/WinHud.Core/Online/WeatherClient.cs`
- Create: `tests/WinHud.Core.Tests/StubHandler.cs`, `tests/WinHud.Core.Tests/Fixtures/openmeteo-forecast.json`
- Test: `tests/WinHud.Core.Tests/Online/WeatherClientTests.cs`

**Interfaces:**
- Consumes: 없음
- Produces:
  - `sealed record HourlyForecast(DateTimeOffset Time, double TemperatureC, int WeatherCode)`
  - `sealed record WeatherReport(DateTimeOffset Time, double TemperatureC, int WeatherCode, IReadOnlyList<HourlyForecast> Hourly)`
  - `static string WeatherCodes.Describe(int code)` (한국어 설명)
  - `sealed class WeatherClient`, 생성자 `(HttpClient http)`
    - `const string Attribution = "Weather data by Open-Meteo.com"`
    - `static Uri BuildUri(double latitude, double longitude)`: 현재 값과 앞으로 6시간의 시간별 예보를 요청한다
    - `Task<WeatherReport> FetchAsync(double latitude, double longitude, CancellationToken cancellationToken)`: HTTP 오류는 `HttpRequestException`
    - `static WeatherReport Parse(string json)`: 형식이 다르면 `FormatException`
  - 테스트용 `StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)`, 속성 `List<Uri?> Requests`, 정적 `string Fixture(string name)`

- [ ] **Step 1: 테스트 자료와 가짜 HTTP 처리기 작성**

`tests/WinHud.Core.Tests/Fixtures/openmeteo-forecast.json` (2026-12-15에 서울시청 좌표와 `forecast_hours=6`으로 실제 API를 불러 받은 응답을 줄만 나눈 것)
```json
{
  "latitude": 37.55,
  "longitude": 127.0,
  "generationtime_ms": 0.09334087371826172,
  "utc_offset_seconds": 32400,
  "timezone": "Asia/Seoul",
  "timezone_abbreviation": "GMT+9",
  "elevation": 34.0,
  "current_units": { "time": "iso8601", "interval": "seconds", "temperature_2m": "°C", "weather_code": "wmo code" },
  "current": { "time": "2026-12-15T11:15", "interval": 900, "temperature_2m": 5.0, "weather_code": 3 },
  "hourly_units": { "time": "iso8601", "temperature_2m": "°C", "weather_code": "wmo code" },
  "hourly": {
    "time": ["2026-12-15T11:00", "2026-12-15T12:00", "2026-12-15T13:00", "2026-12-15T14:00", "2026-12-15T15:00", "2026-12-15T16:00"],
    "temperature_2m": [4.9, 5.4, 6.0, 6.5, 7.0, 7.1],
    "weather_code": [3, 3, 3, 2, 2, 2]
  }
}
```

`tests/WinHud.Core.Tests/StubHandler.cs`
```csharp
namespace WinHud.Core.Tests;

/// <summary>인터넷에 나가지 않고 정해 둔 응답을 돌려주는 가짜 HTTP 처리기.</summary>
internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

    public List<Uri?> Requests { get; } = new();

    public static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri);
        return Task.FromResult(_respond(request));
    }
}
```

- [ ] **Step 2: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Online/WeatherClientTests.cs`
```csharp
using System.Globalization;
using System.Net;
using WinHud.Core.Online;

namespace WinHud.Core.Tests.Online;

public class WeatherClientTests
{
    private const string ExpectedUri =
        "https://api.open-meteo.com/v1/forecast?latitude=37.5665&longitude=126.978"
        + "&current=temperature_2m,weather_code&hourly=temperature_2m,weather_code&forecast_hours=6&timezone=auto";

    private static readonly TimeSpan Kst = TimeSpan.FromHours(9);

    [Fact]
    public void Saved_response_is_parsed()
    {
        var report = WeatherClient.Parse(StubHandler.Fixture("openmeteo-forecast.json"));

        Assert.Equal(new DateTimeOffset(2026, 12, 15, 11, 15, 0, Kst), report.Time);
        Assert.Equal(5.0, report.TemperatureC);
        Assert.Equal(3, report.WeatherCode);
        Assert.Equal(6, report.Hourly.Count);
        Assert.Equal(new HourlyForecast(new DateTimeOffset(2026, 12, 15, 11, 0, 0, Kst), 4.9, 3), report.Hourly[0]);
        Assert.Equal(new HourlyForecast(new DateTimeOffset(2026, 12, 15, 16, 0, 0, Kst), 7.1, 2), report.Hourly[5]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"2026-12-15T11:15","temperature_2m":5.0,"weather_code":3}}""")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"soon","temperature_2m":5.0,"weather_code":3},"hourly":{"time":[],"temperature_2m":[],"weather_code":[]}}""")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"2026-12-15T11:15","temperature_2m":"cold","weather_code":3},"hourly":{"time":[],"temperature_2m":[],"weather_code":[]}}""")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"2026-12-15T11:15","temperature_2m":5.0,"weather_code":3},"hourly":{"time":["2026-12-15T11:00"],"temperature_2m":[],"weather_code":[3]}}""")]
    public void Unexpected_response_is_a_format_error(string json)
    {
        Assert.Throws<FormatException>(() => WeatherClient.Parse(json));
    }

    [Fact]
    public void Request_uri_uses_a_decimal_point_in_any_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.Equal(ExpectedUri, WeatherClient.BuildUri(37.5665, 126.978).AbsoluteUri);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task Fetch_requests_the_forecast_and_returns_the_parsed_report()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(StubHandler.Fixture("openmeteo-forecast.json")),
        });
        var client = new WeatherClient(new HttpClient(handler));

        var report = await client.FetchAsync(37.5665, 126.978, CancellationToken.None);

        Assert.Equal(5.0, report.TemperatureC);
        var requested = Assert.Single(handler.Requests);
        Assert.Equal(ExpectedUri, requested!.AbsoluteUri);
    }

    [Fact]
    public async Task Fetch_surfaces_http_errors()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var client = new WeatherClient(new HttpClient(handler));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.FetchAsync(37.5665, 126.978, CancellationToken.None));
    }

    [Theory]
    [InlineData(0, "맑음")]
    [InlineData(2, "구름 조금")]
    [InlineData(3, "흐림")]
    [InlineData(48, "안개")]
    [InlineData(55, "이슬비")]
    [InlineData(63, "비")]
    [InlineData(75, "눈")]
    [InlineData(81, "소나기")]
    [InlineData(86, "소낙눈")]
    [InlineData(95, "뇌우")]
    [InlineData(1234, "알 수 없음")]
    public void Weather_code_has_a_korean_description(int code, string expected)
    {
        Assert.Equal(expected, WeatherCodes.Describe(code));
    }

    [Fact]
    public void Attribution_names_open_meteo()
    {
        Assert.Contains("Open-Meteo", WeatherClient.Attribution);
    }
}
```

- [ ] **Step 3: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add tests/WinHud.Core.Tests/StubHandler.cs tests/WinHud.Core.Tests/Fixtures/openmeteo-forecast.json tests/WinHud.Core.Tests/Online/WeatherClientTests.cs
git commit -m "test(core): add weather client tests and saved response"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0234`로 `WinHud.Core` 네임스페이스에 `Online`이 없다고 나온다.

- [ ] **Step 4: 구현**

`src/WinHud.Core/Online/WeatherReport.cs`
```csharp
namespace WinHud.Core.Online;

public sealed record HourlyForecast(DateTimeOffset Time, double TemperatureC, int WeatherCode);

public sealed record WeatherReport(DateTimeOffset Time, double TemperatureC, int WeatherCode, IReadOnlyList<HourlyForecast> Hourly);

/// <summary>WMO 날씨 코드를 화면에 쓸 한국어 설명으로 바꾼다.</summary>
public static class WeatherCodes
{
    public static string Describe(int code) => code switch
    {
        0 => "맑음",
        1 => "대체로 맑음",
        2 => "구름 조금",
        3 => "흐림",
        45 or 48 => "안개",
        51 or 53 or 55 or 56 or 57 => "이슬비",
        61 or 63 or 65 or 66 or 67 => "비",
        71 or 73 or 75 or 77 => "눈",
        80 or 81 or 82 => "소나기",
        85 or 86 => "소낙눈",
        95 or 96 or 99 => "뇌우",
        _ => "알 수 없음",
    };
}
```

`src/WinHud.Core/Online/WeatherClient.cs`
```csharp
using System.Globalization;
using System.Text.Json;

namespace WinHud.Core.Online;

/// <summary>Open-Meteo에서 현재 날씨와 시간별 예보를 받는다. 키가 필요 없고, 출처 표기가 이용 조건이다.</summary>
public sealed class WeatherClient
{
    public const string Attribution = "Weather data by Open-Meteo.com";

    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm";

    private readonly HttpClient _http;

    public WeatherClient(HttpClient http) => _http = http;

    public static Uri BuildUri(double latitude, double longitude)
    {
        var lat = latitude.ToString("0.####", CultureInfo.InvariantCulture);
        var lon = longitude.ToString("0.####", CultureInfo.InvariantCulture);
        return new Uri(
            "https://api.open-meteo.com/v1/forecast?latitude=" + lat + "&longitude=" + lon
            + "&current=temperature_2m,weather_code&hourly=temperature_2m,weather_code&forecast_hours=6&timezone=auto");
    }

    public async Task<WeatherReport> FetchAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(BuildUri(latitude, longitude), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return Parse(json);
    }

    public static WeatherReport Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var offset = TimeSpan.FromSeconds(root.GetProperty("utc_offset_seconds").GetInt32());

            var current = root.GetProperty("current");
            var time = ParseLocalTime(current.GetProperty("time").GetString(), offset);
            var temperature = current.GetProperty("temperature_2m").GetDouble();
            var code = current.GetProperty("weather_code").GetInt32();

            var hourly = root.GetProperty("hourly");
            var times = hourly.GetProperty("time");
            var temperatures = hourly.GetProperty("temperature_2m");
            var codes = hourly.GetProperty("weather_code");
            var count = times.GetArrayLength();
            if (temperatures.GetArrayLength() != count || codes.GetArrayLength() != count)
            {
                throw new FormatException("Hourly arrays differ in length.");
            }

            var forecasts = new List<HourlyForecast>(count);
            for (var i = 0; i < count; i++)
            {
                forecasts.Add(new HourlyForecast(
                    ParseLocalTime(times[i].GetString(), offset),
                    temperatures[i].GetDouble(),
                    codes[i].GetInt32()));
            }

            return new WeatherReport(time, temperature, code, forecasts);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            throw new FormatException("Unexpected Open-Meteo response.", ex);
        }
    }

    private static DateTimeOffset ParseLocalTime(string? text, TimeSpan offset)
    {
        if (text is null)
        {
            throw new FormatException("Missing time value.");
        }

        var local = DateTime.ParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None);
        return new DateTimeOffset(local, offset);
    }
}
```

- [ ] **Step 5: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/Online/WeatherReport.cs src/WinHud.Core/Online/WeatherClient.cs
git commit -m "feat(core): add Open-Meteo weather client"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 129개.

---

### Task 8: 일정 (ICS)

**Files:**
- Modify: `src/WinHud.Core/WinHud.Core.csproj` (Ical.Net 추가)
- Create: `src/WinHud.Core/Online/AgendaItem.cs`, `src/WinHud.Core/Online/CalendarClient.cs`
- Create: `tests/WinHud.Core.Tests/Fixtures/outlook-calendar.ics`
- Test: `tests/WinHud.Core.Tests/Online/CalendarClientTests.cs`

**Interfaces:**
- Consumes: 테스트에서 `StubHandler` (Task 7)
- Produces:
  - `sealed record AgendaItem(string Title, DateTimeOffset Start, DateTimeOffset End, bool IsAllDay)`
  - `sealed class CalendarClient`, 생성자 `(HttpClient http)`
    - `Task<IReadOnlyList<AgendaItem>> FetchDayAsync(Uri icsUri, DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken)`: HTTP 오류는 `HttpRequestException`
    - `static IReadOnlyList<AgendaItem> ParseDay(string ics, DateOnly day, TimeZoneInfo zone)`: `zone`의 그날 자정부터 다음 자정 사이와 겹치는 일정. 종일 일정이 먼저, 그다음 시작 시각 순. 취소된 일정은 뺀다. 읽을 수 없으면 `FormatException`.
    - `static AgendaItem? Next(IReadOnlyList<AgendaItem> items, DateTimeOffset now)`: 아직 끝나지 않은 일정 중 가장 먼저 시작하는 것. 종일 일정은 뺀다.

Ical.Net 5.2.4에 대해 소스에서 확인한 것:
- `Calendar.GetOccurrences<CalendarEvent>(start)`는 시작 시각순으로 끝없이 돌려준다. `start` 전에 시작했어도 그 뒤에 끝나는 일정은 포함한다.
- 시간대 없는 시각(종일 일정 포함)은 시간대를 무시하고 숫자만 비교한다. 그래서 찾는 범위를 앞뒤로 이틀씩 넓히고, 하루와 겹치는지는 화면의 시간대로 직접 판정한다.
- Outlook이 쓰는 Windows 시간대 이름(`Korea Standard Time`)은 라이브러리 안에서 IANA 이름으로 바뀐다. PC의 시간대 설정에 의존하지 않는다.
- 한 문서에 캘린더가 둘 이상이면 `Calendar.Load`가 예외를 던진다.

- [ ] **Step 1: 테스트 자료 작성**

`tests/WinHud.Core.Tests/Fixtures/outlook-calendar.ics` (Outlook이 게시하는 형식을 본떠 지어낸 일정. 2026-12-15는 화요일이다)
```
BEGIN:VCALENDAR
METHOD:PUBLISH
PRODID:Microsoft Exchange Server 2010
VERSION:2.0
X-WR-CALNAME:Calendar
BEGIN:VTIMEZONE
TZID:Korea Standard Time
BEGIN:STANDARD
DTSTART:16010101T000000
TZOFFSETFROM:+0900
TZOFFSETTO:+0900
END:STANDARD
BEGIN:DAYLIGHT
DTSTART:16010101T000000
TZOFFSETFROM:+0900
TZOFFSETTO:+0900
END:DAYLIGHT
END:VTIMEZONE
BEGIN:VEVENT
UID:single-1@winhud.test
SUMMARY:회의
DTSTART;TZID=Korea Standard Time:20261215T140000
DTEND;TZID=Korea Standard Time:20261215T150000
DTSTAMP:20261201T000000Z
END:VEVENT
BEGIN:VEVENT
UID:allday-1@winhud.test
SUMMARY:휴가
DTSTART;VALUE=DATE:20261215
DTEND;VALUE=DATE:20261216
DTSTAMP:20261201T000000Z
END:VEVENT
BEGIN:VEVENT
UID:weekly-1@winhud.test
SUMMARY:주간 점검
DTSTART;TZID=Korea Standard Time:20261201T100000
DTEND;TZID=Korea Standard Time:20261201T103000
RRULE:FREQ=WEEKLY;BYDAY=TU
DTSTAMP:20261201T000000Z
END:VEVENT
BEGIN:VEVENT
UID:utc-1@winhud.test
SUMMARY:UTC 일정
DTSTART:20261215T080000Z
DTEND:20261215T090000Z
DTSTAMP:20261201T000000Z
END:VEVENT
BEGIN:VEVENT
UID:tomorrow-1@winhud.test
SUMMARY:내일 일정
DTSTART;TZID=Korea Standard Time:20261216T090000
DTEND;TZID=Korea Standard Time:20261216T100000
DTSTAMP:20261201T000000Z
END:VEVENT
BEGIN:VEVENT
UID:cancelled-1@winhud.test
SUMMARY:취소된 일정
STATUS:CANCELLED
DTSTART;TZID=Korea Standard Time:20261215T160000
DTEND;TZID=Korea Standard Time:20261215T170000
DTSTAMP:20261201T000000Z
END:VEVENT
BEGIN:VEVENT
UID:overnight-1@winhud.test
SUMMARY:밤샘 배포
DTSTART;TZID=Korea Standard Time:20261214T230000
DTEND;TZID=Korea Standard Time:20261215T010000
DTSTAMP:20261201T000000Z
END:VEVENT
END:VCALENDAR
```

- [ ] **Step 2: 실패하는 테스트 작성**

`tests/WinHud.Core.Tests/Online/CalendarClientTests.cs`
```csharp
using System.Net;
using WinHud.Core.Online;

namespace WinHud.Core.Tests.Online;

public class CalendarClientTests
{
    private static readonly TimeSpan KstOffset = TimeSpan.FromHours(9);
    private static readonly TimeZoneInfo Kst = TimeZoneInfo.CreateCustomTimeZone("KST", KstOffset, "KST", "KST");
    private static readonly DateOnly Day = new(2026, 12, 15);
    private static readonly Uri Address = new("https://calendar.example.test/published/calendar.ics");

    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 12, day, hour, minute, 0, KstOffset);

    private static List<AgendaItem> Fixture() =>
        CalendarClient.ParseDay(StubHandler.Fixture("outlook-calendar.ics"), Day, Kst).ToList();

    [Fact]
    public void Day_lists_overlapping_events_all_day_first_then_by_start()
    {
        var expected = new List<AgendaItem>
        {
            new AgendaItem("휴가", At(15, 0), At(16, 0), true),
            new AgendaItem("밤샘 배포", At(14, 23), At(15, 1), false),
            new AgendaItem("주간 점검", At(15, 10), At(15, 10, 30), false),
            new AgendaItem("회의", At(15, 14), At(15, 15), false),
            new AgendaItem("UTC 일정", At(15, 17), At(15, 18), false),
        };

        Assert.Equal(expected, Fixture());
    }

    [Fact]
    public void Cancelled_and_other_day_events_are_left_out()
    {
        var titles = Fixture().Select(item => item.Title).ToList();

        Assert.DoesNotContain("취소된 일정", titles);
        Assert.DoesNotContain("내일 일정", titles);
    }

    [Fact]
    public void A_day_without_events_is_empty()
    {
        var items = CalendarClient.ParseDay(StubHandler.Fixture("outlook-calendar.ics"), new DateOnly(2026, 12, 17), Kst);

        Assert.Empty(items);
    }

    [Theory]
    [InlineData("<html><body>Sign in</body></html>")]
    [InlineData("")]
    public void Content_that_is_not_a_calendar_is_a_format_error(string content)
    {
        Assert.Throws<FormatException>(() => CalendarClient.ParseDay(content, Day, Kst));
    }

    [Fact]
    public void A_document_with_two_calendars_is_a_format_error()
    {
        const string one = "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:test\r\nEND:VCALENDAR\r\n";

        Assert.Throws<FormatException>(() => CalendarClient.ParseDay(one + one, Day, Kst));
    }

    [Theory]
    [InlineData(9, 0, "주간 점검")]
    [InlineData(10, 15, "주간 점검")]
    [InlineData(10, 30, "회의")]
    [InlineData(14, 30, "회의")]
    [InlineData(15, 0, "UTC 일정")]
    public void Next_is_the_first_timed_event_that_has_not_ended(int hour, int minute, string expectedTitle)
    {
        var next = CalendarClient.Next(Fixture(), At(15, hour, minute));

        Assert.Equal(expectedTitle, next?.Title);
    }

    [Fact]
    public void Next_is_missing_after_the_last_event_and_never_an_all_day_event()
    {
        Assert.Null(CalendarClient.Next(Fixture(), At(15, 18, 30)));
    }

    [Fact]
    public async Task Fetch_downloads_the_address_and_returns_the_day()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(StubHandler.Fixture("outlook-calendar.ics")),
        });
        var client = new CalendarClient(new HttpClient(handler));

        var items = await client.FetchDayAsync(Address, Day, Kst, CancellationToken.None);

        Assert.Equal(5, items.Count);
        Assert.Equal(Address, Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task Fetch_surfaces_http_errors()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var client = new CalendarClient(new HttpClient(handler));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.FetchDayAsync(Address, Day, Kst, CancellationToken.None));
    }
}
```

- [ ] **Step 3: 커밋하고 자동 빌드가 실패하는지 확인**

```bash
git add tests/WinHud.Core.Tests/Fixtures/outlook-calendar.ics tests/WinHud.Core.Tests/Online/CalendarClientTests.cs
git commit -m "test(core): add calendar client tests and sample calendar"
git push
scripts/ci-wait.sh
```

Expected: 실패. `error CS0246`으로 `AgendaItem`과 `CalendarClient`를 찾을 수 없다고 나온다.

- [ ] **Step 4: 구현**

`src/WinHud.Core/WinHud.Core.csproj` 전체를 다음으로 바꾼다.
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <RootNamespace>WinHud.Core</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Ical.Net" Version="5.2.4" />
  </ItemGroup>
</Project>
```

`src/WinHud.Core/Online/AgendaItem.cs`
```csharp
namespace WinHud.Core.Online;

/// <summary>화면에 보여줄 일정 하나. 시각은 화면의 시간대로 맞춰져 있다.</summary>
public sealed record AgendaItem(string Title, DateTimeOffset Start, DateTimeOffset End, bool IsAllDay);
```

`src/WinHud.Core/Online/CalendarClient.cs`
```csharp
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace WinHud.Core.Online;

/// <summary>
/// 게시된 ICS 주소에서 일정을 받아 하루치를 뽑는다.
/// 주소와 일정 내용은 비밀이므로 예외 메시지에 넣지 않는다.
/// </summary>
public sealed class CalendarClient
{
    /// <summary>
    /// 찾는 범위를 앞뒤로 넓히는 폭. Ical.Net은 시간대 없는 시각을 시간대를 무시하고 비교하므로,
    /// 넉넉히 찾은 뒤 하루와 겹치는지는 여기서 직접 판정한다.
    /// </summary>
    private static readonly TimeSpan SearchSlack = TimeSpan.FromDays(2);

    private readonly HttpClient _http;

    public CalendarClient(HttpClient http) => _http = http;

    public async Task<IReadOnlyList<AgendaItem>> FetchDayAsync(Uri icsUri, DateOnly day, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(icsUri, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var ics = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ParseDay(ics, day, zone);
    }

    public static IReadOnlyList<AgendaItem> ParseDay(string ics, DateOnly day, TimeZoneInfo zone)
    {
        if (!ics.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("The content is not an iCalendar document.");
        }

        try
        {
            var calendar = Ical.Net.Calendar.Load(ics);
            if (calendar is null)
            {
                throw new FormatException("The content is not an iCalendar document.");
            }

            return ReadDay(calendar, day, zone);
        }
        catch (Exception ex) when (ex is not FormatException && ex is not OutOfMemoryException)
        {
            // 원래 예외의 메시지에는 일정 내용이 섞일 수 있어서 예외의 종류만 남긴다.
            throw new FormatException($"The iCalendar document could not be read ({ex.GetType().Name}).");
        }
    }

    public static AgendaItem? Next(IReadOnlyList<AgendaItem> items, DateTimeOffset now) =>
        items
            .Where(item => !item.IsAllDay && item.End > now)
            .OrderBy(item => item.Start)
            .FirstOrDefault();

    private static List<AgendaItem> ReadDay(Ical.Net.Calendar calendar, DateOnly day, TimeZoneInfo zone)
    {
        var dayStart = StartOfDay(day, zone);
        var dayEnd = StartOfDay(day.AddDays(1), zone);
        var searchFrom = new CalDateTime((dayStart - SearchSlack).UtcDateTime, CalDateTime.UtcTzId);
        var stopAt = dayEnd + SearchSlack;

        var items = new List<AgendaItem>();
        foreach (var occurrence in calendar.GetOccurrences<CalendarEvent>(searchFrom))
        {
            var start = ToOffset(occurrence.Period.StartTime, zone);
            if (start >= stopAt)
            {
                break;
            }

            if (occurrence.Source is not CalendarEvent source || !source.IsActive)
            {
                continue;
            }

            var endTime = occurrence.Period.EffectiveEndTime;
            var end = endTime is null ? start : ToOffset(endTime, zone);
            var overlapsDay = start < dayEnd && (end > dayStart || (end == start && start >= dayStart));
            if (!overlapsDay)
            {
                continue;
            }

            var isAllDay = !occurrence.Period.StartTime.HasTime;
            items.Add(new AgendaItem(source.Summary ?? string.Empty, start, end, isAllDay));
        }

        return items
            .OrderBy(item => item.IsAllDay ? 0 : 1)
            .ThenBy(item => item.Start)
            .ToList();
    }

    private static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private static DateTimeOffset ToOffset(CalDateTime time, TimeZoneInfo zone)
    {
        if (time.IsFloating)
        {
            // 시간대 없는 시각(종일 일정 포함)은 화면의 시간대에서의 시각으로 본다.
            var local = DateTime.SpecifyKind(time.Value, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        var utc = DateTime.SpecifyKind(time.AsUtc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(utc), zone);
    }
}
```

- [ ] **Step 5: 커밋하고 자동 빌드가 통과하는지 확인**

```bash
git add src/WinHud.Core/WinHud.Core.csproj src/WinHud.Core/Online/AgendaItem.cs src/WinHud.Core/Online/CalendarClient.cs
git commit -m "feat(core): add ICS calendar client"
git push
scripts/ci-wait.sh
```

Expected: 통과. 테스트 143개.

---

### Task 9: develop으로 PR 올리기

**Files:** 없음

- [ ] **Step 1: 브랜치 상태 확인**

```bash
git status -sb
git log --oneline develop..feature/core-foundation
```

Expected: 작업 폴더가 깨끗하고, 커밋 18개가 보인다(문서 2개, Task마다 2개).

- [ ] **Step 2: PR 만들기**

```bash
gh pr create --base develop --head feature/core-foundation \
  --title "feat(core): add solution skeleton and core library" \
  --body "$(cat <<'EOF'
## 요약

- 솔루션 뼈대와 푸시할 때 도는 자동 빌드(GitHub Actions, windows-latest)를 추가했습니다.
- Windows 없이 테스트되는 `WinHud.Core`를 구현했습니다: 값과 저장소, 수집 주기 관리, 표시 규칙, 센서 메시지, 설정, 날씨, 일정.
- 계획 문서: `docs/plans/01-core.md`, 설계 문서: `docs/design.md`

## 확인

- 자동 빌드에서 단위 테스트 143개 통과

## 다음

- 계획 2: PC 실험 시제품 세 가지 (설계 9절)

🤖 Generated with [Claude Code](https://claude.com/claude-code)
EOF
)"
```

- [ ] **Step 3: PR의 자동 빌드 결과 확인**

```bash
gh pr checks
```

Expected: `build-test`가 pass. Task 8의 마지막 푸시에서 돈 결과가 그대로 보인다. 병합은 사용자가 한다.

---

## 계획에서 정한 것 (설계 문서에 없던 세부)

- 한 수집기는 항목 하나를 맡는다. 값이 여러 개인 항목(예: 네트워크 속도)은 값의 타입을 묶음으로 만든다.
- 주기 없이 바뀔 때 알려 오는 항목(활성 창, 미디어, 센서 도우미의 값)은 `PollScheduler`를 거치지 않고 `SnapshotStore.Publish`로 바로 넣는다. 그 수집기는 계획 3에서 만든다.
- `PollScheduler`는 250ms마다 읽을 때가 된 수집기를 확인한다. 구독이 바뀌면 최대 250ms 안에 반영된다.
- 재시도 간격은 `주기 × 2^실패 횟수`이고 1분을 넘지 않는다. 주기가 1분보다 긴 항목(날씨, 일정)은 실패하면 1분 뒤에 다시 시도한다.
- 지원되지 않는 항목(`NotSupportedException`)은 "미지원"으로 한 번 표시하고 다시 읽지 않는다.
- 마지막으로 성공한 값은 이력과 따로 보관한다. 인터넷이 끊겨 실패가 이어져도 날씨와 일정의 마지막 값과 받은 시각을 보여줄 수 있다.
- 센서 메시지의 한도는 센서 128개, `id`와 `name` 각 128자, 한 줄 262144자다.
- 날씨는 현재 값과 앞으로 6시간의 시간별 예보를 받는다.
- "오늘 일정"은 PC 시간대의 자정부터 다음 자정 사이와 겹치는 일정이다. "다음 일정"은 그중 아직 끝나지 않은 일정에서 가장 먼저 시작하는 것으로, 진행 중인 일정을 포함하고 종일 일정은 뺀다.
- 설정의 잘못된 값은 이름 목록(`InvalidKeys`)으로 돌려준다. 로그에 남기는 것은 계획 4에서 한다.
- 단축키 문자열의 해석(어떤 키인지)은 계획 4에서 한다. 여기서는 비어 있지 않은 문자열인지만 본다.
