# Windows 수집기 구현 계획 (계획 3/5)

> **For agentic workers:** REQUIRED SUB-SKILL: Use community-skills:subagent-driven-development (recommended) or community-skills:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 일반 권한으로 읽는 수집기 열 개(CPU 전체·코어별, 메모리, GPU, 디스크, 네트워크, 핑, 프로세스, 활성 창, 미디어)를 만들고, 실제 PC에서 값이 맞는지 확인한다.

**Architecture:** 수집기는 `WinHud.Sources.Windows` 프로젝트에 두고, 하나하나가 계획 1의 `MetricSource<T>`를 상속해 `SnapshotStore`에 값을 넣는다. 항목 이름과 값의 모양은 Core에 두어 화면이 수집기를 모르고도 값을 읽게 한다. Windows API를 부르는 부분은 얇게 두고, 계산(이름 해석, 속도, 사용률, 고르기)은 따로 떼어 단위 테스트한다. 실제 PC에서의 확인은 실험 프로젝트의 `collect` 명령으로 한다.

**Tech Stack:** C#, .NET 10(`net10.0-windows10.0.19041.0`), System.Diagnostics.PerformanceCounter 10.0.16, DXGI, Windows 런타임 API(미디어 세션), xUnit 2.9.3, GitHub Actions(windows-latest)

**Spec:** [docs/design.md](../design.md) 3절 "구조", 5절 "데이터 수집", 6절 "개인정보", 7절 "오류 처리"

## 전체 계획에서의 위치

계획 3을 쓰다가 둘로 나눴다(2026-12-16). 수집기와 센서 도우미는 Core만 같이 쓰고 서로 독립이다. 계획 2까지의 문서에는 계획이 4개로 적혀 있다.

| 계획 | 내용 | 상태 |
|---|---|---|
| 1 | 기반과 Core | 구현됨 (PR 1) |
| 2 | PC 실험 | 구현됨 (PR 2) |
| 3 | 일반 권한 Windows 수집기 (이 문서) | 작성됨 |
| 4 | 센서 도우미와 파이프: 온도·팬, 보여줄 센서 고르기, 작업 스케줄러 등록 | 이 계획 뒤에 작성 |
| 5 | 화면과 앱: WPF 창, 단축키, 트레이, 로그, 일정 주소 저장 | 계획 4 뒤에 작성 |

## 이 문서의 세 부분

| 부분 | 누가 | 어디서 | 작업 |
|---|---|---|---|
| A | Mac의 Claude 세션 | Mac. 확인은 GitHub 자동 빌드 | 1~8: 수집기와 `collect` 명령 작성 |
| B | PC의 Claude 세션 | 실제 Windows PC (가상 머신 아님) | 9~10: 빌드, 수집기 값 확인, 결과 커밋 |
| C | Mac의 Claude 세션 | Mac | 11: 결과를 설계에 반영, PR |

B 부분은 PC의 세션이 이 문서만 읽고 할 수 있게 썼다. PC의 세션은 "B 부분" 절부터 읽으면 된다.

## Global Constraints

- 브랜치: `develop`에서 `feature/windows-sources`를 만든다. 끝나면 `develop`으로 PR을 올린다. 병합은 사용자가 요청하면 한다.
- 커밋 메시지는 `type(scope): subject` 한 줄, 영어, 본문과 Co-Authored-By 없음. 이 문서에 적힌 메시지를 그대로 쓴다. 이 문서에 없는 커밋을 하게 되면 메시지를 사용자에게 보여주고 승인받는다.
- Mac에는 .NET을 설치하지 않는다. A 부분의 확인은 푸시한 뒤 `scripts/ci-wait.sh`로 한다.
- 수집기 프로젝트와 그 테스트의 대상은 `net10.0-windows10.0.19041.0`이다(설계 3절). 패키지는 `System.Diagnostics.PerformanceCounter` 10.0.16 하나만 더한다.
- 개인정보(설계 6절): 창 제목, 프로세스 이름, 미디어 제목·가수, IP 주소는 결과 파일, 커밋, 예외 메시지, 테스트 출력, Claude 세션이 보는 출력에 나오면 안 된다. 이 값들은 사용자가 자기 터미널에서 `--show-private`를 붙여 돌릴 때만 화면에 나온다.
- 수집기의 주기는 설계 5절의 표를 따른다: CPU·메모리·GPU·네트워크·활성 창 1초, 프로세스·미디어 2초, 핑 5초, 디스크 30초.
- 수집기는 생성자에서 Windows API를 부르지 않는다(변경 이벤트 구독은 예외). 처음 읽을 때 준비한다. 앱이 뜨는 것을 늦추지 않고 생성자가 예외를 던지지 않게 하기 위해서다.
- 수집기는 읽지 못하면 예외를 던진다. 그러면 `PollScheduler`가 그 항목을 "실패"로 표시하고 간격을 늘려 다시 읽는다. 이 PC에서 영영 읽을 수 없는 경우에만 `NotSupportedException`을 던진다.
- 네임스페이스는 폴더와 상관없이 모두 `WinHud.Sources.Windows`다. 이 프로젝트 안에서는 `Windows.`로 시작하는 이름(Windows 런타임 API)을 코드 본문에 직접 쓰지 않고 파일 맨 위의 `using`으로만 가져온다. 본문에 쓰면 `WinHud.Sources.Windows`로 해석되어 컴파일되지 않는다.
- PC 확인은 가상 머신이 아니라 실제 PC에서 한다. GPU, 미디어, 사용자가 쓰는 창은 가상 머신에 없다.
- 테스트 이름은 영어, 주석과 화면 안내는 한국어.

## 파일 구조

```
src/WinHud.Core/Metrics/
  MetricKeys.cs                 항목 이름 (새로 만듦)
  MetricValues.cs               값의 모양: 메모리, GPU, 디스크, 네트워크, 프로세스, 활성 창, 미디어 (새로 만듦)
src/WinHud.Sources.Windows/
  WinHud.Sources.Windows.csproj
  WindowsSources.cs             수집기 열 개를 만들어 묶음으로 돌려준다
  Counters/SamplePair.cs        두 번 읽은 차이로 계산하는 항목의 직전 값 보관
  Counters/Percent.cs           0~100으로 자르기
  Counters/CounterReader.cs     성능 카운터 카테고리 읽기
  Cpu/CpuInstances.cs           CPU 카운터의 인스턴스 이름 해석
  Cpu/CpuTotalSource.cs         cpu.total
  Cpu/CpuCoresSource.cs         cpu.cores
  Memory/MemorySource.cs        memory
  Disk/DiskSource.cs            disks
  Gpu/GpuAdapter.cs             어댑터 정보와 고르기
  Gpu/DxgiAdapters.cs           DXGI로 어댑터 나열
  Gpu/GpuCounterNames.cs        GPU 카운터의 인스턴스 이름 해석
  Gpu/GpuLoad.cs                엔진별 합계와 가장 바쁜 엔진
  Gpu/GpuSource.cs              gpu
  Network/NetworkPicker.cs      인터넷으로 나가는 인터페이스 고르기
  Network/ByteRate.cs           누적 바이트 수를 초당 속도로
  Network/NetworkSource.cs      network
  Network/PingSource.cs         ping
  Processes/ProcessCpu.cs       CPU 시간 차이로 상위 5개 계산
  Processes/ProcessSource.cs    processes
  Activity/ActiveWindowSource.cs activeWindow
  Activity/MediaSource.cs       media
tests/WinHud.Core.Tests/Metrics/
  MetricValuesTests.cs, MetricKeysTests.cs
tests/WinHud.Sources.Windows.Tests/
  WinHud.Sources.Windows.Tests.csproj
  (수집기마다 테스트 파일 하나씩. 각 작업에 적혀 있다)
experiments/WinHud.Experiments/CollectProbe/
  CollectValues.cs              저장소에서 꺼낸 값 묶음
  CollectChecks.cs              값이 말이 되는지 판정
  CollectLines.cs               결과 줄 만들기 (파일용과 화면 전용을 나눈다)
  CollectCommand.cs             `collect` 명령
experiments/WinHud.Experiments.Tests/
  CollectChecksTests.cs, CollectLinesTests.cs
experiments/results/collect.txt PC에서 나온 결과
```

고치는 파일: `WinHud.slnx`, `.github/workflows/build.yml`, `scripts/ci-wait.sh`, `docs/design.md`, `experiments/WinHud.Experiments/WinHud.Experiments.csproj`, `experiments/WinHud.Experiments/Commands.cs`, `experiments/WinHud.Experiments.Tests/WinHud.Experiments.Tests.csproj`

테스트는 두 가지다. 계산을 보는 단위 테스트는 어디서나 같은 결과가 나온다. 실제로 읽어 보는 테스트는 자동 빌드의 Windows와 PC에서 Windows API를 진짜로 부른다. 자동 빌드 기계에는 그래픽카드, 재생 중인 미디어가 없으므로 GPU와 미디어는 "죽지 않는다"까지만 자동으로 확인되고, 값이 맞는지는 B 부분에서 본다.

## 시작 전 준비 (Mac)

- [ ] **브랜치 만들기**

```bash
cd /Users/n22602016/project/WinHUD
git switch develop
git pull --ff-only
git switch -c feature/windows-sources
git config user.email
```

Expected: 마지막 줄에 개인 GitHub 계정의 메일이 나온다. 회사 메일이면 멈추고 사용자에게 알린다.

- [ ] **설계 문서 고치기**

이 계획에서 정한 것 네 가지를 설계에 반영한다. 활성 창과 미디어를 이벤트가 아니라 주기적으로 조회한다(사용자 결정, 2026-12-16). 수집기 테스트 프로젝트를 더한다. GPU 항목이 어느 그래픽카드를 가리키는지 정한다. 활성 창은 HUD 자신의 창을 건너뛴다. `docs/design.md`를 다음과 같이 바꾼다. 항목마다 첫 번째 블록이 지금의 글이고 두 번째 블록이 바꾼 뒤의 글이다.

3절 프로젝트 표의 마지막 줄 아래에 한 줄을 더한다:
```
| `WinHud.Core.Tests` | net10.0 | Core 단위 테스트 | 가능 |
```
```
| `WinHud.Core.Tests` | net10.0 | Core 단위 테스트 | 가능 |
| `WinHud.Sources.Windows.Tests` | net10.0-windows10.0.19041.0 | 수집기 테스트. 계산은 단위 테스트로 보고, 읽기는 자동 빌드의 Windows에서 실제로 읽어 본다 | 불가 |
```

3절 "Core의 구성 요소" 표의 마지막 줄 아래에 한 줄을 더한다:
```
| `SensorMessage` | 도우미와 HUD가 주고받는 메시지 형식과 검증 | 없음 |
```
```
| `SensorMessage` | 도우미와 HUD가 주고받는 메시지 형식과 검증 | 없음 |
| `MetricKeys`와 값 타입 | 항목 이름과 그 값의 모양(메모리, GPU, 디스크, 네트워크, 프로세스, 활성 창, 미디어). 수집기와 화면이 같은 것을 쓴다 | `MetricKey` |
```

5절 "수집 항목" 표의 CPU 줄:
```
| CPU 사용률(전체·코어별) | Windows 성능 카운터 | 1초 | 일반 |
```
```
| CPU 사용률(전체·코어별) | Windows 성능 카운터(Processor Information의 % Processor Utility). 작업 관리자와 같은 값이다 | 1초 | 일반 |
```

5절 "수집 항목" 표의 활성 창과 미디어 줄:
```
| 활성 창 | 활성 창 변경 이벤트 | 바뀔 때 | 일반 |
| 재생 중 미디어 | Windows 미디어 세션 API | 바뀔 때 | 일반 |
```
```
| 활성 창 | 활성 창 조회(`GetForegroundWindow`) | 1초 | 일반 |
| 재생 중 미디어 | Windows 미디어 세션 API | 2초 | 일반 |
```

5절 표 아래의 한 줄:
```
접근이 거부되는 프로세스는 목록에서 건너뛴다.
```
```
접근이 거부되는 프로세스는 목록에서 건너뛴다.

GPU 항목은 소프트웨어 어댑터를 빼고 전용 메모리가 가장 큰 어댑터를 가리킨다. 내장 그래픽과 외장 그래픽카드가 함께 있으면 외장이 골라진다. 사용률은 작업 관리자처럼 가장 바쁜 엔진의 값이다.

활성 창은 HUD 자신의 창이 활성일 때 그 직전의 창을 유지한다.
```

5절 "수집 규칙"의 첫 줄:
```
- 화면에 보이는 항목만 읽는다. 오버레이 상태에서는 띠에 나오는 항목만 읽고, 코어별 사용률·프로세스·핑·디스크 등은 전체 화면을 열 때 시작해 닫으면 멈춘다.
```
```
- 화면에 보이는 항목만 읽는다. 오버레이 상태에서는 띠에 나오는 항목만 읽고, 코어별 사용률·프로세스·핑·디스크 등은 전체 화면을 열 때 시작해 닫으면 멈춘다. 활성 창은 예외로 오버레이 상태에서도 읽는다. 전체 화면 HUD를 열면 HUD가 활성 창이 되므로 열기 직전의 창을 알고 있어야 한다.
```

8절 "자동 테스트"의 마지막 줄 아래(`### 푸시할 때 자동 빌드` 위)에 문단을 더한다:
```
- 경고 색 판정과 표시 형식.
```
```
- 경고 색 판정과 표시 형식.

수집기 테스트(`WinHud.Sources.Windows.Tests`)도 자동 빌드에서 돈다.

- 계산: 카운터 인스턴스 이름 해석, 가장 바쁜 GPU 엔진, 그래픽카드 고르기, 네트워크 인터페이스 고르기, 바이트 속도, 프로세스 상위 5개.
- 읽기: CPU, 메모리, 디스크, 네트워크, 핑, 프로세스, 활성 창을 실제로 읽어 값이 범위 안인지 본다. GPU와 미디어는 자동 빌드 기계에 없어서 PC에서 확인한다.
```

9절 "실험 결과" 아래의 두 줄:
```
실험에서 알게 된 것이다. 계획 3과 4에서 다룬다.
```
```
실험에서 알게 된 것이다. 계획 3~5에서 다룬다.
```
```
- 대상 PC에는 CPU 내장 그래픽과 외장 그래픽카드가 함께 잡힌다. GPU 항목이 외장 그래픽카드를 가리키게 한다.
```
```
- 대상 PC에는 CPU 내장 그래픽과 외장 그래픽카드가 함께 잡힌다. GPU 항목이 외장 그래픽카드를 가리키게 한다. 고르는 규칙은 5절에 적었다.
```

```bash
git add docs/design.md
git commit -m "docs(design): poll active window and media and add collector tests"
```

- [ ] **자동 빌드 대기 스크립트 고치기**

테스트 프로젝트가 셋이 되면 요약 줄이 네 줄이라 지금의 `tail -n 3`으로는 한 줄이 잘린다. `scripts/ci-wait.sh`의 한 줄을 바꾼다.

```
  gh run view "$id" --log | grep -E 'Passed!|Failed!|Test summary:' | tail -n 3 || true
```
```
  gh run view "$id" --log | grep -E 'Passed!|Failed!|Test summary:' | tail -n 5 || true
```

```bash
git add scripts/ci-wait.sh
git commit -m "chore(scripts): show every test project in ci-wait output"
```

- [ ] **이 계획 문서 커밋**

```bash
git add docs/plans/03-windows-sources.md
git commit -m "docs(plan): add Windows collectors plan"
git push -u origin feature/windows-sources
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Core.Tests` 143개, `WinHud.Experiments.Tests` 39개.

---

# A 부분: 수집기 작성 (Mac)

### Task 1: 항목 이름과 값 타입 (Core)

**Files:**
- Create: `src/WinHud.Core/Metrics/MetricValues.cs`
- Create: `src/WinHud.Core/Metrics/MetricKeys.cs`
- Test: `tests/WinHud.Core.Tests/Metrics/MetricValuesTests.cs`
- Test: `tests/WinHud.Core.Tests/Metrics/MetricKeysTests.cs`

**Interfaces:**
- Consumes: 계획 1의 `MetricKey<T>(string Name)`, `SnapshotStore.Publish`, `SnapshotStore.TryGetLatest`, `MetricReading<T>.Ok(T value, DateTimeOffset time)`
- Produces (네임스페이스 `WinHud.Core.Metrics`):
  - `record MemoryUsage(ulong TotalBytes, ulong UsedBytes)` + `double UsedPercent`
  - `record GpuUsage(string Name, double UsagePercent, ulong VramUsedBytes, ulong VramTotalBytes)` + `double VramPercent`
  - `record DiskUsage(string Name, long TotalBytes, long FreeBytes)` + `long UsedBytes`, `double UsedPercent`
  - `record NetworkState(bool IsConnected, string InterfaceName, string Address, double DownBytesPerSecond, double UpBytesPerSecond)` + `static NetworkState Disconnected`
  - `record ProcessUsage(int Id, string Name, double CpuPercent)`
  - `record ActiveWindow(string Title, string ProcessName)` + `static ActiveWindow None`
  - `record MediaInfo(string Title, string Artist, bool IsPlaying)` + `static MediaInfo None`
  - `static class MetricKeys`: `CpuTotal`(`MetricKey<double>`, "cpu.total"), `CpuCores`(`MetricKey<IReadOnlyList<double>>`, "cpu.cores"), `Memory`("memory"), `Gpu`("gpu"), `Disks`(`MetricKey<IReadOnlyList<DiskUsage>>`, "disks"), `Network`("network"), `Ping`(`MetricKey<double>`, "ping", 단위 ms), `Processes`(`MetricKey<IReadOnlyList<ProcessUsage>>`, "processes"), `ActiveWindow`("activeWindow"), `Media`("media")

- [ ] **Step 1: 실패하는 테스트 쓰기**

`tests/WinHud.Core.Tests/Metrics/MetricValuesTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricValuesTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    [Fact]
    public void Memory_used_percent_is_used_over_total()
    {
        var memory = new MemoryUsage(32 * GiB, 8 * GiB);

        Assert.Equal(25.0, memory.UsedPercent, 6);
    }

    [Fact]
    public void Memory_used_percent_is_zero_when_total_is_unknown()
    {
        Assert.Equal(0.0, new MemoryUsage(0, 0).UsedPercent);
    }

    [Fact]
    public void Gpu_vram_percent_is_used_over_total()
    {
        var gpu = new GpuUsage("Card", 40.0, 3 * GiB, 12 * GiB);

        Assert.Equal(25.0, gpu.VramPercent, 6);
    }

    [Fact]
    public void Gpu_vram_percent_is_zero_when_total_is_unknown()
    {
        Assert.Equal(0.0, new GpuUsage("Card", 40.0, 0, 0).VramPercent);
    }

    [Fact]
    public void Disk_used_is_total_minus_free()
    {
        var disk = new DiskUsage("C:", 1000, 250);

        Assert.Equal(750, disk.UsedBytes);
        Assert.Equal(75.0, disk.UsedPercent, 6);
    }

    [Fact]
    public void Disk_used_percent_is_zero_when_total_is_unknown()
    {
        Assert.Equal(0.0, new DiskUsage("C:", 0, 0).UsedPercent);
    }

    [Fact]
    public void Disconnected_network_has_no_address_and_no_speed()
    {
        var network = NetworkState.Disconnected;

        Assert.False(network.IsConnected);
        Assert.Equal("", network.InterfaceName);
        Assert.Equal("", network.Address);
        Assert.Equal(0.0, network.DownBytesPerSecond);
        Assert.Equal(0.0, network.UpBytesPerSecond);
    }

    [Fact]
    public void No_active_window_and_no_media_are_empty()
    {
        Assert.Equal(new ActiveWindow("", ""), ActiveWindow.None);
        Assert.Equal(new MediaInfo("", "", false), MediaInfo.None);
    }
}
```

`tests/WinHud.Core.Tests/Metrics/MetricKeysTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricKeysTests
{
    [Fact]
    public void Key_names_are_distinct()
    {
        var names = new[]
        {
            MetricKeys.CpuTotal.Name,
            MetricKeys.CpuCores.Name,
            MetricKeys.Memory.Name,
            MetricKeys.Gpu.Name,
            MetricKeys.Disks.Name,
            MetricKeys.Network.Name,
            MetricKeys.Ping.Name,
            MetricKeys.Processes.Name,
            MetricKeys.ActiveWindow.Name,
            MetricKeys.Media.Name,
        };

        Assert.Equal(10, names.Distinct().Count());
    }

    [Fact]
    public void A_value_published_under_a_key_is_read_back_with_its_type()
    {
        var store = new SnapshotStore();
        var time = new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

        store.Publish(MetricKeys.CpuCores, MetricReading<IReadOnlyList<double>>.Ok(new[] { 10.0, 20.0 }, time));

        Assert.True(store.TryGetLatest(MetricKeys.CpuCores, out var reading));
        Assert.Equal(new[] { 10.0, 20.0 }, reading.Value!);
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add tests/WinHud.Core.Tests/Metrics/MetricValuesTests.cs tests/WinHud.Core.Tests/Metrics/MetricKeysTests.cs
git commit -m "test(core): add metric key and value type tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 빌드 단계에서 `error CS0246`(`MemoryUsage`를 찾을 수 없음)과 `error CS0103`(`MetricKeys`가 없음).

- [ ] **Step 3: 구현**

`src/WinHud.Core/Metrics/MetricValues.cs`
```csharp
namespace WinHud.Core.Metrics;

/// <summary>물리 메모리. 단위는 바이트.</summary>
public sealed record MemoryUsage(ulong TotalBytes, ulong UsedBytes)
{
    public double UsedPercent => TotalBytes == 0 ? 0 : 100.0 * UsedBytes / TotalBytes;
}

/// <summary>그래픽카드 하나의 사용률과 전용 메모리(VRAM). 메모리 단위는 바이트.</summary>
public sealed record GpuUsage(string Name, double UsagePercent, ulong VramUsedBytes, ulong VramTotalBytes)
{
    public double VramPercent => VramTotalBytes == 0 ? 0 : 100.0 * VramUsedBytes / VramTotalBytes;
}

/// <summary>드라이브 하나. 단위는 바이트.</summary>
public sealed record DiskUsage(string Name, long TotalBytes, long FreeBytes)
{
    public long UsedBytes => TotalBytes - FreeBytes;

    public double UsedPercent => TotalBytes <= 0 ? 0 : 100.0 * UsedBytes / TotalBytes;
}

/// <summary>인터넷으로 나가는 네트워크 연결의 상태와 속도. 속도 단위는 초당 바이트.</summary>
public sealed record NetworkState(bool IsConnected, string InterfaceName, string Address, double DownBytesPerSecond, double UpBytesPerSecond)
{
    public static NetworkState Disconnected { get; } = new(false, "", "", 0, 0);
}

/// <summary>프로세스 하나의 CPU 사용률. 모든 코어를 합친 전체를 100으로 본다.</summary>
public sealed record ProcessUsage(int Id, string Name, double CpuPercent);

/// <summary>사용자가 쓰고 있는 창.</summary>
public sealed record ActiveWindow(string Title, string ProcessName)
{
    public static ActiveWindow None { get; } = new("", "");
}

/// <summary>재생 중이거나 멈춰 둔 미디어.</summary>
public sealed record MediaInfo(string Title, string Artist, bool IsPlaying)
{
    public static MediaInfo None { get; } = new("", "", false);
}
```

`src/WinHud.Core/Metrics/MetricKeys.cs`
```csharp
namespace WinHud.Core.Metrics;

/// <summary>항목 이름. 수집기는 이 이름으로 값을 넣고 화면은 이 이름으로 값을 읽는다.</summary>
public static class MetricKeys
{
    /// <summary>CPU 전체 사용률(%).</summary>
    public static readonly MetricKey<double> CpuTotal = new("cpu.total");

    /// <summary>논리 프로세서별 사용률(%). 번호 순이다.</summary>
    public static readonly MetricKey<IReadOnlyList<double>> CpuCores = new("cpu.cores");

    public static readonly MetricKey<MemoryUsage> Memory = new("memory");

    public static readonly MetricKey<GpuUsage> Gpu = new("gpu");

    public static readonly MetricKey<IReadOnlyList<DiskUsage>> Disks = new("disks");

    public static readonly MetricKey<NetworkState> Network = new("network");

    /// <summary>핑 응답 시간(ms).</summary>
    public static readonly MetricKey<double> Ping = new("ping");

    /// <summary>CPU를 많이 쓰는 순으로 최대 5개.</summary>
    public static readonly MetricKey<IReadOnlyList<ProcessUsage>> Processes = new("processes");

    public static readonly MetricKey<ActiveWindow> ActiveWindow = new("activeWindow");

    public static readonly MetricKey<MediaInfo> Media = new("media");
}
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add src/WinHud.Core/Metrics/MetricValues.cs src/WinHud.Core/Metrics/MetricKeys.cs
git commit -m "feat(core): add metric keys and value types"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Core.Tests` 153개, `WinHud.Experiments.Tests` 39개.

### Task 2: 수집기 프로젝트 뼈대, 메모리와 디스크

**Files:**
- Create: `src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj`
- Create: `src/WinHud.Sources.Windows/Memory/MemorySource.cs`
- Create: `src/WinHud.Sources.Windows/Disk/DiskSource.cs`
- Create: `tests/WinHud.Sources.Windows.Tests/WinHud.Sources.Windows.Tests.csproj`
- Test: `tests/WinHud.Sources.Windows.Tests/MemorySourceTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/DiskSourceTests.cs`
- Modify: `WinHud.slnx`

**Interfaces:**
- Consumes: 계획 1의 `MetricSource<T>`(생성자 `(MetricKey<T> key, TimeSpan interval, SnapshotStore store, TimeProvider time)`, 재정의할 것 `protected abstract Task<T> ReadAsync(CancellationToken)`, 공개 `Task PollAsync(CancellationToken)`, `string Name`, `TimeSpan Interval`), Task 1의 `MetricKeys.Memory`, `MetricKeys.Disks`, `MemoryUsage`, `DiskUsage`
- Produces (네임스페이스 `WinHud.Sources.Windows`):
  - `public sealed class MemorySource : MetricSource<MemoryUsage>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 1초
  - `public sealed class DiskSource : MetricSource<IReadOnlyList<DiskUsage>>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 30초. 드라이브 이름은 `C:`처럼 역슬래시 없이 준다
  - 테스트 프로젝트는 수집기 프로젝트의 `internal` 멤버를 볼 수 있다(`InternalsVisibleTo`)

- [ ] **Step 1: 프로젝트 두 개와 실패하는 테스트 쓰기**

`src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <RootNamespace>WinHud.Sources.Windows</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="WinHud.Sources.Windows.Tests" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../WinHud.Core/WinHud.Core.csproj" />
  </ItemGroup>
</Project>
```

`tests/WinHud.Sources.Windows.Tests/WinHud.Sources.Windows.Tests.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <RootNamespace>WinHud.Sources.Windows.Tests</RootNamespace>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.11.1" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
</Project>
```

`WinHud.slnx` (전체를 이 내용으로 바꾼다)
```xml
<Solution>
  <Folder Name="/experiments/">
    <Project Path="experiments/WinHud.Experiments/WinHud.Experiments.csproj" />
    <Project Path="experiments/WinHud.Experiments.Tests/WinHud.Experiments.Tests.csproj" />
  </Folder>
  <Folder Name="/src/">
    <Project Path="src/WinHud.Core/WinHud.Core.csproj" />
    <Project Path="src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/WinHud.Core.Tests/WinHud.Core.Tests.csproj" />
    <Project Path="tests/WinHud.Sources.Windows.Tests/WinHud.Sources.Windows.Tests.csproj" />
  </Folder>
</Solution>
```

`tests/WinHud.Sources.Windows.Tests/MemorySourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class MemorySourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_second()
    {
        var source = new MemorySource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("memory", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    [Fact]
    public async Task Reads_total_and_used_physical_memory()
    {
        var store = new SnapshotStore();
        var source = new MemorySource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Memory, out var reading));
        Assert.True(reading.IsOk);
        var memory = reading.Value!;
        Assert.True(memory.TotalBytes > 0);
        Assert.InRange(memory.UsedBytes, 1UL, memory.TotalBytes);
    }
}
```

`tests/WinHud.Sources.Windows.Tests/DiskSourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class DiskSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_thirty_seconds()
    {
        var source = new DiskSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("disks", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(30), source.Interval);
    }

    [Fact]
    public async Task Lists_fixed_drives_with_sizes()
    {
        var store = new SnapshotStore();
        var source = new DiskSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Disks, out var reading));
        Assert.True(reading.IsOk);
        var disks = reading.Value!;
        Assert.NotEmpty(disks);
        Assert.All(disks, disk =>
        {
            Assert.EndsWith(":", disk.Name);
            Assert.True(disk.TotalBytes > 0);
            Assert.InRange(disk.FreeBytes, 0L, disk.TotalBytes);
        });
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj tests/WinHud.Sources.Windows.Tests WinHud.slnx
git commit -m "test(sources): add memory and disk collector tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 복원(restore)은 통과하고, 빌드 단계에서 `error CS0246`(`MemorySource`, `DiskSource`를 찾을 수 없음). 복원에서 실패하면 대상 이름(`net10.0-windows10.0.19041.0`)이나 패키지 버전의 오타다.

- [ ] **Step 3: 구현**

`src/WinHud.Sources.Windows/Memory/MemorySource.cs`
```csharp
using System.ComponentModel;
using System.Runtime.InteropServices;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>물리 메모리의 전체 크기와 사용량을 읽는다.</summary>
public sealed class MemorySource : MetricSource<MemoryUsage>
{
    public MemorySource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Memory, TimeSpan.FromSeconds(1), store, time)
    {
    }

    protected override Task<MemoryUsage> ReadAsync(CancellationToken cancellationToken)
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return Task.FromResult(new MemoryUsage(status.TotalPhysical, status.TotalPhysical - status.AvailablePhysical));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    /// <summary>Windows의 MEMORYSTATUSEX. 필드 순서와 크기를 그대로 맞춘다.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
```

`src/WinHud.Sources.Windows/Disk/DiskSource.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>고정 드라이브의 크기와 남은 공간을 읽는다. USB 메모리, 네트워크 드라이브, 준비되지 않은 드라이브는 뺀다.</summary>
public sealed class DiskSource : MetricSource<IReadOnlyList<DiskUsage>>
{
    public DiskSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Disks, TimeSpan.FromSeconds(30), store, time)
    {
    }

    protected override Task<IReadOnlyList<DiskUsage>> ReadAsync(CancellationToken cancellationToken)
    {
        var disks = new List<DiskUsage>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                {
                    disks.Add(new DiskUsage(drive.Name.TrimEnd('\\'), drive.TotalSize, drive.AvailableFreeSpace));
                }
            }
            catch (IOException)
            {
                // 읽는 사이에 빠진 드라이브는 건너뛴다.
            }
            catch (UnauthorizedAccessException)
            {
                // 접근이 막힌 드라이브는 건너뛴다.
            }
        }

        return Task.FromResult<IReadOnlyList<DiskUsage>>(disks);
    }
}
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add src/WinHud.Sources.Windows/Memory/MemorySource.cs src/WinHud.Sources.Windows/Disk/DiskSource.cs
git commit -m "feat(sources): add collector project with memory and disk"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Core.Tests` 153개, `WinHud.Experiments.Tests` 39개, `WinHud.Sources.Windows.Tests` 4개.

### Task 3: 두 번 읽어 차이를 내는 도우미와 CPU

CPU 사용률은 한 번 읽어서는 나오지 않고, 누적값을 두 번 읽은 차이로 계산한다. 이 작업에서 그 틀(`SamplePair`)과 성능 카운터 읽기(`CounterReader`)를 만들고 CPU 수집기 둘에 쓴다. GPU(Task 4)와 프로세스(Task 6)도 같은 틀을 쓴다.

**Files:**
- Modify: `src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj`
- Create: `src/WinHud.Sources.Windows/Counters/SamplePair.cs`
- Create: `src/WinHud.Sources.Windows/Counters/Percent.cs`
- Create: `src/WinHud.Sources.Windows/Counters/CounterReader.cs`
- Create: `src/WinHud.Sources.Windows/Cpu/CpuInstances.cs`
- Create: `src/WinHud.Sources.Windows/Cpu/CpuTotalSource.cs`
- Create: `src/WinHud.Sources.Windows/Cpu/CpuCoresSource.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/SamplePairTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/PercentTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/CounterReaderTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/CpuInstancesTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/CpuSourceTests.cs`

**Interfaces:**
- Consumes: Task 1의 `MetricKeys.CpuTotal`, `MetricKeys.CpuCores`. `System.Diagnostics`의 `PerformanceCounterCategory.ReadCategory()`, `InstanceData`, `CounterSample`, `CounterSample.Calculate(CounterSample, CounterSample)`
- Produces (네임스페이스 `WinHud.Sources.Windows`, 모두 `internal`이고 수집기 클래스만 `public`):
  - `static class SamplePair`: `static readonly TimeSpan MaxGap`(5초), `static readonly TimeSpan PrimeDelay`(250ms)
  - `sealed class SamplePair<T>`: 생성자 `(Func<T> read, TimeProvider time)`, `Task<(T Previous, T Current)> NextAsync(CancellationToken)`
  - `static class Percent`: `static double Clamp(double value)`
  - `static class CounterReader`: `IReadOnlyDictionary<string, CounterSample> Read(string category, string counter)`, `IReadOnlyDictionary<string, double> Rates(IReadOnlyDictionary<string, CounterSample> previous, IReadOnlyDictionary<string, CounterSample> current)`, `IReadOnlyDictionary<string, long> RawValues(IReadOnlyDictionary<string, CounterSample> samples)`
  - `static class CpuInstances`: `const string Category`, `Counter`, `Total`; `bool TryParseCore(string instance, out int group, out int index)`; `double? TotalUsage(IReadOnlyDictionary<string, double> rates)`; `IReadOnlyList<double> CoreUsages(IReadOnlyDictionary<string, double> rates)`
  - `public sealed class CpuTotalSource : MetricSource<double>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 1초
  - `public sealed class CpuCoresSource : MetricSource<IReadOnlyList<double>>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 1초

- [ ] **Step 1: 패키지를 더하고 실패하는 테스트 쓰기**

`src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj` (전체를 이 내용으로 바꾼다)
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <RootNamespace>WinHud.Sources.Windows</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="System.Diagnostics.PerformanceCounter" Version="10.0.16" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="WinHud.Sources.Windows.Tests" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../WinHud.Core/WinHud.Core.csproj" />
  </ItemGroup>
</Project>
```

`tests/WinHud.Sources.Windows.Tests/SamplePairTests.cs`
```csharp
using Microsoft.Extensions.Time.Testing;

namespace WinHud.Sources.Windows.Tests;

public class SamplePairTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
    private int _reads;

    private SamplePair<int> Pair() => new(() => ++_reads, _time);

    /// <summary>처음 읽기처럼 짧게 기다리는 호출을 끝까지 돌린다.</summary>
    private async Task<(int Previous, int Current)> PrimedAsync(SamplePair<int> pair)
    {
        var pending = pair.NextAsync(CancellationToken.None);
        _time.Advance(SamplePair.PrimeDelay);
        return await pending;
    }

    [Fact]
    public async Task First_call_reads_twice_a_short_moment_apart()
    {
        var pair = Pair();

        var pending = pair.NextAsync(CancellationToken.None);

        Assert.Equal(1, _reads);
        Assert.False(pending.IsCompleted);

        _time.Advance(SamplePair.PrimeDelay);
        var (previous, current) = await pending;

        Assert.Equal(1, previous);
        Assert.Equal(2, current);
    }

    [Fact]
    public async Task Next_call_pairs_with_the_previous_reading()
    {
        var pair = Pair();
        await PrimedAsync(pair);
        _time.Advance(TimeSpan.FromSeconds(1));

        var (previous, current) = await pair.NextAsync(CancellationToken.None);

        Assert.Equal(2, previous);
        Assert.Equal(3, current);
        Assert.Equal(3, _reads);
    }

    [Fact]
    public async Task A_pause_at_the_limit_still_uses_the_previous_reading()
    {
        var pair = Pair();
        await PrimedAsync(pair);
        _time.Advance(SamplePair.MaxGap);

        var (previous, current) = await pair.NextAsync(CancellationToken.None);

        Assert.Equal(2, previous);
        Assert.Equal(3, current);
    }

    [Fact]
    public async Task After_a_long_pause_it_reads_twice_again()
    {
        var pair = Pair();
        await PrimedAsync(pair);
        _time.Advance(SamplePair.MaxGap + TimeSpan.FromSeconds(1));

        var (previous, current) = await PrimedAsync(pair);

        Assert.Equal(3, previous);
        Assert.Equal(4, current);
    }

    [Fact]
    public async Task Cancellation_during_the_short_wait_is_reported()
    {
        var pair = Pair();
        using var cancel = new CancellationTokenSource();

        var pending = pair.NextAsync(cancel.Token);
        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }
}
```

`tests/WinHud.Sources.Windows.Tests/PercentTests.cs`
```csharp
namespace WinHud.Sources.Windows.Tests;

public class PercentTests
{
    [Theory]
    [InlineData(-5.0, 0.0)]
    [InlineData(42.5, 42.5)]
    [InlineData(130.0, 100.0)]
    [InlineData(double.NaN, 0.0)]
    [InlineData(double.PositiveInfinity, 0.0)]
    public void Clamp_keeps_values_between_zero_and_one_hundred(double value, double expected)
    {
        Assert.Equal(expected, Percent.Clamp(value));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/CounterReaderTests.cs`
```csharp
using System.Diagnostics;

namespace WinHud.Sources.Windows.Tests;

public class CounterReaderTests
{
    /// <summary>계산 없이 값 그대로 쓰는 종류의 카운터 값.</summary>
    private static CounterSample Raw(long value) =>
        new(value, 0, 0, 1000, 1, 1, PerformanceCounterType.NumberOfItems64);

    [Fact]
    public void Rates_cover_only_instances_present_in_both_readings()
    {
        var previous = new Dictionary<string, CounterSample> { ["a"] = Raw(3), ["gone"] = Raw(1) };
        var current = new Dictionary<string, CounterSample> { ["a"] = Raw(7), ["new"] = Raw(9) };

        var rates = CounterReader.Rates(previous, current);

        Assert.Single(rates);
        Assert.Equal(7.0, rates["a"]);
    }

    [Fact]
    public void Raw_values_keep_instance_names()
    {
        var samples = new Dictionary<string, CounterSample> { ["a"] = Raw(3), ["b"] = Raw(5) };

        var values = CounterReader.RawValues(samples);

        Assert.Equal(3L, values["a"]);
        Assert.Equal(5L, values["b"]);
    }

    [Fact]
    public void Reads_the_processor_category_with_a_total_and_cores()
    {
        var samples = CounterReader.Read(CpuInstances.Category, CpuInstances.Counter);

        Assert.Contains(CpuInstances.Total, samples.Keys);
        Assert.Contains(samples.Keys, name => CpuInstances.TryParseCore(name, out _, out _));
    }

    [Fact]
    public void A_missing_category_is_reported()
    {
        Assert.Throws<InvalidOperationException>(() => CounterReader.Read("WinHUD No Such Category", "Nothing"));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/CpuInstancesTests.cs`
```csharp
namespace WinHud.Sources.Windows.Tests;

public class CpuInstancesTests
{
    [Theory]
    [InlineData("0,0", true, 0, 0)]
    [InlineData("0,15", true, 0, 15)]
    [InlineData("1,3", true, 1, 3)]
    [InlineData("_Total", false, 0, 0)]
    [InlineData("0,_Total", false, 0, 0)]
    [InlineData("", false, 0, 0)]
    [InlineData(",3", false, 0, 0)]
    public void Core_instances_are_group_and_number(string instance, bool isCore, int group, int index)
    {
        var parsed = CpuInstances.TryParseCore(instance, out var actualGroup, out var actualIndex);

        Assert.Equal(isCore, parsed);
        if (isCore)
        {
            Assert.Equal(group, actualGroup);
            Assert.Equal(index, actualIndex);
        }
    }

    [Fact]
    public void Total_usage_reads_the_total_instance_and_caps_it()
    {
        var rates = new Dictionary<string, double> { ["_Total"] = 104.2, ["0,0"] = 50.0 };

        Assert.Equal(100.0, CpuInstances.TotalUsage(rates));
    }

    [Fact]
    public void Total_usage_is_missing_without_a_total_instance()
    {
        var rates = new Dictionary<string, double> { ["0,0"] = 50.0 };

        Assert.Null(CpuInstances.TotalUsage(rates));
    }

    [Fact]
    public void Core_usages_are_ordered_by_group_then_number_and_skip_totals()
    {
        var rates = new Dictionary<string, double>
        {
            ["0,10"] = 10.0,
            ["0,2"] = 2.0,
            ["1,0"] = 30.0,
            ["0,_Total"] = 99.0,
            ["_Total"] = 99.0,
            ["0,0"] = 0.5,
        };

        Assert.Equal(new[] { 0.5, 2.0, 10.0, 30.0 }, CpuInstances.CoreUsages(rates));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/CpuSourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class CpuSourceTests
{
    [Fact]
    public void Sources_are_named_after_their_keys_and_poll_every_second()
    {
        var store = new SnapshotStore();
        var total = new CpuTotalSource(store, TimeProvider.System);
        var cores = new CpuCoresSource(store, TimeProvider.System);

        Assert.Equal("cpu.total", total.Name);
        Assert.Equal("cpu.cores", cores.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), total.Interval);
        Assert.Equal(TimeSpan.FromSeconds(1), cores.Interval);
    }

    [Fact]
    public async Task Total_usage_is_a_percentage()
    {
        var store = new SnapshotStore();
        var source = new CpuTotalSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.CpuTotal, out var reading));
        Assert.True(reading.IsOk);
        Assert.InRange(reading.Value, 0.0, 100.0);
    }

    [Fact]
    public async Task Core_usages_cover_every_logical_processor()
    {
        var store = new SnapshotStore();
        var source = new CpuCoresSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.CpuCores, out var reading));
        Assert.True(reading.IsOk);
        var cores = reading.Value!;
        Assert.Equal(Environment.ProcessorCount, cores.Count);
        Assert.All(cores, core => Assert.InRange(core, 0.0, 100.0));
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj tests/WinHud.Sources.Windows.Tests
git commit -m "test(sources): add sample pair and cpu collector tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 복원은 통과하고(패키지 10.0.16을 받는다), 빌드 단계에서 `error CS0246`/`CS0103`(`SamplePair`, `Percent`, `CounterReader`, `CpuInstances`, `CpuTotalSource`, `CpuCoresSource`가 없음).

- [ ] **Step 3: 구현**

`src/WinHud.Sources.Windows/Counters/SamplePair.cs`
```csharp
namespace WinHud.Sources.Windows;

/// <summary>SamplePair가 쓰는 시간 기준.</summary>
internal static class SamplePair
{
    /// <summary>직전에 읽은 값이 이보다 오래됐으면 버리고 새로 두 번 읽는다.</summary>
    public static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(5);

    /// <summary>새로 두 번 읽을 때 그 사이에 두는 간격.</summary>
    public static readonly TimeSpan PrimeDelay = TimeSpan.FromMilliseconds(250);
}

/// <summary>
/// 두 번 읽은 차이로 계산하는 항목(CPU 사용률 등)을 위해 직전에 읽은 값을 들고 있는다.
/// 처음 읽을 때와 오래 쉬었다가 읽을 때는 짧은 간격으로 두 번 읽는다.
/// 그러지 않으면 전체 화면을 다시 열었을 때 닫혀 있던 동안의 평균이 첫 값으로 나온다.
/// </summary>
internal sealed class SamplePair<T>
{
    private readonly Func<T> _read;
    private readonly TimeProvider _time;
    private T _previous = default!;
    private long _previousStamp;
    private bool _hasPrevious;

    public SamplePair(Func<T> read, TimeProvider time)
    {
        _read = read;
        _time = time;
    }

    public async Task<(T Previous, T Current)> NextAsync(CancellationToken cancellationToken)
    {
        if (!_hasPrevious || _time.GetElapsedTime(_previousStamp) > SamplePair.MaxGap)
        {
            _hasPrevious = false;
            _previous = _read();
            await Task.Delay(SamplePair.PrimeDelay, _time, cancellationToken).ConfigureAwait(false);
        }

        var previous = _previous;
        var current = _read();
        _previous = current;
        _previousStamp = _time.GetTimestamp();
        _hasPrevious = true;
        return (previous, current);
    }
}
```

`src/WinHud.Sources.Windows/Counters/Percent.cs`
```csharp
namespace WinHud.Sources.Windows;

internal static class Percent
{
    /// <summary>0~100으로 자른다. 숫자가 아니면 0이다.</summary>
    public static double Clamp(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 100.0) : 0.0;
}
```

`src/WinHud.Sources.Windows/Counters/CounterReader.cs`
```csharp
using System.Diagnostics;

namespace WinHud.Sources.Windows;

/// <summary>
/// Windows 성능 카운터의 한 카테고리를 한 번에 읽는다.
/// 카테고리와 카운터는 영어 이름으로 찾는다. .NET이 영어 이름을 먼저 찾으므로 한글 Windows에서도 통한다.
/// </summary>
internal static class CounterReader
{
    /// <summary>카운터 하나의 값을 인스턴스 이름별로 돌려준다. 카테고리가 없으면 InvalidOperationException이 난다.</summary>
    public static IReadOnlyDictionary<string, CounterSample> Read(string category, string counter)
    {
        var data = new PerformanceCounterCategory(category).ReadCategory();
        var samples = new Dictionary<string, CounterSample>(StringComparer.OrdinalIgnoreCase);
        if (data[counter] is { } instances)
        {
            foreach (InstanceData instance in instances.Values)
            {
                samples[instance.InstanceName] = instance.Sample;
            }
        }

        return samples;
    }

    /// <summary>두 번 읽은 값으로 인스턴스별 계산값(사용률 등)을 낸다. 두 번 모두에 있는 인스턴스만 계산한다.</summary>
    public static IReadOnlyDictionary<string, double> Rates(
        IReadOnlyDictionary<string, CounterSample> previous,
        IReadOnlyDictionary<string, CounterSample> current)
    {
        var rates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, sample) in current)
        {
            if (previous.TryGetValue(name, out var before))
            {
                rates[name] = CounterSample.Calculate(before, sample);
            }
        }

        return rates;
    }

    /// <summary>인스턴스별로 읽은 값 그대로(바이트 수 등).</summary>
    public static IReadOnlyDictionary<string, long> RawValues(IReadOnlyDictionary<string, CounterSample> samples)
    {
        var values = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, sample) in samples)
        {
            values[name] = sample.RawValue;
        }

        return values;
    }
}
```

`src/WinHud.Sources.Windows/Cpu/CpuInstances.cs`
```csharp
using System.Globalization;

namespace WinHud.Sources.Windows;

/// <summary>"Processor Information" 카테고리의 인스턴스 이름을 다룬다. 전체는 "_Total", 코어는 "0,3"처럼 "그룹,번호"다.</summary>
internal static class CpuInstances
{
    public const string Category = "Processor Information";

    /// <summary>작업 관리자가 보여주는 값과 같은 카운터. 순간 가속 때 100을 넘을 수 있어서 읽은 뒤 자른다.</summary>
    public const string Counter = "% Processor Utility";

    public const string Total = "_Total";

    public static bool TryParseCore(string instance, out int group, out int index)
    {
        group = 0;
        index = 0;
        var comma = instance.IndexOf(',');
        return comma > 0
            && int.TryParse(instance.AsSpan(0, comma), NumberStyles.None, CultureInfo.InvariantCulture, out group)
            && int.TryParse(instance.AsSpan(comma + 1), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    /// <summary>전체 사용률. "_Total" 인스턴스가 없으면 null이다.</summary>
    public static double? TotalUsage(IReadOnlyDictionary<string, double> rates) =>
        rates.TryGetValue(Total, out var value) ? Percent.Clamp(value) : null;

    /// <summary>코어별 사용률을 그룹, 번호 순으로 돌려준다.</summary>
    public static IReadOnlyList<double> CoreUsages(IReadOnlyDictionary<string, double> rates)
    {
        var cores = new List<(int Group, int Index, double Value)>();
        foreach (var (instance, value) in rates)
        {
            if (TryParseCore(instance, out var group, out var index))
            {
                cores.Add((group, index, Percent.Clamp(value)));
            }
        }

        cores.Sort((a, b) => a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.Index.CompareTo(b.Index));
        return cores.Select(core => core.Value).ToList();
    }
}
```

`src/WinHud.Sources.Windows/Cpu/CpuTotalSource.cs`
```csharp
using System.Diagnostics;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>CPU 전체 사용률(%)을 읽는다.</summary>
public sealed class CpuTotalSource : MetricSource<double>
{
    private readonly SamplePair<IReadOnlyDictionary<string, CounterSample>> _samples;

    public CpuTotalSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.CpuTotal, TimeSpan.FromSeconds(1), store, time)
    {
        _samples = new SamplePair<IReadOnlyDictionary<string, CounterSample>>(
            () => CounterReader.Read(CpuInstances.Category, CpuInstances.Counter), time);
    }

    protected override async Task<double> ReadAsync(CancellationToken cancellationToken)
    {
        var (previous, current) = await _samples.NextAsync(cancellationToken).ConfigureAwait(false);
        return CpuInstances.TotalUsage(CounterReader.Rates(previous, current))
            ?? throw new InvalidOperationException("The processor counters have no total instance.");
    }
}
```

`src/WinHud.Sources.Windows/Cpu/CpuCoresSource.cs`
```csharp
using System.Diagnostics;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>논리 프로세서별 사용률(%)을 번호 순으로 읽는다.</summary>
public sealed class CpuCoresSource : MetricSource<IReadOnlyList<double>>
{
    private readonly SamplePair<IReadOnlyDictionary<string, CounterSample>> _samples;

    public CpuCoresSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.CpuCores, TimeSpan.FromSeconds(1), store, time)
    {
        _samples = new SamplePair<IReadOnlyDictionary<string, CounterSample>>(
            () => CounterReader.Read(CpuInstances.Category, CpuInstances.Counter), time);
    }

    protected override async Task<IReadOnlyList<double>> ReadAsync(CancellationToken cancellationToken)
    {
        var (previous, current) = await _samples.NextAsync(cancellationToken).ConfigureAwait(false);
        var cores = CpuInstances.CoreUsages(CounterReader.Rates(previous, current));
        if (cores.Count == 0)
        {
            throw new InvalidOperationException("The processor counters have no core instances.");
        }

        return cores;
    }
}
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add src/WinHud.Sources.Windows/Counters src/WinHud.Sources.Windows/Cpu
git commit -m "feat(sources): add cpu collectors"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Sources.Windows.Tests` 31개(4 + 27), 나머지는 그대로.

실제로 읽어 보는 테스트가 자동 빌드 기계에서만 실패하면(예: 그 기계에 `% Processor Utility` 카운터가 없음) 테스트를 고치지 말고 원인을 본다(community-skills:systematic-debugging). 카운터가 없는 것이 원인이면 사용자에게 알리고 `% Processor Time`으로 바꿀지 정한다. 작업 관리자와 값이 달라지는 결정이기 때문이다.

### Task 4: GPU

대상 PC에는 CPU 내장 그래픽과 RTX 4070 Ti가 함께 잡힌다(설계 9절). DXGI로 어댑터를 나열해 전용 메모리가 가장 큰 것을 고르고, 그 어댑터의 값만 성능 카운터에서 골라낸다. 카운터의 인스턴스 이름에 어댑터 번호(LUID)가 들어 있다.

- `GPU Engine` / `Utilization Percentage`: `pid_1124_luid_0x00000000_0x0000FB3B_phys_0_eng_0_engtype_3D`
- `GPU Adapter Memory` / `Dedicated Usage`: `luid_0x00000000_0x000074A2_phys_0`

사용률은 작업 관리자와 같은 방식으로 낸다. 엔진(`eng_N`)마다 프로세스들의 값을 더하고, 가장 바쁜 엔진의 값을 쓴다.

**Files:**
- Create: `src/WinHud.Sources.Windows/Gpu/GpuAdapter.cs`
- Create: `src/WinHud.Sources.Windows/Gpu/DxgiAdapters.cs`
- Create: `src/WinHud.Sources.Windows/Gpu/GpuCounterNames.cs`
- Create: `src/WinHud.Sources.Windows/Gpu/GpuLoad.cs`
- Create: `src/WinHud.Sources.Windows/Gpu/GpuSource.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/GpuAdapterPickerTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/GpuCounterNamesTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/GpuLoadTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/DxgiAdaptersTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/GpuSourceTests.cs`

**Interfaces:**
- Consumes: Task 1의 `MetricKeys.Gpu`, `GpuUsage`. Task 3의 `SamplePair<T>`, `CounterReader.Read/Rates/RawValues`, `Percent.Clamp`
- Produces (네임스페이스 `WinHud.Sources.Windows`):
  - `internal sealed record GpuAdapter(string Name, long Luid, ulong DedicatedBytes, bool IsSoftware)`
  - `internal static class GpuAdapterPicker`: `GpuAdapter? Pick(IEnumerable<GpuAdapter> adapters)`
  - `internal static class DxgiAdapters`: `IReadOnlyList<GpuAdapter> List()`
  - `internal static class GpuCounterNames`: `const string EngineCategory`, `UtilizationCounter`, `MemoryCategory`, `DedicatedCounter`; `bool TryParseLuid(string instance, out long luid)`; `bool TryParseEngine(string instance, out long luid, out int engine)`
  - `internal static class GpuLoad`: `bool HasEngines(IEnumerable<string> instances, long luid)`, `double Busiest(IReadOnlyDictionary<string, double> rates, long luid)`, `ulong DedicatedBytes(IReadOnlyDictionary<string, long> rawValues, long luid)`
  - `public sealed class GpuSource : MetricSource<GpuUsage>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 1초. 하드웨어 그래픽카드가 없으면 `NotSupportedException`

- [ ] **Step 1: 실패하는 테스트 쓰기**

`tests/WinHud.Sources.Windows.Tests/GpuAdapterPickerTests.cs`
```csharp
namespace WinHud.Sources.Windows.Tests;

public class GpuAdapterPickerTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    [Fact]
    public void Discrete_card_wins_over_integrated_graphics()
    {
        var adapters = new[]
        {
            new GpuAdapter("AMD Radeon(TM) Graphics", 1, GiB / 2, false),
            new GpuAdapter("NVIDIA GeForce RTX 4070 Ti", 2, 12 * GiB, false),
            new GpuAdapter("Microsoft Basic Render Driver", 3, 0, true),
        };

        Assert.Equal("NVIDIA GeForce RTX 4070 Ti", GpuAdapterPicker.Pick(adapters)?.Name);
    }

    [Fact]
    public void Software_adapters_are_ignored()
    {
        var adapters = new[] { new GpuAdapter("Microsoft Basic Render Driver", 3, 16 * GiB, true) };

        Assert.Null(GpuAdapterPicker.Pick(adapters));
    }

    [Fact]
    public void First_adapter_wins_a_tie()
    {
        var adapters = new[]
        {
            new GpuAdapter("First", 1, 8 * GiB, false),
            new GpuAdapter("Second", 2, 8 * GiB, false),
        };

        Assert.Equal("First", GpuAdapterPicker.Pick(adapters)?.Name);
    }
}
```

`tests/WinHud.Sources.Windows.Tests/GpuCounterNamesTests.cs`
```csharp
namespace WinHud.Sources.Windows.Tests;

public class GpuCounterNamesTests
{
    [Fact]
    public void Engine_instance_gives_adapter_and_engine_number()
    {
        var parsed = GpuCounterNames.TryParseEngine(
            "pid_1124_luid_0x00000000_0x0000FB3B_phys_0_eng_3_engtype_VideoDecode", out var luid, out var engine);

        Assert.True(parsed);
        Assert.Equal(0xFB3BL, luid);
        Assert.Equal(3, engine);
    }

    [Fact]
    public void High_part_of_the_adapter_id_is_kept()
    {
        var parsed = GpuCounterNames.TryParseEngine(
            "pid_1_luid_0x00000001_0x00000002_phys_0_eng_0_engtype_3D", out var luid, out var engine);

        Assert.True(parsed);
        Assert.Equal(0x1_0000_0002L, luid);
        Assert.Equal(0, engine);
    }

    [Fact]
    public void Adapter_memory_instance_gives_the_adapter_but_no_engine()
    {
        const string instance = "luid_0x00000000_0x000074A2_phys_0";

        Assert.True(GpuCounterNames.TryParseLuid(instance, out var luid));
        Assert.Equal(0x74A2L, luid);
        Assert.False(GpuCounterNames.TryParseEngine(instance, out _, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("_Total")]
    [InlineData("pid_1_phys_0_eng_0")]
    [InlineData("luid_0xZZ_0x00000001_phys_0")]
    [InlineData("luid_0x00000000")]
    public void Names_without_a_readable_adapter_id_are_rejected(string instance)
    {
        Assert.False(GpuCounterNames.TryParseLuid(instance, out _));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/GpuLoadTests.cs`
```csharp
namespace WinHud.Sources.Windows.Tests;

public class GpuLoadTests
{
    private const long CardA = 0x0000FB3B;
    private const long CardB = 0x000074A2;
    private const long GiB = 1024L * 1024 * 1024;

    private static string Adapter(long luid) => $"luid_0x{luid >> 32:X8}_0x{luid & 0xFFFFFFFF:X8}_phys_0";

    private static string Engine(int pid, long luid, int engine, string type = "3D") =>
        $"pid_{pid}_{Adapter(luid)}_eng_{engine}_engtype_{type}";

    [Fact]
    public void Usage_is_the_busiest_engine_after_adding_up_processes()
    {
        var rates = new Dictionary<string, double>
        {
            [Engine(100, CardA, 0)] = 30.0,
            [Engine(200, CardA, 0)] = 25.0,
            [Engine(100, CardA, 1, "VideoDecode")] = 40.0,
            [Engine(300, CardB, 0)] = 90.0,
        };

        Assert.Equal(55.0, GpuLoad.Busiest(rates, CardA), 6);
    }

    [Fact]
    public void Usage_is_capped_at_one_hundred()
    {
        var rates = new Dictionary<string, double>
        {
            [Engine(100, CardA, 0)] = 70.0,
            [Engine(200, CardA, 0)] = 60.0,
        };

        Assert.Equal(100.0, GpuLoad.Busiest(rates, CardA));
    }

    [Fact]
    public void Usage_is_zero_without_engines_for_the_adapter()
    {
        var rates = new Dictionary<string, double> { [Engine(300, CardB, 0)] = 90.0 };

        Assert.Equal(0.0, GpuLoad.Busiest(rates, CardA));
        Assert.False(GpuLoad.HasEngines(rates.Keys, CardA));
    }

    [Fact]
    public void Has_engines_is_true_when_the_adapter_appears()
    {
        var instances = new[] { Engine(300, CardB, 0), Engine(100, CardA, 2) };

        Assert.True(GpuLoad.HasEngines(instances, CardA));
    }

    [Fact]
    public void Dedicated_memory_adds_up_the_instances_of_the_adapter()
    {
        var rawValues = new Dictionary<string, long>
        {
            [Adapter(CardA)] = 3 * GiB,
            [Adapter(CardB)] = 1 * GiB,
            ["_Total"] = 4 * GiB,
        };

        Assert.Equal((ulong)(3 * GiB), GpuLoad.DedicatedBytes(rawValues, CardA));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/DxgiAdaptersTests.cs`
```csharp
namespace WinHud.Sources.Windows.Tests;

public class DxgiAdaptersTests
{
    /// <summary>자동 빌드 기계에도 소프트웨어 어댑터(Microsoft Basic Render Driver)는 있다.</summary>
    [Fact]
    public void Lists_the_adapters_windows_knows()
    {
        var adapters = DxgiAdapters.List();

        Assert.NotEmpty(adapters);
        Assert.All(adapters, adapter => Assert.False(string.IsNullOrWhiteSpace(adapter.Name)));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/GpuSourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class GpuSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_second()
    {
        var source = new GpuSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("gpu", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    /// <summary>그래픽카드가 있는 PC에서는 값을 읽고, 없는 자동 빌드 기계에서는 지원하지 않는다고 알린다.</summary>
    [Fact]
    public async Task Reads_the_card_or_reports_that_there_is_none()
    {
        var store = new SnapshotStore();
        var source = new GpuSource(store, TimeProvider.System);

        var error = await Record.ExceptionAsync(() => source.PollAsync(CancellationToken.None));

        if (error is null)
        {
            Assert.True(store.TryGetLatest(MetricKeys.Gpu, out var reading));
            var gpu = reading.Value!;
            Assert.False(string.IsNullOrWhiteSpace(gpu.Name));
            Assert.InRange(gpu.UsagePercent, 0.0, 100.0);
            Assert.True(gpu.VramTotalBytes > 0);
        }
        else
        {
            Assert.IsType<NotSupportedException>(error);
        }
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add tests/WinHud.Sources.Windows.Tests
git commit -m "test(sources): add gpu collector tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 빌드 단계에서 `error CS0246`/`CS0103`(`GpuAdapter`, `GpuAdapterPicker`, `GpuCounterNames`, `GpuLoad`, `DxgiAdapters`, `GpuSource`가 없음).

- [ ] **Step 3: 구현**

`src/WinHud.Sources.Windows/Gpu/GpuAdapter.cs`
```csharp
namespace WinHud.Sources.Windows;

/// <summary>그래픽 어댑터 하나. Luid는 성능 카운터의 인스턴스 이름에 나오는 어댑터 번호다.</summary>
internal sealed record GpuAdapter(string Name, long Luid, ulong DedicatedBytes, bool IsSoftware);

internal static class GpuAdapterPicker
{
    /// <summary>
    /// 소프트웨어 어댑터를 빼고 전용 메모리가 가장 큰 어댑터를 고른다.
    /// 내장 그래픽과 외장 그래픽카드가 함께 있으면 외장이 골라진다. 크기가 같으면 먼저 나온 것을 쓴다.
    /// </summary>
    public static GpuAdapter? Pick(IEnumerable<GpuAdapter> adapters) =>
        adapters
            .Where(adapter => !adapter.IsSoftware)
            .OrderByDescending(adapter => adapter.DedicatedBytes)
            .FirstOrDefault();
}
```

`src/WinHud.Sources.Windows/Gpu/DxgiAdapters.cs`
```csharp
using System.Runtime.InteropServices;

namespace WinHud.Sources.Windows;

/// <summary>DXGI로 그래픽 어댑터를 나열해 이름, 전용 메모리 크기, 어댑터 번호(LUID)를 얻는다.</summary>
internal static class DxgiAdapters
{
    /// <summary>DXGI_ERROR_NOT_FOUND. 어댑터가 더 없다는 뜻이다.</summary>
    private const int NotFound = unchecked((int)0x887A0002);

    /// <summary>DXGI_ADAPTER_FLAG_SOFTWARE.</summary>
    private const uint SoftwareFlag = 2;

    /// <summary>Microsoft가 만든 어댑터(Basic Render Driver, 가상 머신과 원격 데스크톱의 어댑터)는 그래픽카드가 아니다.</summary>
    private const uint MicrosoftVendor = 0x1414;

    public static IReadOnlyList<GpuAdapter> List()
    {
        var factoryId = typeof(IDxgiFactory1).GUID;
        Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref factoryId, out var factory));
        try
        {
            var adapters = new List<GpuAdapter>();
            for (uint index = 0; ; index++)
            {
                var result = factory.EnumAdapters1(index, out var adapter);
                if (result == NotFound)
                {
                    break;
                }

                Marshal.ThrowExceptionForHR(result);
                try
                {
                    Marshal.ThrowExceptionForHR(adapter.GetDesc1(out var description));
                    adapters.Add(new GpuAdapter(
                        description.Description,
                        ((long)description.LuidHigh << 32) | description.LuidLow,
                        (ulong)description.DedicatedVideoMemory,
                        (description.Flags & SoftwareFlag) != 0 || description.VendorId == MicrosoftVendor));
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter);
                }
            }

            return adapters;
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IDxgiFactory1 factory);
}

/// <summary>
/// IDXGIFactory1. COM 인터페이스는 메서드 순서로 불리므로, 부르지 않는 앞쪽 메서드도 자리를 채워 둔다.
/// 순서: IDXGIObject 4개, IDXGIFactory 5개, 그 다음이 EnumAdapters1이다.
/// </summary>
[ComImport]
[Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDxgiFactory1
{
    void SetPrivateData();

    void SetPrivateDataInterface();

    void GetPrivateData();

    void GetParent();

    void EnumAdapters();

    void MakeWindowAssociation();

    void GetWindowAssociation();

    void CreateSwapChain();

    void CreateSoftwareAdapter();

    [PreserveSig]
    int EnumAdapters1(uint index, [MarshalAs(UnmanagedType.Interface)] out IDxgiAdapter1 adapter);
}

/// <summary>IDXGIAdapter1. 순서: IDXGIObject 4개, IDXGIAdapter 3개, 그 다음이 GetDesc1이다.</summary>
[ComImport]
[Guid("29038f61-3839-4626-91fd-086879011a05")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDxgiAdapter1
{
    void SetPrivateData();

    void SetPrivateDataInterface();

    void GetPrivateData();

    void GetParent();

    void EnumOutputs();

    void GetDesc();

    void CheckInterfaceSupport();

    [PreserveSig]
    int GetDesc1(out DxgiAdapterDescription description);
}

/// <summary>DXGI_ADAPTER_DESC1. 필드 순서와 크기를 그대로 맞춘다.</summary>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DxgiAdapterDescription
{
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string Description;

    public uint VendorId;
    public uint DeviceId;
    public uint SubSystemId;
    public uint Revision;
    public nuint DedicatedVideoMemory;
    public nuint DedicatedSystemMemory;
    public nuint SharedSystemMemory;
    public uint LuidLow;
    public uint LuidHigh;
    public uint Flags;
}
```

`src/WinHud.Sources.Windows/Gpu/GpuCounterNames.cs`
```csharp
using System.Globalization;

namespace WinHud.Sources.Windows;

/// <summary>
/// GPU 성능 카운터의 이름과 인스턴스 이름 해석.
/// GPU Engine: pid_1124_luid_0x00000000_0x0000FB3B_phys_0_eng_0_engtype_3D
/// GPU Adapter Memory: luid_0x00000000_0x000074A2_phys_0
/// </summary>
internal static class GpuCounterNames
{
    public const string EngineCategory = "GPU Engine";
    public const string UtilizationCounter = "Utilization Percentage";
    public const string MemoryCategory = "GPU Adapter Memory";
    public const string DedicatedCounter = "Dedicated Usage";

    private const string LuidMarker = "luid_0x";
    private const string LowMarker = "_0x";
    private const string EngineMarker = "_eng_";

    /// <summary>인스턴스 이름에서 어댑터 번호를 꺼낸다. 16진수 두 토막(위 32비트, 아래 32비트)으로 적혀 있다.</summary>
    public static bool TryParseLuid(string instance, out long luid)
    {
        luid = 0;
        var text = instance.AsSpan();
        var start = text.IndexOf(LuidMarker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return false;
        }

        var rest = text[(start + LuidMarker.Length)..];
        var split = rest.IndexOf(LowMarker, StringComparison.OrdinalIgnoreCase);
        if (split <= 0)
        {
            return false;
        }

        var lowText = UpToUnderscore(rest[(split + LowMarker.Length)..]);
        if (!uint.TryParse(rest[..split], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var high)
            || !uint.TryParse(lowText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var low))
        {
            return false;
        }

        luid = ((long)high << 32) | low;
        return true;
    }

    /// <summary>GPU Engine 인스턴스 이름에서 어댑터 번호와 엔진 번호를 꺼낸다.</summary>
    public static bool TryParseEngine(string instance, out long luid, out int engine)
    {
        engine = 0;
        if (!TryParseLuid(instance, out luid))
        {
            return false;
        }

        var text = instance.AsSpan();
        var start = text.IndexOf(EngineMarker, StringComparison.OrdinalIgnoreCase);
        return start >= 0
            && int.TryParse(UpToUnderscore(text[(start + EngineMarker.Length)..]), NumberStyles.None, CultureInfo.InvariantCulture, out engine);
    }

    private static ReadOnlySpan<char> UpToUnderscore(ReadOnlySpan<char> text)
    {
        var end = text.IndexOf('_');
        return end < 0 ? text : text[..end];
    }
}
```

`src/WinHud.Sources.Windows/Gpu/GpuLoad.cs`
```csharp
namespace WinHud.Sources.Windows;

/// <summary>GPU 성능 카운터의 값에서 어댑터 하나의 사용률과 메모리 사용량을 낸다.</summary>
internal static class GpuLoad
{
    /// <summary>그 어댑터의 엔진 인스턴스가 하나라도 있는지. 드라이버가 다시 뜨면 어댑터 번호가 바뀌어 없어진다.</summary>
    public static bool HasEngines(IEnumerable<string> instances, long luid)
    {
        foreach (var instance in instances)
        {
            if (GpuCounterNames.TryParseEngine(instance, out var owner, out _) && owner == luid)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>어댑터의 사용률(%). 엔진마다 프로세스들의 값을 더하고 가장 바쁜 엔진의 값을 쓴다. 작업 관리자가 쓰는 방식이다.</summary>
    public static double Busiest(IReadOnlyDictionary<string, double> rates, long luid)
    {
        var perEngine = new Dictionary<int, double>();
        foreach (var (instance, rate) in rates)
        {
            if (double.IsFinite(rate)
                && GpuCounterNames.TryParseEngine(instance, out var owner, out var engine)
                && owner == luid)
            {
                perEngine[engine] = perEngine.GetValueOrDefault(engine) + rate;
            }
        }

        return perEngine.Count == 0 ? 0.0 : Percent.Clamp(perEngine.Values.Max());
    }

    /// <summary>어댑터가 쓰고 있는 전용 메모리(바이트).</summary>
    public static ulong DedicatedBytes(IReadOnlyDictionary<string, long> rawValues, long luid)
    {
        long total = 0;
        foreach (var (instance, value) in rawValues)
        {
            if (value > 0 && GpuCounterNames.TryParseLuid(instance, out var owner) && owner == luid)
            {
                total += value;
            }
        }

        return (ulong)total;
    }
}
```

`src/WinHud.Sources.Windows/Gpu/GpuSource.cs`
```csharp
using System.Diagnostics;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>그래픽카드의 사용률과 전용 메모리를 읽는다. 어댑터가 여럿이면 GpuAdapterPicker가 고른 하나만 읽는다.</summary>
public sealed class GpuSource : MetricSource<GpuUsage>
{
    private readonly SamplePair<IReadOnlyDictionary<string, CounterSample>> _engines;
    private GpuAdapter? _adapter;

    public GpuSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Gpu, TimeSpan.FromSeconds(1), store, time)
    {
        _engines = new SamplePair<IReadOnlyDictionary<string, CounterSample>>(
            () => CounterReader.Read(GpuCounterNames.EngineCategory, GpuCounterNames.UtilizationCounter), time);
    }

    protected override async Task<GpuUsage> ReadAsync(CancellationToken cancellationToken)
    {
        var adapter = _adapter ??= GpuAdapterPicker.Pick(DxgiAdapters.List())
            ?? throw new NotSupportedException("No hardware graphics adapter was found.");

        var (previous, current) = await _engines.NextAsync(cancellationToken).ConfigureAwait(false);
        if (!GpuLoad.HasEngines(current.Keys, adapter.Luid))
        {
            // 드라이버가 다시 떠서 어댑터 번호가 바뀐 경우다. 다음 번에 어댑터를 다시 찾는다.
            _adapter = null;
            throw new InvalidOperationException("The graphics adapter has no engine counters.");
        }

        var usage = GpuLoad.Busiest(CounterReader.Rates(previous, current), adapter.Luid);
        var memory = CounterReader.RawValues(
            CounterReader.Read(GpuCounterNames.MemoryCategory, GpuCounterNames.DedicatedCounter));
        return new GpuUsage(adapter.Name, usage, GpuLoad.DedicatedBytes(memory, adapter.Luid), adapter.DedicatedBytes);
    }
}
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add src/WinHud.Sources.Windows/Gpu
git commit -m "feat(sources): add gpu collector"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Sources.Windows.Tests` 50개(31 + 19).

`Lists_the_adapters_windows_knows`가 예외로 실패하면 `DxgiAdapters.cs`의 메서드 자리 수나 구조체 필드 순서가 틀린 것이다. 주석에 적은 개수(4 + 5, 4 + 3)와 `DXGI_ADAPTER_DESC1`의 정의를 다시 맞춰 본다.

### Task 5: 네트워크와 핑

네트워크 항목은 인터넷으로 나가는 인터페이스 하나의 상태다. 켜져 있고 게이트웨이와 IPv4 주소가 있는 첫 인터페이스를 고른다. 가상 스위치나 가상 머신용 어댑터는 게이트웨이가 없어서 걸러진다. 고른 인터페이스는 들고 있다가 Windows가 네트워크 변경을 알려 오면 다시 고른다. 속도는 누적 바이트 수를 두 번 읽은 차이다.

핑은 설정의 `ping.host`로 내용 없는(0바이트) ICMP 요청을 보낸다(설계 6절).

**Files:**
- Create: `src/WinHud.Sources.Windows/Network/NetworkPicker.cs`
- Create: `src/WinHud.Sources.Windows/Network/ByteRate.cs`
- Create: `src/WinHud.Sources.Windows/Network/NetworkSource.cs`
- Create: `src/WinHud.Sources.Windows/Network/PingSource.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/NetworkPickerTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/ByteRateTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/NetworkSourceTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/PingSourceTests.cs`

**Interfaces:**
- Consumes: Task 1의 `MetricKeys.Network`, `MetricKeys.Ping`, `NetworkState`. Task 3의 `SamplePair.MaxGap`
- Produces (네임스페이스 `WinHud.Sources.Windows`):
  - `internal sealed record InterfaceInfo(string Id, string Name, bool IsUp, bool IsVirtual, bool HasGateway, string Address)`
  - `internal static class NetworkPicker`: `InterfaceInfo? Pick(IEnumerable<InterfaceInfo> interfaces)`
  - `internal sealed class ByteRate`: 생성자 `(TimeProvider time)`, `(double Down, double Up) Next(string interfaceId, long received, long sent)`
  - `public sealed class NetworkSource : MetricSource<NetworkState>, IDisposable` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 1초. 연결이 없으면 예외가 아니라 `NetworkState.Disconnected`를 준다
  - `public sealed class PingSource : MetricSource<double>, IDisposable` 생성자 `(string host, SnapshotStore store, TimeProvider time)`, 주기 5초, 값은 ms. 응답이 없으면 예외를 던진다

- [ ] **Step 1: 실패하는 테스트 쓰기**

`tests/WinHud.Sources.Windows.Tests/NetworkPickerTests.cs`
```csharp
namespace WinHud.Sources.Windows.Tests;

public class NetworkPickerTests
{
    private static readonly InterfaceInfo Loopback = new("lo", "Loopback", true, true, false, "127.0.0.1");
    private static readonly InterfaceInfo VirtualSwitch = new("vs", "vEthernet (Default Switch)", true, false, false, "172.20.0.1");
    private static readonly InterfaceInfo Ethernet = new("eth", "이더넷", true, false, true, "192.168.0.10");

    [Fact]
    public void Picks_the_connected_interface_with_a_gateway()
    {
        var picked = NetworkPicker.Pick(new[] { Loopback, VirtualSwitch, Ethernet });

        Assert.Equal("eth", picked?.Id);
    }

    [Fact]
    public void Nothing_is_picked_when_no_interface_has_a_gateway()
    {
        Assert.Null(NetworkPicker.Pick(new[] { Loopback, VirtualSwitch }));
    }

    [Fact]
    public void An_interface_that_is_down_is_skipped()
    {
        var unplugged = Ethernet with { IsUp = false };

        Assert.Null(NetworkPicker.Pick(new[] { unplugged }));
    }

    [Fact]
    public void An_interface_without_an_ipv4_address_is_skipped()
    {
        var noAddress = Ethernet with { Address = "" };

        Assert.Null(NetworkPicker.Pick(new[] { noAddress }));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/ByteRateTests.cs`
```csharp
using Microsoft.Extensions.Time.Testing;

namespace WinHud.Sources.Windows.Tests;

public class ByteRateTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void First_reading_has_no_speed()
    {
        var rate = new ByteRate(_time);

        Assert.Equal((0.0, 0.0), rate.Next("eth", 1000, 500));
    }

    [Fact]
    public void Speed_is_bytes_over_elapsed_seconds()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 1000, 500);
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal((2000.0, 500.0), rate.Next("eth", 5000, 1500));
    }

    [Fact]
    public void A_different_interface_starts_over()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 1000, 500);
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal((0.0, 0.0), rate.Next("wifi", 9000, 9000));

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal((100.0, 50.0), rate.Next("wifi", 9100, 9050));
    }

    [Fact]
    public void A_counter_that_went_backwards_starts_over()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 5000, 5000);
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal((0.0, 0.0), rate.Next("eth", 100, 6000));
    }

    [Fact]
    public void A_long_pause_starts_over()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 1000, 500);
        _time.Advance(SamplePair.MaxGap + TimeSpan.FromSeconds(1));

        Assert.Equal((0.0, 0.0), rate.Next("eth", 900000, 900000));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/NetworkSourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class NetworkSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_second()
    {
        using var source = new NetworkSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("network", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    [Fact]
    public async Task Reports_a_state_with_plausible_values()
    {
        var store = new SnapshotStore();
        using var source = new NetworkSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);
        await Task.Delay(300);
        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Network, out var reading));
        Assert.True(reading.IsOk);
        var network = reading.Value!;
        Assert.True(network.DownBytesPerSecond >= 0);
        Assert.True(network.UpBytesPerSecond >= 0);
        Assert.Equal(network.IsConnected, network.Address.Length > 0);
        Assert.Equal(network.IsConnected, network.InterfaceName.Length > 0);
    }
}
```

`tests/WinHud.Sources.Windows.Tests/PingSourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class PingSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_five_seconds()
    {
        using var source = new PingSource("127.0.0.1", new SnapshotStore(), TimeProvider.System);

        Assert.Equal("ping", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(5), source.Interval);
    }

    [Fact]
    public async Task This_machine_answers()
    {
        var store = new SnapshotStore();
        using var source = new PingSource("127.0.0.1", store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Ping, out var reading));
        Assert.True(reading.IsOk);
        Assert.True(reading.Value >= 0);
    }

    /// <summary>192.0.2.1은 문서 예시용으로 비워 둔 주소라 응답하는 곳이 없다.</summary>
    [Fact]
    public async Task An_address_that_does_not_answer_is_a_failure()
    {
        var store = new SnapshotStore();
        using var source = new PingSource("192.0.2.1", store, TimeProvider.System);

        var error = await Record.ExceptionAsync(() => source.PollAsync(CancellationToken.None));

        Assert.NotNull(error);
        Assert.False(store.TryGetLatest(MetricKeys.Ping, out _));
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add tests/WinHud.Sources.Windows.Tests
git commit -m "test(sources): add network and ping collector tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 빌드 단계에서 `error CS0246`/`CS0103`(`InterfaceInfo`, `NetworkPicker`, `ByteRate`, `NetworkSource`, `PingSource`가 없음).

- [ ] **Step 3: 구현**

`src/WinHud.Sources.Windows/Network/NetworkPicker.cs`
```csharp
namespace WinHud.Sources.Windows;

/// <summary>네트워크 인터페이스 하나에서 고르는 데 필요한 것만 뽑은 것. IsVirtual은 루프백이나 터널이라는 뜻이다.</summary>
internal sealed record InterfaceInfo(string Id, string Name, bool IsUp, bool IsVirtual, bool HasGateway, string Address);

internal static class NetworkPicker
{
    /// <summary>
    /// 인터넷으로 나가는 인터페이스를 고른다. 켜져 있고, 루프백이나 터널이 아니고, 게이트웨이와 IPv4 주소가 있는 첫 번째 것이다.
    /// 가상 스위치나 가상 머신용 어댑터는 게이트웨이가 없어서 걸러진다.
    /// </summary>
    public static InterfaceInfo? Pick(IEnumerable<InterfaceInfo> interfaces) =>
        interfaces.FirstOrDefault(candidate =>
            candidate.IsUp && !candidate.IsVirtual && candidate.HasGateway && candidate.Address.Length > 0);
}
```

`src/WinHud.Sources.Windows/Network/ByteRate.cs`
```csharp
namespace WinHud.Sources.Windows;

/// <summary>
/// 누적 바이트 수를 초당 속도로 바꾼다.
/// 처음 읽을 때, 인터페이스가 바뀌었을 때, 누적값이 줄었을 때, 오래 쉬었을 때는 비교할 값이 없으므로 0을 준다.
/// </summary>
internal sealed class ByteRate
{
    private readonly TimeProvider _time;
    private string? _interfaceId;
    private long _received;
    private long _sent;
    private long _stamp;

    public ByteRate(TimeProvider time) => _time = time;

    public (double Down, double Up) Next(string interfaceId, long received, long sent)
    {
        var now = _time.GetTimestamp();
        var elapsed = _time.GetElapsedTime(_stamp, now);
        var comparable = _interfaceId == interfaceId
            && elapsed > TimeSpan.Zero
            && elapsed <= SamplePair.MaxGap
            && received >= _received
            && sent >= _sent;
        var result = comparable
            ? ((received - _received) / elapsed.TotalSeconds, (sent - _sent) / elapsed.TotalSeconds)
            : (0.0, 0.0);

        _interfaceId = interfaceId;
        _received = received;
        _sent = sent;
        _stamp = now;
        return result;
    }
}
```

`src/WinHud.Sources.Windows/Network/NetworkSource.cs`
```csharp
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>인터넷으로 나가는 네트워크 인터페이스의 상태, IPv4 주소, 속도를 읽는다.</summary>
public sealed class NetworkSource : MetricSource<NetworkState>, IDisposable
{
    private readonly ByteRate _rate;
    private volatile bool _stale = true;
    private NetworkInterface? _interface;
    private InterfaceInfo? _info;

    public NetworkSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Network, TimeSpan.FromSeconds(1), store, time)
    {
        _rate = new ByteRate(time);
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
    }

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
    }

    protected override Task<NetworkState> ReadAsync(CancellationToken cancellationToken)
    {
        if (_stale)
        {
            // 고르는 도중에 또 바뀌면 다음 번에 다시 고르도록 먼저 내려 둔다.
            _stale = false;
            Select();
        }

        if (_interface is null || _info is null)
        {
            return Task.FromResult(NetworkState.Disconnected);
        }

        try
        {
            var statistics = _interface.GetIPStatistics();
            var (down, up) = _rate.Next(_info.Id, statistics.BytesReceived, statistics.BytesSent);
            return Task.FromResult(new NetworkState(true, _info.Name, _info.Address, down, up));
        }
        catch (NetworkInformationException)
        {
            // 인터페이스가 사라졌다. 다음 번에 다시 고른다.
            _stale = true;
            throw;
        }
    }

    internal static InterfaceInfo Describe(NetworkInterface candidate)
    {
        var properties = candidate.GetIPProperties();
        var address = properties.UnicastAddresses
            .Select(unicast => unicast.Address)
            .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork);
        var hasGateway = properties.GatewayAddresses
            .Any(gateway => !gateway.Address.Equals(IPAddress.Any) && !gateway.Address.Equals(IPAddress.IPv6Any));
        return new InterfaceInfo(
            candidate.Id,
            candidate.Name,
            candidate.OperationalStatus == OperationalStatus.Up,
            candidate.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel,
            hasGateway,
            address?.ToString() ?? "");
    }

    private void OnNetworkChanged(object? sender, EventArgs e) => _stale = true;

    private void Select()
    {
        _interface = null;
        _info = null;
        var byId = new Dictionary<string, NetworkInterface>();
        var infos = new List<InterfaceInfo>();
        foreach (var candidate in NetworkInterface.GetAllNetworkInterfaces())
        {
            var info = Describe(candidate);
            byId[info.Id] = candidate;
            infos.Add(info);
        }

        if (NetworkPicker.Pick(infos) is { } picked)
        {
            _info = picked;
            _interface = byId[picked.Id];
        }
    }
}
```

`src/WinHud.Sources.Windows/Network/PingSource.cs`
```csharp
using System.Net.NetworkInformation;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>설정한 주소로 내용 없는 핑을 보내 응답 시간(ms)을 잰다.</summary>
public sealed class PingSource : MetricSource<double>, IDisposable
{
    /// <summary>이 시간 안에 응답이 없으면 실패로 본다.</summary>
    public static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(2);

    private readonly Ping _ping = new();
    private readonly string _host;

    public PingSource(string host, SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Ping, TimeSpan.FromSeconds(5), store, time)
    {
        _host = host;
    }

    public void Dispose() => _ping.Dispose();

    protected override async Task<double> ReadAsync(CancellationToken cancellationToken)
    {
        var reply = await _ping.SendPingAsync(_host, ReplyTimeout, Array.Empty<byte>(), null, cancellationToken).ConfigureAwait(false);
        if (reply.Status != IPStatus.Success)
        {
            throw new IOException($"The ping was not answered: {reply.Status}.");
        }

        return reply.RoundtripTime;
    }
}
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add src/WinHud.Sources.Windows/Network
git commit -m "feat(sources): add network and ping collectors"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Sources.Windows.Tests` 64개(50 + 14).

### Task 6: 프로세스 상위 5개

프로세스마다 누적 CPU 시간을 두 번 읽어 그 차이로 사용률을 낸다. 모든 코어를 합친 전체를 100으로 본다(작업 관리자의 "프로세스" 탭과 같은 기준). 접근이 거부되는 프로세스는 건너뛴다(설계 5절). 프로세스 이름은 개인정보이므로 예외 메시지나 테스트 출력에 넣지 않는다.

**Files:**
- Create: `src/WinHud.Sources.Windows/Processes/ProcessCpu.cs`
- Create: `src/WinHud.Sources.Windows/Processes/ProcessSource.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/ProcessCpuTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/ProcessSourceTests.cs`

**Interfaces:**
- Consumes: Task 1의 `MetricKeys.Processes`, `ProcessUsage`. Task 3의 `SamplePair<T>`, `Percent.Clamp`
- Produces (네임스페이스 `WinHud.Sources.Windows`):
  - `internal readonly record struct ProcessSample(int Id, string Name, TimeSpan CpuTime)`
  - `internal sealed record ProcessSnapshot(long Stamp, IReadOnlyList<ProcessSample> Items)`
  - `internal static class ProcessCpu`: `const int TopCount = 5`; `IReadOnlyList<ProcessUsage> Top(IReadOnlyList<ProcessSample> previous, IReadOnlyList<ProcessSample> current, TimeSpan elapsed, int processorCount)`
  - `public sealed class ProcessSource : MetricSource<IReadOnlyList<ProcessUsage>>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 2초; `internal static ProcessSnapshot Capture(TimeProvider time)`

- [ ] **Step 1: 실패하는 테스트 쓰기**

`tests/WinHud.Sources.Windows.Tests/ProcessCpuTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class ProcessCpuTests
{
    private static readonly TimeSpan TwoSeconds = TimeSpan.FromSeconds(2);

    private static ProcessSample Sample(int id, string name, double cpuSeconds) =>
        new(id, name, TimeSpan.FromSeconds(cpuSeconds));

    [Fact]
    public void Usage_is_cpu_time_over_elapsed_time_and_processor_count()
    {
        var top = ProcessCpu.Top(new[] { Sample(1, "a", 10) }, new[] { Sample(1, "a", 12) }, TwoSeconds, 4);

        Assert.Equal(new ProcessUsage(1, "a", 25.0), Assert.Single(top));
    }

    [Fact]
    public void Only_the_five_busiest_are_kept_busiest_first()
    {
        var previous = Enumerable.Range(1, 7).Select(id => Sample(id, "p" + id, 0)).ToArray();
        var current = Enumerable.Range(1, 7).Select(id => Sample(id, "p" + id, id * 0.1)).ToArray();

        var top = ProcessCpu.Top(previous, current, TwoSeconds, 1);

        Assert.Equal(new[] { 7, 6, 5, 4, 3 }, top.Select(usage => usage.Id));
    }

    [Fact]
    public void A_process_that_was_not_there_before_is_left_out()
    {
        var top = ProcessCpu.Top(
            new[] { Sample(1, "old", 10) },
            new[] { Sample(1, "old", 11), Sample(2, "new", 5) },
            TwoSeconds,
            4);

        Assert.Equal(1, Assert.Single(top).Id);
    }

    [Fact]
    public void A_reused_process_id_is_left_out()
    {
        var top = ProcessCpu.Top(new[] { Sample(1, "old", 50) }, new[] { Sample(1, "new", 0.5) }, TwoSeconds, 4);

        Assert.Empty(top);
    }

    [Fact]
    public void Ties_are_ordered_by_name_then_id()
    {
        var samples = new[] { Sample(1, "b", 3), Sample(3, "a", 3), Sample(2, "a", 3) };

        var top = ProcessCpu.Top(samples, samples, TwoSeconds, 4);

        Assert.Equal(new[] { 2, 3, 1 }, top.Select(usage => usage.Id));
    }

    [Fact]
    public void No_elapsed_time_gives_an_empty_list()
    {
        var samples = new[] { Sample(1, "a", 3) };

        Assert.Empty(ProcessCpu.Top(samples, samples, TimeSpan.Zero, 4));
    }
}
```

`tests/WinHud.Sources.Windows.Tests/ProcessSourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class ProcessSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_two_seconds()
    {
        var source = new ProcessSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("processes", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(2), source.Interval);
    }

    /// <summary>Assert.Contains는 실패하면 목록을 통째로 찍는다. 프로세스 이름이 출력에 남지 않게 Assert.True로 본다.</summary>
    [Fact]
    public void Capture_includes_this_process()
    {
        var snapshot = ProcessSource.Capture(TimeProvider.System);

        Assert.True(snapshot.Items.Any(sample => sample.Id == Environment.ProcessId));
    }

    [Fact]
    public async Task Lists_at_most_five_processes_busiest_first()
    {
        var store = new SnapshotStore();
        var source = new ProcessSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Processes, out var reading));
        Assert.True(reading.IsOk);
        var usages = reading.Value!.Select(usage => usage.CpuPercent).ToArray();
        Assert.InRange(usages.Length, 1, ProcessCpu.TopCount);
        Assert.All(usages, usage => Assert.InRange(usage, 0.0, 100.0));
        Assert.Equal(usages.OrderByDescending(usage => usage), usages);
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add tests/WinHud.Sources.Windows.Tests
git commit -m "test(sources): add process collector tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 빌드 단계에서 `error CS0246`/`CS0103`(`ProcessSample`, `ProcessCpu`, `ProcessSource`가 없음).

- [ ] **Step 3: 구현**

`src/WinHud.Sources.Windows/Processes/ProcessCpu.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>프로세스 하나의 누적 CPU 시간.</summary>
internal readonly record struct ProcessSample(int Id, string Name, TimeSpan CpuTime);

/// <summary>한 시점의 프로세스 목록. Stamp는 읽은 때의 TimeProvider 타임스탬프다.</summary>
internal sealed record ProcessSnapshot(long Stamp, IReadOnlyList<ProcessSample> Items);

internal static class ProcessCpu
{
    public const int TopCount = 5;

    /// <summary>
    /// 두 번 읽은 CPU 시간의 차이로 사용률을 내고 높은 순으로 다섯 개를 고른다. 모든 코어를 합친 전체를 100으로 본다.
    /// 직전에 없던 번호거나 CPU 시간이 줄어든 프로세스는 새로 뜬 것이므로 이번에는 빼고 다음 번부터 센다.
    /// </summary>
    public static IReadOnlyList<ProcessUsage> Top(
        IReadOnlyList<ProcessSample> previous,
        IReadOnlyList<ProcessSample> current,
        TimeSpan elapsed,
        int processorCount)
    {
        if (elapsed <= TimeSpan.Zero || processorCount <= 0)
        {
            return Array.Empty<ProcessUsage>();
        }

        var before = new Dictionary<int, TimeSpan>(previous.Count);
        foreach (var sample in previous)
        {
            before[sample.Id] = sample.CpuTime;
        }

        var capacity = elapsed.TotalSeconds * processorCount;
        var usages = new List<ProcessUsage>();
        foreach (var sample in current)
        {
            if (before.TryGetValue(sample.Id, out var earlier) && sample.CpuTime >= earlier)
            {
                var percent = (sample.CpuTime - earlier).TotalSeconds / capacity * 100.0;
                usages.Add(new ProcessUsage(sample.Id, sample.Name, Percent.Clamp(percent)));
            }
        }

        return usages
            .OrderByDescending(usage => usage.CpuPercent)
            .ThenBy(usage => usage.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(usage => usage.Id)
            .Take(TopCount)
            .ToList();
    }
}
```

`src/WinHud.Sources.Windows/Processes/ProcessSource.cs`
```csharp
using System.ComponentModel;
using System.Diagnostics;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>CPU를 많이 쓰는 프로세스 다섯 개를 읽는다.</summary>
public sealed class ProcessSource : MetricSource<IReadOnlyList<ProcessUsage>>
{
    private readonly SamplePair<ProcessSnapshot> _samples;
    private readonly TimeProvider _time;

    public ProcessSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Processes, TimeSpan.FromSeconds(2), store, time)
    {
        _time = time;
        _samples = new SamplePair<ProcessSnapshot>(() => Capture(time), time);
    }

    /// <summary>지금 떠 있는 프로세스의 누적 CPU 시간을 읽는다. 읽을 수 없는 프로세스는 건너뛴다.</summary>
    internal static ProcessSnapshot Capture(TimeProvider time)
    {
        var items = new List<ProcessSample>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    items.Add(new ProcessSample(process.Id, process.ProcessName, process.TotalProcessorTime));
                }
                catch (Win32Exception)
                {
                    // 접근이 거부된 프로세스(시스템 프로세스 등).
                }
                catch (InvalidOperationException)
                {
                    // 목록을 받은 뒤에 끝난 프로세스.
                }
                catch (NotSupportedException)
                {
                }
            }
        }

        return new ProcessSnapshot(time.GetTimestamp(), items);
    }

    protected override async Task<IReadOnlyList<ProcessUsage>> ReadAsync(CancellationToken cancellationToken)
    {
        var (previous, current) = await _samples.NextAsync(cancellationToken).ConfigureAwait(false);
        var elapsed = _time.GetElapsedTime(previous.Stamp, current.Stamp);
        return ProcessCpu.Top(previous.Items, current.Items, elapsed, Environment.ProcessorCount);
    }
}
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add src/WinHud.Sources.Windows/Processes
git commit -m "feat(sources): add process collector"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Sources.Windows.Tests` 73개(64 + 9).

### Task 7: 활성 창, 미디어, 수집기 묶음

활성 창과 미디어는 주기적으로 조회한다(사용자 결정, 2026-12-16). 다른 수집기와 같은 틀이라 구독이 있을 때만 돈다.

전체 화면 HUD를 열면 HUD가 활성 창이 된다. 그래서 활성 창 수집기는 자기 프로세스의 창이 활성이면 그 직전의 값을 유지한다. 이 규칙이 뜻을 가지려면 앱이 오버레이 상태에서도 이 항목을 구독하고 있어야 한다. 그 구독은 계획 5에서 한다.

미디어는 Windows가 "지금의 세션"이라고 보는 것 하나(키보드의 미디어 키가 조작하는 것)를 읽는다. 재생 중인 것이 없으면 `MediaInfo.None`이다.

마지막으로 수집기 열 개를 한 번에 만드는 `WindowsSources`를 둔다. 앱과 `collect` 명령이 이것을 `PollScheduler`에 넘긴다.

**Files:**
- Create: `src/WinHud.Sources.Windows/Activity/ActiveWindowSource.cs`
- Create: `src/WinHud.Sources.Windows/Activity/MediaSource.cs`
- Create: `src/WinHud.Sources.Windows/WindowsSources.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/ActivitySourceTests.cs`
- Test: `tests/WinHud.Sources.Windows.Tests/WindowsSourcesTests.cs`

**Interfaces:**
- Consumes: Task 1의 `MetricKeys.ActiveWindow`, `MetricKeys.Media`, `ActiveWindow`, `MediaInfo`. Task 2~6의 수집기 클래스 전부. 계획 1의 `IMetricSource`, `PollScheduler(IEnumerable<IMetricSource> sources, TimeProvider time)`, `IDisposable PollScheduler.Subscribe(string sourceName)`, `Task PollScheduler.TickAsync(CancellationToken = default)`
- Produces (네임스페이스 `WinHud.Sources.Windows`):
  - `public sealed class ActiveWindowSource : MetricSource<ActiveWindow>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 1초; `internal static ActiveWindow Choose(ActiveWindow? foreground, bool isOwnWindow, ActiveWindow last)`
  - `public sealed class MediaSource : MetricSource<MediaInfo>` 생성자 `(SnapshotStore store, TimeProvider time)`, 주기 2초
  - `public sealed class WindowsSources : IDisposable` 생성자 `(SnapshotStore store, TimeProvider time, string pingHost)`, `IReadOnlyList<IMetricSource> All`

- [ ] **Step 1: 실패하는 테스트 쓰기**

`tests/WinHud.Sources.Windows.Tests/ActivitySourceTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class ActivitySourceTests
{
    private static readonly ActiveWindow Editor = new("notes.txt", "editor");
    private static readonly ActiveWindow Browser = new("Search", "browser");

    [Fact]
    public void Sources_are_named_after_their_keys()
    {
        var store = new SnapshotStore();
        var window = new ActiveWindowSource(store, TimeProvider.System);
        var media = new MediaSource(store, TimeProvider.System);

        Assert.Equal("activeWindow", window.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), window.Interval);
        Assert.Equal("media", media.Name);
        Assert.Equal(TimeSpan.FromSeconds(2), media.Interval);
    }

    [Fact]
    public void Another_window_replaces_the_last_one()
    {
        Assert.Equal(Browser, ActiveWindowSource.Choose(Browser, isOwnWindow: false, last: Editor));
    }

    [Fact]
    public void The_huds_own_window_keeps_the_last_one()
    {
        Assert.Equal(Editor, ActiveWindowSource.Choose(null, isOwnWindow: true, last: Editor));
    }

    [Fact]
    public void No_window_at_all_is_reported_as_none()
    {
        Assert.Equal(ActiveWindow.None, ActiveWindowSource.Choose(null, isOwnWindow: false, last: Editor));
    }

    [Fact]
    public async Task Active_window_is_read_without_failing()
    {
        var store = new SnapshotStore();
        var source = new ActiveWindowSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.ActiveWindow, out var reading));
        Assert.True(reading.IsOk);
        Assert.NotNull(reading.Value!.Title);
        Assert.NotNull(reading.Value.ProcessName);
    }
}
```

`tests/WinHud.Sources.Windows.Tests/WindowsSourcesTests.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class WindowsSourcesTests
{
    [Fact]
    public void Contains_every_collector_once()
    {
        using var sources = new WindowsSources(new SnapshotStore(), TimeProvider.System, "127.0.0.1");

        var names = sources.All.Select(source => source.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(
            new[] { "activeWindow", "cpu.cores", "cpu.total", "disks", "gpu", "media", "memory", "network", "ping", "processes" },
            names);
    }

    [Fact]
    public async Task Sources_run_under_the_scheduler()
    {
        var store = new SnapshotStore();
        using var sources = new WindowsSources(store, TimeProvider.System, "127.0.0.1");
        var scheduler = new PollScheduler(sources.All, TimeProvider.System);

        using (scheduler.Subscribe(MetricKeys.Memory.Name))
        {
            await scheduler.TickAsync();
        }

        Assert.True(store.TryGetLatest(MetricKeys.Memory, out var reading));
        Assert.True(reading.IsOk);
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add tests/WinHud.Sources.Windows.Tests
git commit -m "test(sources): add activity collector and source set tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 빌드 단계에서 `error CS0246`/`CS0103`(`ActiveWindowSource`, `MediaSource`, `WindowsSources`가 없음).

- [ ] **Step 3: 구현**

`src/WinHud.Sources.Windows/Activity/ActiveWindowSource.cs`
```csharp
using System.Diagnostics;
using System.Runtime.InteropServices;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>사용자가 쓰고 있는 창의 제목과 프로세스 이름을 읽는다. 둘 다 로그나 예외 메시지에 넣지 않는다.</summary>
public sealed class ActiveWindowSource : MetricSource<ActiveWindow>
{
    private ActiveWindow _last = ActiveWindow.None;
    private uint _namedProcessId;
    private string _processName = "";

    public ActiveWindowSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.ActiveWindow, TimeSpan.FromSeconds(1), store, time)
    {
    }

    /// <summary>
    /// HUD 자신의 창이 활성이면 그 직전의 창을 유지한다. 전체 화면 HUD를 열면 HUD가 활성 창이 되기 때문이다.
    /// 활성 창이 아예 없으면 None이다.
    /// </summary>
    internal static ActiveWindow Choose(ActiveWindow? foreground, bool isOwnWindow, ActiveWindow last) =>
        isOwnWindow ? last : foreground ?? ActiveWindow.None;

    protected override Task<ActiveWindow> ReadAsync(CancellationToken cancellationToken)
    {
        ActiveWindow? foreground = null;
        var isOwnWindow = false;
        var window = GetForegroundWindow();
        if (window != IntPtr.Zero)
        {
            GetWindowThreadProcessId(window, out var processId);
            isOwnWindow = processId == (uint)Environment.ProcessId;
            if (!isOwnWindow)
            {
                foreground = new ActiveWindow(Title(window), ProcessName(processId));
            }
        }

        _last = Choose(foreground, isOwnWindow, _last);
        return Task.FromResult(_last);
    }

    private static string Title(IntPtr window)
    {
        var buffer = new char[GetWindowTextLengthW(window) + 1];
        var copied = GetWindowTextW(window, buffer, buffer.Length);
        return copied > 0 ? new string(buffer, 0, copied) : "";
    }

    /// <summary>프로세스 이름은 활성 창의 프로세스가 바뀔 때만 다시 찾는다. 이 항목은 오버레이 상태에서도 매초 읽기 때문이다.</summary>
    private string ProcessName(uint processId)
    {
        if (processId != _namedProcessId || _processName.Length == 0)
        {
            _processName = FindProcessName(processId);
            _namedProcessId = processId;
        }

        return _processName;
    }

    private static string FindProcessName(uint processId)
    {
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            // 그 사이에 끝난 프로세스.
            return "";
        }
        catch (InvalidOperationException)
        {
            return "";
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextLengthW(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextW(IntPtr window, [Out] char[] text, int maxCount);
}
```

`src/WinHud.Sources.Windows/Activity/MediaSource.cs`
```csharp
using Windows.Media.Control;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>Windows 미디어 세션에서 지금 재생 중이거나 멈춰 둔 미디어의 제목과 가수를 읽는다.</summary>
public sealed class MediaSource : MetricSource<MediaInfo>
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;

    public MediaSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Media, TimeSpan.FromSeconds(2), store, time)
    {
    }

    protected override async Task<MediaInfo> ReadAsync(CancellationToken cancellationToken)
    {
        _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync()
            .AsTask(cancellationToken).ConfigureAwait(false);

        var session = _manager.GetCurrentSession();
        if (session is null)
        {
            return MediaInfo.None;
        }

        var properties = await session.TryGetMediaPropertiesAsync().AsTask(cancellationToken).ConfigureAwait(false);
        var playing = session.GetPlaybackInfo()?.PlaybackStatus
            == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        return new MediaInfo(properties?.Title ?? "", properties?.Artist ?? "", playing);
    }
}
```

`src/WinHud.Sources.Windows/WindowsSources.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>일반 권한 수집기 열 개를 만들어 묶음으로 준다. 받은 쪽이 All을 PollScheduler에 넘긴다.</summary>
public sealed class WindowsSources : IDisposable
{
    public WindowsSources(SnapshotStore store, TimeProvider time, string pingHost)
    {
        All = new IMetricSource[]
        {
            new CpuTotalSource(store, time),
            new CpuCoresSource(store, time),
            new MemorySource(store, time),
            new GpuSource(store, time),
            new DiskSource(store, time),
            new NetworkSource(store, time),
            new PingSource(pingHost, store, time),
            new ProcessSource(store, time),
            new ActiveWindowSource(store, time),
            new MediaSource(store, time),
        };
    }

    public IReadOnlyList<IMetricSource> All { get; }

    public void Dispose()
    {
        foreach (var source in All)
        {
            (source as IDisposable)?.Dispose();
        }
    }
}
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add src/WinHud.Sources.Windows/Activity src/WinHud.Sources.Windows/WindowsSources.cs
git commit -m "feat(sources): add active window, media and source set"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Sources.Windows.Tests` 80개(73 + 7).

`MediaSource.cs`에서 `Windows`를 찾을 수 없다는 오류(`CS0234`, `CS0246`)가 나면 `using Windows.Media.Control;`이 파일 맨 위(`namespace` 줄보다 위)에 있는지 본다. `namespace` 안쪽에 두면 `WinHud.Sources.Windows.Media`로 해석된다.

### Task 8: `collect` 명령과 자동 빌드 실행

수집기 열 개를 `PollScheduler`에 물려 실제로 몇 초 돌리고, 저장소에 들어온 값을 결과 파일로 남기는 명령을 실험 프로젝트에 더한다. PC에서 값을 확인하는 데 쓰고(B 부분), 자동 빌드에서도 짧게 돌려 죽지 않는지 본다.

결과 줄은 두 가지로 나눈다. 파일에 쓰는 줄에는 창 제목, 프로세스 이름, 미디어 제목과 가수, IP 주소를 넣지 않고 있는지와 길이만 적는다. 그 값들은 `--show-private`를 붙였을 때만 화면에 찍고, 그때는 결과 파일을 쓰지 않는다.

실험 프로젝트가 수집기 프로젝트를 참조하려면 대상이 같아야 하므로 `net10.0-windows`를 `net10.0-windows10.0.19041.0`으로 올린다. 빌드 결과 폴더 이름도 그렇게 바뀐다.

**Files:**
- Modify: `experiments/WinHud.Experiments/WinHud.Experiments.csproj`
- Modify: `experiments/WinHud.Experiments.Tests/WinHud.Experiments.Tests.csproj`
- Modify: `experiments/WinHud.Experiments/Commands.cs`
- Create: `experiments/WinHud.Experiments/CollectProbe/CollectValues.cs`
- Create: `experiments/WinHud.Experiments/CollectProbe/CollectChecks.cs`
- Create: `experiments/WinHud.Experiments/CollectProbe/CollectLines.cs`
- Create: `experiments/WinHud.Experiments/CollectProbe/CollectCommand.cs`
- Test: `experiments/WinHud.Experiments.Tests/CollectChecksTests.cs`
- Test: `experiments/WinHud.Experiments.Tests/CollectLinesTests.cs`
- Modify: `.github/workflows/build.yml`

**Interfaces:**
- Consumes: Task 1의 `MetricKeys`와 값 타입. Task 7의 `WindowsSources(SnapshotStore store, TimeProvider time, string pingHost)`, `WindowsSources.All`. 계획 1의 `PollScheduler`(`Subscribe`, `RunAsync(CancellationToken)`, `event Action<string, Exception>? PollFailed`), `SnapshotStore.TryGetLatest`, `ReadingStatus`, `HudSettings.Default.PingHost`, `DisplayFormat.Rate(double)`. 계획 2의 `Commands`(종료 코드 `Ok`, `NotMet`), `Options.Has/Value/Int`, `ProbeReport`(`Add(string, string)`, `Add(string, double, string format = "0.00")`, `ToText()`, `Save(string)`)
- Produces (네임스페이스 `WinHud.Experiments.CollectProbe`):
  - `public sealed record CollectValues(double? CpuTotal, IReadOnlyList<double>? CpuCores, MemoryUsage? Memory, GpuUsage? Gpu, IReadOnlyList<DiskUsage>? Disks, NetworkState? Network, double? Ping, IReadOnlyList<ProcessUsage>? Processes, ActiveWindow? ActiveWindow, MediaInfo? Media)` + `static CollectValues Empty`, `static CollectValues From(SnapshotStore store)`
  - `public static class CollectChecks`: `IReadOnlyList<string> Problems(CollectValues values, int processorCount)`
  - `public static class CollectLines`: `const string None = "none"`; `IReadOnlyList<KeyValuePair<string, string>> Public(CollectValues values)`; `IReadOnlyList<KeyValuePair<string, string>> Private(CollectValues values)`
  - 명령 `collect [--seconds N] [--out 경로] [--ping 주소] [--show-private]`. 기본값은 30초, `experiments/results/collect.txt`, `1.1.1.1`. 종료 코드는 문제 없으면 0, 있으면 1

- [ ] **Step 1: 프로젝트 설정을 고치고 실패하는 테스트 쓰기**

`experiments/WinHud.Experiments/WinHud.Experiments.csproj` (전체를 이 내용으로 바꾼다)
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <UseWPF>true</UseWPF>
    <RootNamespace>WinHud.Experiments</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="LibreHardwareMonitorLib" Version="0.9.6" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/WinHud.Core/WinHud.Core.csproj" />
    <ProjectReference Include="../../src/WinHud.Sources.Windows/WinHud.Sources.Windows.csproj" />
  </ItemGroup>
</Project>
```

`experiments/WinHud.Experiments.Tests/WinHud.Experiments.Tests.csproj` (전체를 이 내용으로 바꾼다)
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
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

`experiments/WinHud.Experiments.Tests/CollectChecksTests.cs`
```csharp
using WinHud.Core.Metrics;
using WinHud.Experiments.CollectProbe;

namespace WinHud.Experiments.Tests;

public class CollectChecksTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    private static readonly CollectValues Good = new(
        12.0,
        new[] { 10.0, 20.0, 30.0, 40.0 },
        new MemoryUsage(32 * GiB, 8 * GiB),
        new GpuUsage("Test Card", 7.0, 2 * GiB, 12 * GiB),
        new[] { new DiskUsage("C:", 1000, 250) },
        new NetworkState(true, "Ethernet", "10.0.0.2", 0, 0),
        4.0,
        new[] { new ProcessUsage(1, "a", 1.0) },
        ActiveWindow.None,
        MediaInfo.None);

    [Fact]
    public void A_complete_set_of_values_has_no_problems()
    {
        Assert.Empty(CollectChecks.Problems(Good, 4));
    }

    [Fact]
    public void Every_missing_value_is_reported()
    {
        var problems = CollectChecks.Problems(CollectValues.Empty, 4);

        Assert.Equal(10, problems.Count);
        Assert.All(problems, problem => Assert.EndsWith("no value", problem));
    }

    [Fact]
    public void Core_count_must_match_the_processor_count()
    {
        var problem = Assert.Single(CollectChecks.Problems(Good, 16));

        Assert.Equal("cpu.cores: 4 values for 16 processors", problem);
    }

    [Fact]
    public void A_card_without_a_memory_size_is_a_problem()
    {
        var values = Good with { Gpu = new GpuUsage("Test Card", 7.0, 0, 0) };

        Assert.StartsWith("gpu:", Assert.Single(CollectChecks.Problems(values, 4)));
    }

    [Fact]
    public void A_disconnected_network_is_a_problem()
    {
        var values = Good with { Network = NetworkState.Disconnected };

        Assert.Equal("network: not connected", Assert.Single(CollectChecks.Problems(values, 4)));
    }

    [Fact]
    public void Memory_used_above_total_is_a_problem()
    {
        var values = Good with { Memory = new MemoryUsage(8 * GiB, 32 * GiB) };

        Assert.StartsWith("memory:", Assert.Single(CollectChecks.Problems(values, 4)));
    }
}
```

`experiments/WinHud.Experiments.Tests/CollectLinesTests.cs`
```csharp
using WinHud.Core.Metrics;
using WinHud.Experiments.CollectProbe;

namespace WinHud.Experiments.Tests;

public class CollectLinesTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;
    private const long DiskGiB = 1024L * 1024 * 1024;

    private static readonly CollectValues Sample = new(
        12.34,
        new[] { 10.0, 20.0 },
        new MemoryUsage(32 * GiB, 8 * GiB),
        new GpuUsage("Test Card", 7.0, 2 * GiB, 12 * GiB),
        new[] { new DiskUsage("C:", 100 * DiskGiB, 25 * DiskGiB) },
        new NetworkState(true, "Ethernet", "10.9.8.7", 2048, 512),
        4.0,
        new[] { new ProcessUsage(1, "SECRET-PROCESS", 3.2) },
        new ActiveWindow("SECRET-TITLE", "SECRET-APP"),
        new MediaInfo("SECRET-SONG", "SECRET-ARTIST", true));

    private static string Text(IReadOnlyList<KeyValuePair<string, string>> lines) =>
        string.Join("\n", lines.Select(line => line.Key + ": " + line.Value));

    [Fact]
    public void Public_lines_never_contain_private_text()
    {
        var text = Text(CollectLines.Public(Sample));

        Assert.DoesNotContain("SECRET", text);
        Assert.DoesNotContain("10.9.8.7", text);
    }

    [Fact]
    public void Private_lines_show_what_the_public_lines_hide()
    {
        var text = Text(CollectLines.Private(Sample));

        Assert.Contains("10.9.8.7", text);
        Assert.Contains("SECRET-PROCESS 3.2", text);
        Assert.Contains("SECRET-APP | SECRET-TITLE", text);
        Assert.Contains("SECRET-SONG | SECRET-ARTIST", text);
    }

    [Fact]
    public void Public_lines_show_sizes_counts_and_lengths()
    {
        var lines = CollectLines.Public(Sample).ToDictionary(line => line.Key, line => line.Value);

        Assert.Equal("12.3", lines["cpu.total"]);
        Assert.Equal("2 | 10.0 20.0", lines["cpu.cores"]);
        Assert.Equal("8.0 / 32.0 GiB", lines["memory"]);
        Assert.Equal("Test Card | 7.0 % | 2.0 / 12.0 GiB", lines["gpu"]);
        Assert.Equal("C: 75.0 / 100.0 GiB", lines["disks"]);
        Assert.Equal("connected | Ethernet | address set | down 2.0 KB/s | up 512 B/s", lines["network"]);
        Assert.Equal("4.0 ms", lines["ping"]);
        Assert.Equal("1 | 3.2", lines["processes"]);
        Assert.Equal("title 12 chars | process 10 chars", lines["activeWindow"]);
        Assert.Equal("playing | title 11 chars | artist 13 chars", lines["media"]);
    }

    [Fact]
    public void Missing_values_are_written_as_none()
    {
        Assert.All(CollectLines.Public(CollectValues.Empty), line => Assert.Equal("none", line.Value));
        Assert.All(CollectLines.Private(CollectValues.Empty), line => Assert.Equal("none", line.Value));
    }
}
```

- [ ] **Step 2: 자동 빌드에서 실패하는지 확인**

```bash
git add experiments/WinHud.Experiments/WinHud.Experiments.csproj experiments/WinHud.Experiments.Tests
git commit -m "test(experiments): add collect command tests"
git push
scripts/ci-wait.sh
```

Expected: 실패. 복원은 통과하고, 빌드 단계에서 `error CS0234`(`WinHud.Experiments`에 `CollectProbe`가 없음). 기존 실험 코드(`RenderProbe`, `SensorProbe`, `CalendarProbe`)에서 오류가 나면 대상을 올린 것이 원인이므로 그 오류를 먼저 본다.

- [ ] **Step 3: 구현**

`experiments/WinHud.Experiments/CollectProbe/CollectValues.cs`
```csharp
using WinHud.Core.Metrics;

namespace WinHud.Experiments.CollectProbe;

/// <summary>저장소에서 꺼낸 항목별 최신 값. 읽지 못한 항목은 null이다.</summary>
public sealed record CollectValues(
    double? CpuTotal,
    IReadOnlyList<double>? CpuCores,
    MemoryUsage? Memory,
    GpuUsage? Gpu,
    IReadOnlyList<DiskUsage>? Disks,
    NetworkState? Network,
    double? Ping,
    IReadOnlyList<ProcessUsage>? Processes,
    ActiveWindow? ActiveWindow,
    MediaInfo? Media)
{
    public static CollectValues Empty { get; } = new(null, null, null, null, null, null, null, null, null, null);

    public static CollectValues From(SnapshotStore store) => new(
        Number(store, MetricKeys.CpuTotal),
        Item(store, MetricKeys.CpuCores),
        Item(store, MetricKeys.Memory),
        Item(store, MetricKeys.Gpu),
        Item(store, MetricKeys.Disks),
        Item(store, MetricKeys.Network),
        Number(store, MetricKeys.Ping),
        Item(store, MetricKeys.Processes),
        Item(store, MetricKeys.ActiveWindow),
        Item(store, MetricKeys.Media));

    private static double? Number(SnapshotStore store, MetricKey<double> key) =>
        store.TryGetLatest(key, out var reading) && reading.IsOk ? reading.Value : null;

    private static T? Item<T>(SnapshotStore store, MetricKey<T> key)
        where T : class =>
        store.TryGetLatest(key, out var reading) && reading.IsOk ? reading.Value : null;
}
```

`experiments/WinHud.Experiments/CollectProbe/CollectChecks.cs`
```csharp
namespace WinHud.Experiments.CollectProbe;

/// <summary>수집한 값이 실제 PC에서 나올 만한 값인지 본다. 문제가 하나도 없어야 통과다.</summary>
public static class CollectChecks
{
    public static IReadOnlyList<string> Problems(CollectValues values, int processorCount)
    {
        var problems = new List<string>();

        if (values.CpuTotal is not { } total)
        {
            problems.Add("cpu.total: no value");
        }
        else if (total is < 0 or > 100)
        {
            problems.Add("cpu.total: out of range");
        }

        if (values.CpuCores is not { } cores)
        {
            problems.Add("cpu.cores: no value");
        }
        else if (cores.Count != processorCount)
        {
            problems.Add($"cpu.cores: {cores.Count} values for {processorCount} processors");
        }

        if (values.Memory is not { } memory)
        {
            problems.Add("memory: no value");
        }
        else if (memory.TotalBytes == 0 || memory.UsedBytes > memory.TotalBytes)
        {
            problems.Add("memory: implausible sizes");
        }

        if (values.Gpu is not { } gpu)
        {
            problems.Add("gpu: no value");
        }
        else if (gpu.Name.Length == 0 || gpu.VramTotalBytes == 0)
        {
            problems.Add("gpu: no name or no memory size");
        }

        if (values.Disks is not { } disks)
        {
            problems.Add("disks: no value");
        }
        else if (disks.Count == 0)
        {
            problems.Add("disks: no drive");
        }

        if (values.Network is not { } network)
        {
            problems.Add("network: no value");
        }
        else if (!network.IsConnected || network.Address.Length == 0)
        {
            problems.Add("network: not connected");
        }

        if (values.Ping is null)
        {
            problems.Add("ping: no value");
        }

        if (values.Processes is not { } processes)
        {
            problems.Add("processes: no value");
        }
        else if (processes.Count == 0)
        {
            problems.Add("processes: empty");
        }

        if (values.ActiveWindow is null)
        {
            problems.Add("activeWindow: no value");
        }

        if (values.Media is null)
        {
            problems.Add("media: no value");
        }

        return problems;
    }
}
```

`experiments/WinHud.Experiments/CollectProbe/CollectLines.cs`
```csharp
using System.Globalization;
using WinHud.Core.Display;
using WinHud.Core.Metrics;

namespace WinHud.Experiments.CollectProbe;

/// <summary>수집한 값을 결과 줄로 바꾼다. 파일에 쓰는 줄과 화면에만 찍는 줄을 나눈다.</summary>
public static class CollectLines
{
    public const string None = "none";

    private const double GiB = 1024.0 * 1024 * 1024;

    /// <summary>결과 파일에 쓰는 줄. 창 제목, 프로세스 이름, 미디어 제목과 가수, IP 주소는 넣지 않고 있는지와 길이만 적는다.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Public(CollectValues values) => new[]
    {
        Line("cpu.total", values.CpuTotal is { } total ? One(total) : None),
        Line("cpu.cores", values.CpuCores is { } cores ? cores.Count + " | " + Join(cores) : None),
        Line("memory", values.Memory is { } memory ? Sizes(memory.UsedBytes, memory.TotalBytes) : None),
        Line("gpu", values.Gpu is { } gpu ? Gpu(gpu) : None),
        Line("disks", values.Disks is { } disks ? string.Join(" | ", disks.Select(Disk)) : None),
        Line("network", values.Network is { } network ? Network(network) : None),
        Line("ping", values.Ping is { } ping ? One(ping) + " ms" : None),
        Line("processes", values.Processes is { } processes ? processes.Count + " | " + Join(processes.Select(process => process.CpuPercent)) : None),
        Line("activeWindow", values.ActiveWindow is { } window ? Lengths(window) : None),
        Line("media", values.Media is { } media ? Media(media) : None),
    };

    /// <summary>화면에만 찍는 줄. 사용자가 자기 터미널에서 --show-private로 돌릴 때만 쓴다. 파일에 쓰지 않는다.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Private(CollectValues values) => new[]
    {
        Line("private.network.address", values.Network is { } network && network.Address.Length > 0 ? network.Address : None),
        Line("private.processes", values.Processes is { } processes ? string.Join(" | ", processes.Select(process => process.Name + " " + One(process.CpuPercent))) : None),
        Line("private.activeWindow", values.ActiveWindow is { } window ? window.ProcessName + " | " + window.Title : None),
        Line("private.media", values.Media is { } media ? media.Title + " | " + media.Artist : None),
    };

    private static KeyValuePair<string, string> Line(string key, string value) => new(key, value);

    private static string One(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Join(IEnumerable<double> values) => string.Join(" ", values.Select(One));

    private static string Sizes(double usedBytes, double totalBytes) => One(usedBytes / GiB) + " / " + One(totalBytes / GiB) + " GiB";

    private static string Gpu(GpuUsage gpu) =>
        gpu.Name + " | " + One(gpu.UsagePercent) + " % | " + Sizes(gpu.VramUsedBytes, gpu.VramTotalBytes);

    private static string Disk(DiskUsage disk) => disk.Name + " " + Sizes(disk.UsedBytes, disk.TotalBytes);

    private static string Network(NetworkState network)
    {
        if (!network.IsConnected)
        {
            return "disconnected";
        }

        var address = network.Address.Length > 0 ? "set" : "missing";
        return "connected | " + network.InterfaceName + " | address " + address
            + " | down " + DisplayFormat.Rate(network.DownBytesPerSecond)
            + " | up " + DisplayFormat.Rate(network.UpBytesPerSecond);
    }

    private static string Lengths(ActiveWindow window) =>
        "title " + Count(window.Title) + " chars | process " + Count(window.ProcessName) + " chars";

    private static string Media(MediaInfo media)
    {
        if (media == MediaInfo.None)
        {
            return "nothing playing";
        }

        var state = media.IsPlaying ? "playing" : "paused";
        return state + " | title " + Count(media.Title) + " chars | artist " + Count(media.Artist) + " chars";
    }

    private static string Count(string text) => text.Length.ToString(CultureInfo.InvariantCulture);
}
```

`experiments/WinHud.Experiments/CollectProbe/CollectCommand.cs`
```csharp
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using WinHud.Core.Metrics;
using WinHud.Core.Settings;
using WinHud.Sources.Windows;

namespace WinHud.Experiments.CollectProbe;

/// <summary>일반 권한 수집기 열 개를 실제로 몇 초 돌려 값을 찍는다. 관리자 권한 없이 돌린다.</summary>
internal static class CollectCommand
{
    public static int Run(string[] args)
    {
        var showPrivate = Options.Has(args, "--show-private");
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "collect.txt");
        var seconds = Math.Max(3, Options.Int(args, "--seconds", 30));
        var pingHost = Options.Value(args, "--ping") ?? HudSettings.Default.PingHost;

        var store = new SnapshotStore();
        var failures = new ConcurrentDictionary<string, string>();
        using var self = Process.GetCurrentProcess();
        var cpuBefore = self.TotalProcessorTime;
        var clock = Stopwatch.StartNew();

        using (var sources = new WindowsSources(store, TimeProvider.System, pingHost))
        {
            var scheduler = new PollScheduler(sources.All, TimeProvider.System);

            // 예외의 종류만 남긴다. 메시지는 남기지 않는다.
            scheduler.PollFailed += (name, error) => failures[name] = error.GetType().Name;

            var subscriptions = sources.All.Select(source => scheduler.Subscribe(source.Name)).ToList();
            using (var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds)))
            {
                // 이 명령을 부른 스레드(STA)가 아니라 스레드 풀에서 돌린다. 앱도 화면 스레드 밖에서 돌린다.
                Task.Run(() => scheduler.RunAsync(stop.Token)).GetAwaiter().GetResult();
            }

            subscriptions.ForEach(subscription => subscription.Dispose());

            // 멈추는 순간에 돌고 있던 읽기가 끝나기를 잠깐 기다린다.
            Thread.Sleep(500);
        }

        self.Refresh();
        var selfCpuPercent = (self.TotalProcessorTime - cpuBefore).TotalSeconds
            / (clock.Elapsed.TotalSeconds * Environment.ProcessorCount) * 100.0;

        var values = CollectValues.From(store);
        var problems = CollectChecks.Problems(values, Environment.ProcessorCount);

        var report = new ProbeReport("collect", DateTimeOffset.Now);
        report.Add("seconds", seconds.ToString(CultureInfo.InvariantCulture));
        report.Add("processors", Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture));
        report.Add("pingHost", pingHost);
        foreach (var line in CollectLines.Public(values))
        {
            report.Add(line.Key, line.Value);
        }

        void AddStatus<T>(MetricKey<T> key) => report.Add("status." + key.Name, Status(store, key, failures));

        AddStatus(MetricKeys.CpuTotal);
        AddStatus(MetricKeys.CpuCores);
        AddStatus(MetricKeys.Memory);
        AddStatus(MetricKeys.Gpu);
        AddStatus(MetricKeys.Disks);
        AddStatus(MetricKeys.Network);
        AddStatus(MetricKeys.Ping);
        AddStatus(MetricKeys.Processes);
        AddStatus(MetricKeys.ActiveWindow);
        AddStatus(MetricKeys.Media);

        // 수집기 열 개를 모두 켠 값이다. 오버레이 상태에서는 이보다 적게 읽는다.
        report.Add("selfCpuPercent", selfCpuPercent);
        foreach (var problem in problems)
        {
            report.Add("problem", problem);
        }

        report.Add("verdict", problems.Count == 0 ? "PASS" : "FAIL");

        Console.Write(report.ToText());
        if (showPrivate)
        {
            Console.WriteLine("--- 아래 값은 화면에만 찍는다. 결과 파일은 쓰지 않았다. ---");
            foreach (var line in CollectLines.Private(values))
            {
                Console.WriteLine(line.Key + ": " + line.Value);
            }
        }
        else
        {
            report.Save(outPath);
        }

        return problems.Count == 0 ? Commands.Ok : Commands.NotMet;
    }

    private static string Status<T>(SnapshotStore store, MetricKey<T> key, ConcurrentDictionary<string, string> failures)
    {
        if (!store.TryGetLatest(key, out var reading))
        {
            return "no reading";
        }

        return reading.Status switch
        {
            ReadingStatus.Ok => "ok",
            ReadingStatus.Unsupported => "unsupported",
            _ => failures.TryGetValue(key.Name, out var error) ? $"failed ({error})" : "failed",
        };
    }
}
```

`experiments/WinHud.Experiments/Commands.cs`의 명령 표에 한 줄을 더한다. 첫 번째 블록이 지금의 글이고 두 번째 블록이 바꾼 뒤의 글이다.
```csharp
        ["calendar-clear"] = CalendarProbe.CalendarCommand.Clear,
```
```csharp
        ["calendar-clear"] = CalendarProbe.CalendarCommand.Clear,
        ["collect"] = CollectProbe.CollectCommand.Run,
```

- [ ] **Step 4: 자동 빌드에서 통과하는지 확인**

```bash
git add experiments/WinHud.Experiments/CollectProbe experiments/WinHud.Experiments/Commands.cs
git commit -m "feat(experiments): add collect command"
git push
scripts/ci-wait.sh
```

Expected: 통과. `WinHud.Experiments.Tests` 49개(39 + 10), `WinHud.Core.Tests` 153개, `WinHud.Sources.Windows.Tests` 80개.

- [ ] **Step 5: 자동 빌드에서 `collect`를 짧게 돌리기**

`.github/workflows/build.yml`의 맨 끝(`Smoke-run sensor probe` 단계 아래)에 단계를 더한다. 들여쓰기는 위의 단계들과 같다.

```yaml
      - name: Smoke-run collectors
        timeout-minutes: 3
        run: |
          dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- collect --seconds 5 --out artifacts/smoke-collect.txt
          if ($LASTEXITCODE -gt 1) { exit $LASTEXITCODE }
          exit 0
```

```bash
git add .github/workflows/build.yml
git commit -m "ci: smoke-run collectors"
git push
scripts/ci-wait.sh
```

Expected: 통과.

- [ ] **Step 6: 자동 빌드 기계에서 나온 값 보기**

```bash
gh run view "$(gh run list --commit "$(git rev-parse HEAD)" --limit 1 --json databaseId --jq '.[0].databaseId')" --log \
  | grep -E 'status\.|problem:|verdict:|selfCpuPercent:'
```

Expected: `status.cpu.total`, `status.cpu.cores`, `status.memory`, `status.disks`, `status.network`, `status.processes`, `status.activeWindow`가 모두 `ok`. `status.gpu`는 `unsupported`(그래픽카드가 없는 기계다). `verdict: FAIL`과 `problem: gpu: no value`는 그래서 정상이다. `status.ping`과 `status.media`는 `ok`일 수도 `failed (…)`일 수도 있다. 자동 빌드 기계는 바깥으로 나가는 ICMP가 막혀 있을 수 있고 미디어 세션이 없을 수 있다. 나온 대로 사용자에게 알린다.

앞의 일곱 항목 중 `ok`가 아닌 것이 있으면 원인을 본다(community-skills:systematic-debugging).

여기까지 끝나면 사용자에게 A 부분이 끝났고 PC에서 B 부분을 시작할 수 있다고 알린다. PC의 세션에게 할 말은 이렇다: "`docs/plans/03-windows-sources.md`의 'B 부분: PC에서 확인'(작업 9~10)을 그 문서대로 실행해 줘. '지킬 것'을 먼저 읽고 시작해."

---

# B 부분: PC에서 확인 (PC의 Claude 세션)

이 부분은 Windows PC에서 연 Claude 세션이 실행한다. 이 레포는 WinHUD(아이언맨의 자비스 같은 HUD를 Windows에 띄우는 프로그램)이고, 지금은 PC 상태를 읽는 수집기(CPU, 메모리, GPU, 디스크, 네트워크, 핑, 프로세스, 활성 창, 미디어)를 만든 단계다. 코드는 이미 `feature/windows-sources` 브랜치에 있다. 할 일은 빌드하고, 수집기를 실제로 돌려 값이 맞는지 확인하고, 결과 파일을 커밋해 푸시하는 것이다. 화면(HUD 창)은 아직 없다.

**지킬 것**

- 가상 머신이 아니라 사용자가 실제로 쓰는 PC에서 한다.
- 커밋하기 전에 메시지 전체를 사용자에게 보여주고 승인받는다. 메시지는 한 줄, 영어, `type(scope): subject`, 본문과 Co-Authored-By 없음. 아래에 적힌 메시지를 쓴다.
- 커밋 전에 `git config user.email`이 사용자의 개인 GitHub 계정 메일인지 사용자에게 확인한다.
- 창 제목, 프로세스 이름, 미디어 제목과 가수, IP 주소는 개인정보다. 묻지 않고, 읽지 않고, 출력하지 않는다. `collect` 명령에 `--show-private`를 붙여 실행하지 않는다. 그 옵션은 사용자가 자기 터미널에서만 쓴다. 프로세스 목록이나 창 제목을 찍는 다른 명령(`Get-Process`, `tasklist` 등)도 돌리지 않는다.
- 관리자 권한은 필요 없다. 관리자 승인 창이 뜨면 뭔가 잘못된 것이니 멈춘다.
- 명령은 PowerShell 기준으로 적었다. 셸이 bash면 `dotnet`과 `git` 명령은 그대로 쓰고, PowerShell에만 있는 명령은 `powershell.exe -NoProfile -Command "…"`로 감싼다.
- 테스트나 `collect`가 실패하면 원인을 찾는다(community-skills:systematic-debugging). 수집기 코드의 잘못이면 고치고 `fix(sources): …` 메시지로 사용자 승인을 받아 커밋한다. 판정 기준(`CollectChecks`)이나 아래의 비교 기준은 바꾸지 않는다.
- 기준값과 다르게 나온 항목은 결과를 그대로 기록하고 멈춘다. 어떻게 할지는 사용자가 정한다.

### Task 9: PC 준비

**Files:** 없음

- [ ] **Step 1: .NET 10 SDK 확인**

```powershell
dotnet --version
```

Expected: `10.`으로 시작하는 버전.

- [ ] **Step 2: 레포 받기**

계획 2 때 받아 둔 폴더에서 한다. 폴더가 없으면 `git clone https://github.com/jeongSeungha/WinHUD.git`로 받는다.

```powershell
cd WinHUD
git fetch
git switch feature/windows-sources
git pull --ff-only
```

- [ ] **Step 3: 빌드와 테스트**

```powershell
dotnet build WinHud.slnx --configuration Release
dotnet test WinHud.slnx --configuration Release --no-build
```

Expected: 빌드는 오류 0개. 테스트는 `WinHud.Core.Tests` 153개, `WinHud.Experiments.Tests` 49개, `WinHud.Sources.Windows.Tests` 80개가 모두 통과.

이 테스트는 PC에서 Windows API를 실제로 부른다. 자동 빌드 기계에서는 "그래픽카드 없음"으로 지나간 `Reads_the_card_or_reports_that_there_is_none`이 여기서는 실제 그래픽카드를 읽는다. 실패한 테스트가 있으면 이름과 메시지를 사용자에게 알리고 원인을 본다.

### Task 10: 수집기 값 확인

**Files:**
- Create: `experiments/results/collect.txt` (명령이 만든다)

통과 기준: `verdict: PASS`이고, 기준값과의 비교(Step 4)와 사용자의 눈 확인(Step 5)에 다른 것이 없다.

- [ ] **Step 1: 사용자에게 알리기**

수집기를 30초 동안 돌린다고 알린다. 미디어 항목을 보려면 재생 중인 것이 있어야 하므로, 음악이나 영상을 하나 틀어 두라고 한다(브라우저의 영상이나 음악 앱. 무엇을 트는지는 묻지 않는다). 게임이나 영상 변환처럼 무거운 작업은 끄고, 평소 쓰는 창들은 그대로 둔다. 사용자가 준비됐다고 하면 다음으로 간다.

- [ ] **Step 2: 실행**

레포 폴더에서 실행한다. 관리자 권한 없이 돌린다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- collect --out experiments/results/collect.txt
```

Expected: 약 30초 뒤 결과가 찍힌다. `processors: 16`, `cpu.total`과 `cpu.cores`에 수치(`cpu.cores`는 `16 | …`), `memory`에 `… / … GiB`, `gpu`에 그래픽카드 이름과 수치, `disks`, `network: connected | …`, `ping: … ms`, `processes: 5 | …`, `activeWindow: title … chars | …`, `media: playing | …`, `status.` 줄 열 개가 모두 `ok`, 마지막 줄 `verdict: PASS`.

`media: nothing playing`이면 Windows가 재생 중인 것을 모르는 상태다. 사용자에게 재생 중인지 확인하고 다시 돌린다. 키보드의 재생/일시정지 키가 듣지 않는 프로그램은 Windows 미디어 세션에 나오지 않는다. 그런 경우 다른 프로그램(브라우저의 영상 등)으로 틀어 달라고 한다.

- [ ] **Step 3: 기준값 읽기**

`collect`가 끝난 직후에 같은 값을 Windows의 다른 경로로 읽는다. 이 명령들은 개인정보를 찍지 않는다.

```powershell
[Environment]::ProcessorCount
$os = Get-CimInstance Win32_OperatingSystem
'memory {0:N1} / {1:N1} GiB' -f (($os.TotalVisibleMemorySize - $os.FreePhysicalMemory) / 1MB), ($os.TotalVisibleMemorySize / 1MB)
Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' | ForEach-Object { '{0} {1:N1} / {2:N1} GiB' -f $_.DeviceID, (($_.Size - $_.FreeSpace) / 1GB), ($_.Size / 1GB) }
(Get-CimInstance Win32_PerfFormattedData_Counters_ProcessorInformation -Filter "Name='_Total'").PercentProcessorUtility
nvidia-smi --query-gpu=name,utilization.gpu,memory.used,memory.total --format=csv
(Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway }).InterfaceAlias
ping -n 2 1.1.1.1
```

`nvidia-smi`는 NVIDIA 드라이버와 함께 깔린다. 명령이 없으면 GPU 비교는 이름만 한다: `(Get-CimInstance Win32_VideoController).Name` 중 NVIDIA가 들어간 이름.

- [ ] **Step 4: 비교하고 결과에 덧붙이기**

`collect.txt`의 값과 Step 3의 값을 견준다. 두 값을 잰 시각이 달라서 CPU와 GPU 사용률은 넓게 본다.

| 항목 | `collect.txt`의 줄 | 기준값 | 같다고 보는 기준 |
|---|---|---|---|
| processors | `cpu.cores`의 맨 앞 숫자 | `ProcessorCount` | 같다 |
| memory | `memory` | `memory …` | 전체는 0.1 GiB 이내, 사용량은 1.5 GiB 이내 |
| disks | `disks` | `Win32_LogicalDisk` | 드라이브 목록이 같고 크기와 사용량이 0.5 GiB 이내 |
| cpu | `cpu.total` | `PercentProcessorUtility`(100을 넘으면 100으로 본다) | 차이가 25 이내. 벗어나면 Step 2와 3을 한 번 더 해서 다시 본다 |
| gpu.name | `gpu`의 이름 | `nvidia-smi`의 `name` | `gpu`의 이름에 기준 이름이 들어 있다. 내장 그래픽(`AMD Radeon(TM) Graphics`)이면 다른 것이다 |
| gpu.memory | `gpu`의 `… / … GiB` | `memory.used`, `memory.total`(MiB이므로 1024로 나눈다) | 전체는 0.5 GiB 이내, 사용량은 1.5 GiB 이내 |
| gpu.usage | `gpu`의 `… %` | `utilization.gpu` | 차이가 25 이내 |
| network | `network`의 인터페이스 이름 | `InterfaceAlias` | 같다 |
| ping | `ping` | `ping`의 평균 | 둘 다 응답이 있고 차이가 30ms 이내 |

항목마다 `ok` 또는 `differs`를 결과 파일에 덧붙인다. `differs`면 두 값을 같이 적는다(예: `check.memory: differs (hud 12.4 / 31.9, reference 14.9 / 31.9)`).

```powershell
Add-Content experiments/results/collect.txt "check.processors: ok"
Add-Content experiments/results/collect.txt "check.memory: ok"
Add-Content experiments/results/collect.txt "check.disks: ok"
Add-Content experiments/results/collect.txt "check.cpu: ok"
Add-Content experiments/results/collect.txt "check.gpu.name: ok"
Add-Content experiments/results/collect.txt "check.gpu.memory: ok"
Add-Content experiments/results/collect.txt "check.gpu.usage: ok"
Add-Content experiments/results/collect.txt "check.network: ok"
Add-Content experiments/results/collect.txt "check.ping: ok"
```

- [ ] **Step 5: 사용자가 눈으로 확인**

활성 창, 미디어, 프로세스, IP 주소는 개인정보라서 PC의 세션이 보지 않는다. 사용자에게 **자기 터미널에서** 아래 명령을 직접 돌려 달라고 한다(음악이나 영상은 계속 틀어 둔 채로). 이 명령은 결과 파일을 쓰지 않고 맨 아래에 `private.`으로 시작하는 네 줄을 화면에 찍는다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- collect --seconds 10 --show-private
```

사용자에게 네 가지가 맞는지 묻는다. 값 자체는 묻지 않고 "맞다"/"다르다"만 듣는다.

| 줄 | 사용자가 견줄 것 |
|---|---|
| `private.activeWindow` | 명령을 돌린 터미널 창의 프로그램 이름과 제목 |
| `private.media` | 틀어 둔 것의 제목과 가수 |
| `private.processes` | 작업 관리자의 "세부 정보" 탭을 CPU 순으로 정렬했을 때 위쪽에 있는 프로세스들과 대체로 같다 |
| `private.network.address` | `ipconfig`에 나오는 IPv4 주소 |

답을 `ok` 또는 `differs`로 적는다.

```powershell
Add-Content experiments/results/collect.txt "visual.activeWindow: ok"
Add-Content experiments/results/collect.txt "visual.media: ok"
Add-Content experiments/results/collect.txt "visual.processes: ok"
Add-Content experiments/results/collect.txt "visual.address: ok"
```

- [ ] **Step 6: 통과하지 못했을 때**

- `verdict: FAIL`: `problem:` 줄과 `status.` 줄을 본다. `status.…: failed (예외 이름)`이면 그 수집기가 읽다가 예외를 냈다. 원인을 찾아 고친 뒤 Step 2부터 다시 한다.
- `status.gpu: unsupported`: 그래픽카드를 찾지 못했다. 원격 데스크톱으로 접속한 상태면 그래픽 어댑터가 다르게 잡힌다. PC 앞에서 직접 돌렸는지 사용자에게 확인한다.
- `check.`나 `visual.`에 `differs`가 있다: 결과를 그대로 두고 Step 7로 가서 커밋한 뒤 멈추고 사용자에게 보고한다.

- [ ] **Step 7: 커밋하고 푸시**

`experiments/results/collect.txt`를 열어 창 제목, 프로세스 이름, 미디어 제목, IP 주소가 들어 있지 않은지 한 번 더 본다. 들어 있으면 커밋하지 않고 멈춘다.

```powershell
git add experiments/results/collect.txt
git commit -m "docs(experiments): record collector check result"
git push
```

끝나면 사용자에게 결과를 요약해 알린다: 판정, `differs`인 항목, `selfCpuPercent`.

---

# C 부분: 결과 반영 (Mac)

### Task 11: 결과 기록과 PR

**Files:**
- Modify: `docs/design.md`

- [ ] **Step 1: 결과 받기**

```bash
cd /Users/n22602016/project/WinHUD
git switch feature/windows-sources
git pull --ff-only
git log --oneline -5
```

`experiments/results/collect.txt`를 읽는다. PC의 세션이 한 커밋이 결과 파일(그리고 있다면 `fix(sources): …`)만 바꿨는지 `git show --stat`으로 본다.

- [ ] **Step 2: 설계 8절에 결과 적기**

`docs/design.md` 8절의 끝(`## 9. 구현 전에 PC에서 할 실험` 위)에 다음 소제목을 넣는다. 괄호 안은 결과 파일의 값으로 채운다.

```
### 수집기 확인 결과

(collect.txt의 time의 날짜)에 대상 PC에서 `collect` 명령으로 일반 권한 수집기 열 개를 30초 돌렸다.

| 본 것 | 결과 |
|---|---|
| 판정 | (verdict) |
| Windows의 다른 경로로 읽은 값과 비교(코어 수, 메모리, 디스크, CPU, GPU, 네트워크, 핑) | (check. 줄이 모두 ok면 "모두 같음", 아니면 differs인 항목과 두 값) |
| 사용자가 눈으로 확인(활성 창, 미디어, 프로세스, IP 주소) | (visual. 줄이 모두 ok면 "모두 맞음", 아니면 differs인 항목) |
| 수집기를 모두 켰을 때 이 프로그램의 CPU 사용률 | (selfCpuPercent)%. 오버레이 상태에서는 이보다 적게 읽는다 |

원자료는 `experiments/results/collect.txt`에 있다.
```

결과에 따라 할 일:

| 결과 | 할 일 |
|---|---|
| `verdict: PASS`이고 `differs`가 없다 | 위의 표만 넣는다 |
| `differs`가 있다 | 멈추고 사용자와 원인을 본다. 수집기를 고치면 PC에서 Task 10을 다시 한다 |
| `selfCpuPercent`가 1을 넘는다 | 표에 그대로 적고, 8절 "성능 목표"의 "평균 CPU 사용률 1% 미만"에 닿는지는 오버레이가 생긴 뒤(계획 5)에 다시 잰다고 표 아래에 한 줄 적는다 |

- [ ] **Step 3: 커밋하고 푸시**

```bash
git add docs/design.md
git commit -m "docs(design): record collector check result"
git push
scripts/ci-wait.sh
```

Expected: 통과.

- [ ] **Step 4: PR 만들기**

본문의 "결과" 아래 세 줄은 Step 2의 표에서 옮긴다.

```bash
gh pr create --base develop --head feature/windows-sources \
  --title "feat(sources): add Windows collectors" \
  --body "$(cat <<'EOF'
## 요약

- 일반 권한 수집기 열 개(`src/WinHud.Sources.Windows`)를 추가했습니다: CPU 전체·코어별, 메모리, GPU, 디스크, 네트워크, 핑, 프로세스 상위 5개, 활성 창, 미디어.
- 항목 이름과 값 타입을 Core에 추가했습니다(`MetricKeys`, `MetricValues`).
- 수집기를 실제로 돌려 값을 찍는 `collect` 명령을 실험 프로젝트에 추가하고, PC에서 돌린 결과를 `experiments/results/collect.txt`와 설계 8절에 남겼습니다.
- 계획 문서: `docs/plans/03-windows-sources.md`

## 결과

- 판정:
- 기준값과 비교:
- 눈으로 확인:

## 확인

- 자동 빌드에서 테스트 통과 (Core 153개, 수집기 80개, 실험 49개)
- 자동 빌드에서 `collect`를 5초 돌려 죽지 않는 것 확인

## 다음

- 계획 4: 센서 도우미와 파이프
- 계획 5: 화면과 앱

🤖 Generated with [Claude Code](https://claude.com/claude-code)
EOF
)"
```

PR을 연 뒤 자동 빌드 상태를 확인하고 사용자에게 알린다. 병합은 사용자가 요청하면 한다.

---

## 계획에서 정한 것 (설계 문서에 없던 세부)

- 계획 3을 둘로 나눴다. 이 계획은 일반 권한 수집기만 다루고, 센서 도우미는 계획 4, 화면과 앱은 계획 5다. 보여줄 센서 고르기와 `sensor.driver` 설정을 남길지는 계획 4에서 정한다. 날씨와 일정을 주기 관리자에 연결하는 것은 계획 5에서 한다.
- 활성 창과 미디어는 이벤트가 아니라 주기적으로 조회한다(활성 창 1초, 미디어 2초). 계획 1에서는 이 둘을 "바뀔 때 알려 오는 항목"으로 보고 `PollScheduler`를 거치지 않는다고 적었는데, 그 부분이 바뀌었다.
- 항목 이름(`MetricKeys`)과 값 타입은 Core에 둔다. 화면과 2단계의 AI 비서가 수집기 프로젝트를 참조하지 않고 값을 읽게 하기 위해서다.
- 수집기 테스트 프로젝트(`WinHud.Sources.Windows.Tests`)를 더했다. 계산은 단위 테스트로 보고, 읽기는 자동 빌드의 Windows에서 실제로 읽어 본다.
- CPU 사용률은 `Processor Information`의 `% Processor Utility`를 쓴다. 작업 관리자가 보여주는 값이고 100을 넘을 수 있어서 100에서 자른다. 전체와 코어별은 수집기가 따로다(오버레이는 전체만 읽는다).
- 두 번 읽은 차이로 계산하는 항목(CPU, GPU 사용률, 프로세스)은 처음 읽을 때와 5초 넘게 쉬었다가 읽을 때 0.25초 간격으로 두 번 읽는다. 전체 화면을 다시 열었을 때 닫혀 있던 동안의 평균이 첫 값으로 나오지 않게 하기 위해서다. 네트워크 속도는 같은 경우에 0을 한 번 준다.
- GPU 항목은 소프트웨어 어댑터(Microsoft가 만든 어댑터 포함)를 빼고 전용 메모리가 가장 큰 어댑터 하나다. 사용률은 엔진마다 프로세스들의 값을 더한 뒤 가장 바쁜 엔진의 값이다. VRAM 전체 크기는 DXGI가 알려 주는 전용 메모리 크기다.
- 그래픽카드가 없으면 GPU 항목은 "미지원"이 되고 다시 읽지 않는다. 드라이버가 다시 떠서 어댑터 번호가 바뀌면 한 번 "실패"가 된 뒤 어댑터를 다시 찾는다.
- 네트워크 항목은 켜져 있고 게이트웨이와 IPv4 주소가 있는 첫 인터페이스 하나다. 유선과 무선이 둘 다 연결되어 있으면 Windows가 먼저 알려 주는 쪽이 된다. 연결이 없는 것은 실패가 아니라 "연결 안 됨"이라는 값이다.
- 핑은 0바이트 요청을 보내고 2초 안에 응답이 없으면 실패다. 실패하면 설계 7절대로 간격이 늘어난다.
- 디스크는 고정 드라이브만 보여준다. USB 메모리와 네트워크 드라이브는 뺀다.
- 프로세스의 CPU 사용률은 모든 코어를 합친 전체를 100으로 본다. 새로 뜬 프로세스는 다음 번부터 목록에 든다.
- 활성 창은 HUD 자신의 창이 활성이면 그 직전의 창을 유지한다. 앱은 오버레이 상태에서도 이 항목을 구독해야 한다(계획 5). 다른 앱의 전체 화면 감지도 계획 5에서 한다.
- 미디어는 Windows가 "지금의 세션"으로 보는 것 하나만 읽는다. 미디어 키가 듣지 않는 프로그램은 나오지 않는다.
- 수집기는 화면 스레드 밖(스레드 풀)에서 돌린다. `collect` 명령이 그렇게 하고, 앱도 그렇게 한다(계획 5). 읽기가 짧게 막히는 동안 화면이 멈추지 않게 하기 위해서다.
- PC에서의 확인은 `collect` 명령으로 한다. 개인정보(창 제목, 프로세스 이름, 미디어 제목과 가수, IP 주소)는 결과 파일에 쓰지 않고, 사용자가 자기 터미널에서 `--show-private`를 붙였을 때만 화면에 나온다.
- 실험 프로젝트의 대상을 `net10.0-windows10.0.19041.0`으로 올렸다. 계획 2 문서에 적힌 빌드 결과 경로(`bin/Release/net10.0-windows/`)는 이제 `bin/Release/net10.0-windows10.0.19041.0/`이다.
