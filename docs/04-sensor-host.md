# 04. 센서 도우미와 파이프 (계획 4/6)

> [개요](00-overview.md) 5절 "데이터 수집"의 도우미 부분을 구현하기 위한 상세 설계다. 무엇을 어떻게 만들지, 어떻게 확인할지를 적는다. 코드는 싣지 않는다. 코드는 소스에 있고 PR에서 검토한다.
>
> 상태: 구현됨. 자동 빌드와 대상 PC에서 확인했다(13절, 2026-12-16).

## 1. 목표

- 온도와 팬 속도는 관리자 권한이 있어야 읽힌다. 그 부분만 떼어 관리자 권한으로 도는 작은 프로그램(도우미, `WinHud.SensorHost`)으로 만든다.
- 도우미는 읽은 값을 이름 있는 파이프로 내보낸다. HUD는 일반 권한으로 그 값을 받아 보여줄 센서를 골라 `SnapshotStore`에 넣는다.
- 도우미를 PC에 설치하고(작업 스케줄러 등록 포함) 실제로 값이 오는지 확인한다.
- 화면은 이 계획에 없다. 받는 쪽은 실험 프로젝트의 `feed` 명령으로 확인하고, 화면은 계획 5에서 붙인다.

원칙: 권한이 높은 쪽을 단순하게 둔다. 도우미는 읽히는 센서를 그대로 보내기만 한다. 설정을 읽지 않고, 아무것도 받지 않고, 네트워크를 쓰지 않는다. 받은 줄을 검증하고, 보여줄 센서를 고르고, 이름을 붙이는 일은 일반 권한인 HUD 쪽이 한다.

## 2. 구성

```mermaid
flowchart LR
    subgraph A["관리자 권한"]
        L["LibreHardwareMonitor + PawnIO"] --> H["HardwareSensors"]
        H --> S["SensorPipeServer"]
    end
    S -- "파이프: 2초마다 JSON 한 줄" --> C
    subgraph B["일반 권한"]
        C["SensorPipeClient<br/>서버가 설치된 도우미인지 확인"] --> F["SensorFeed<br/>줄 검증과 다시 연결"]
        F --> X["SensorSelector<br/>보여줄 센서 고르기"]
        X --> T["SnapshotStore"]
    end
```

| 프로젝트 | 더하는 것 |
|---|---|
| `WinHud.Core` | `SensorMessage`(고침), `SensorSelector`, `SensorPanel`, `BoundedLineReader`, `SensorFeed`, `SensorPipe`(이름과 값), `FileLog`, 설정의 `sensor.labels`·`sensor.hidden` |
| `WinHud.Sources.Windows` | `SensorPipeClient`, `PipeServerProcess` (Windows API를 쓰는 부분) |
| `WinHud.SensorHost` (새로 만듦) | `HardwareSensors`, `SensorSources`, `SensorPipeServer`, `TaskXml`, `Installer`, 명령 `run`·`install`·`uninstall` |
| `WinHud.SensorHost.Tests` (새로 만듦) | 도우미 테스트 |
| `WinHud.Experiments` | `feed` 명령 |

도우미 프로젝트의 대상은 `net10.0-windows`이고 패키지는 `LibreHardwareMonitorLib` 0.9.6 하나다. 다른 프로젝트에는 패키지를 더하지 않는다. 이 버전은 Defender가 차단하던 WinRing0를 쓰지 않고 PawnIO 드라이버만 쓴다. PawnIO는 PC에 한 번 설치해야 하고, [실험](02-experiments.md)에서 이 드라이버로 다 읽히는 것을 확인했다.

## 3. 메시지

한 줄에 JSON 하나. HUD가 연결되어 있는 동안 2초마다 보낸다.

```
{"v":1,"time":"2026-12-15T12:34:56+09:00","sensors":[{"id":"/amdcpu/0/temperature/2","kind":"temperature","source":"cpu","device":"AMD Ryzen 7 7800X3D","name":"Core (Tctl/Tdie)","value":63.1}]}
```

| 항목 | 내용 |
|---|---|
| `id` | 라이브러리가 주는 센서 id. 설정에서 센서를 가리킬 때 쓴다 |
| `kind` | `temperature` 또는 `fan` |
| `source` (새로 더함) | 센서가 달린 장치의 종류: `cpu`, `gpu`, `board`, `other` |
| `device` (새로 더함) | 장치 이름 |
| `name` | 센서 이름 |
| `value` | 소수 첫째 자리로 반올림한 값 |

- 도우미는 CPU, 메인보드, 그래픽 장치의 온도와 팬을 고르지 않고 모두 보낸다. 값이 없는 센서와 이름이 빈 센서는 뺀다.
- 한도: 센서 128개, 글자 항목 128자, 한 줄 524,288자(전에는 262,144자). 센서 128개가 글자 한도를 꽉 채워도 넘지 않는 길이다.
- 형식 번호 `v`는 1 그대로 둔다. 이 형식을 쓰는 설치된 프로그램이 아직 없다.
- HUD는 받은 줄을 믿지 않는 입력으로 다룬다. `BoundedLineReader`가 한도를 넘는 줄을 쌓지 않고 줄 끝까지 건너뛰어서, 상대가 줄바꿈 없이 끝없이 보내도 메모리를 한도만큼만 쓴다. 형식이 틀린 줄은 버리고 센다.

## 4. 파이프

| 항목 | 값 | 이유 |
|---|---|---|
| 이름 | `WinHUD.SensorHost` | |
| 방향 | 도우미에서 나가는 쪽만 | 도우미는 아무것도 받지 않는다. 쓰기를 요청하는 연결은 거절된다 |
| 인스턴스 | 1개. 처음 만든 것을 끝까지 쓴다 | 한 번에 한 클라이언트. 닫았다가 다시 만들면 그 사이에 다른 프로그램이 이름을 차지할 수 있다 |
| 접근 권한 | 도우미를 띄운 사용자에게 읽기만 허용, 네트워크 로그온은 모두 거부 | 현재 로그인 사용자만 연결한다. 그래서 SSH 세션에서는 붙지 못한다 |
| 같은 이름이 이미 있을 때 | 만들지 않고 로그를 남긴 뒤 끝낸다 | 먼저 이름을 차지한 프로그램 위에서 돌지 않는다 |
| 클라이언트가 없을 때 | 센서를 읽지 않는다 | 쓸 곳 없는 일을 하지 않는다 |
| 클라이언트가 읽지 않을 때 | 5초 뒤 그 연결을 끊고 다음 연결을 기다린다 | 멈춘 클라이언트가 자리를 차지하지 않게 한다 |

접근 권한은 .NET의 "현재 사용자만" 옵션(`PipeOptions.CurrentUserOnly`)으로 걸지 않고 사용자의 SID를 적은 규칙으로 건다. 그 옵션은 관리자 권한 서버와 일반 권한 클라이언트를 서로 다른 주인으로 봐서, 같은 계정인데도 연결을 거절한다.

**서버 확인.** HUD는 연결한 뒤 파이프의 서버 프로세스를 알아내 그 실행 파일 경로가 `%ProgramFiles%\WinHUD\SensorHost\WinHud.SensorHost.exe`인지 본다. 아니면 연결을 닫는다. 도우미보다 먼저 같은 이름의 파이프를 만든 프로그램을 걸러 내기 위해서다. 관리자 권한 프로세스를 일반 권한에서 조회해야 하므로 가장 좁은 조회 권한만 요청한다.

## 5. 도우미

창이 없는 프로그램이다. 결과는 로그와 종료 코드로만 알린다. 실행 파일에 "관리자 권한 필요" 표시(매니페스트)를 넣고, 시작할 때도 관리자 권한인지 확인한다.

| 명령 | 하는 일 |
|---|---|
| `run` | 파이프를 만들고, 센서를 열고, HUD가 붙어 있는 동안 2초마다 보낸다. 작업 스케줄러가 로그온 때 이 명령으로 시작한다 |
| `install` | 돌고 있는 도우미를 멈춘다 → 이 실행 파일이 있는 폴더를 설치 폴더로 복사한다 → 작업 스케줄러에 등록한다 → 바로 시작한다 |
| `uninstall` | 작업을 멈추고 지운다 → 설치 폴더를 지운다. 빌드 출력의 실행 파일로 돌린다(설치된 실행 파일은 자기 자신을 지울 수 없어서 거절한다) |

| 종료 코드 | 뜻 |
|---|---|
| 0 | 성공 |
| 2 | 명령이 틀렸다 |
| 3 | 관리자 권한이 아니다 |
| 4 | 같은 이름의 파이프가 이미 있다 |
| 9 | 처리하지 못한 예외. 로그를 남기고 끝낸다. 스스로 다시 시작하지 않는다(개요 7절) |
| 10, 11, 12 | 설치 실패: 복사, 작업 등록, 작업 시작 |
| 13, 14, 15 | 제거 실패: 설치 폴더 안에서 실행함, 작업이 남아 있음, 폴더를 지우지 못함 |

**설치 위치와 작업.**

| 항목 | 값 |
|---|---|
| 설치 폴더 | `%ProgramFiles%\WinHUD\SensorHost\`. 관리자만 쓸 수 있어서 일반 권한 프로그램이 실행 파일을 바꿔치기할 수 없다 |
| 로그 | 설치 폴더의 `logs\`. 날짜별 파일, 7일치 보관(`FileLog`. 계획 5의 앱도 같은 것을 쓴다) |
| 작업 이름 | `WinHUD SensorHost` |
| 트리거 | 설치한 사용자의 로그온 |
| 실행 계정 | 그 사용자(SID로 적는다), 대화형 로그온, 가장 높은 권한. 비밀번호를 저장하지 않는다 |
| 그 밖 | 실행 시간 제한 없음, 배터리로 돌아도 멈추지 않음, 겹쳐 실행하지 않음 |

**관리자 권한 쪽의 규칙.**

- 설치된 도우미와 `install`·`uninstall`은 설치 폴더 밖에 파일을 쓰지 않는다. 로그를 `%LOCALAPPDATA%`가 아니라 설치 폴더에 두는 것도 그래서다. 관리자 권한으로 일반 권한 프로그램이 바꿀 수 있는 경로에 쓰면, 그 경로를 바꿔치기해 엉뚱한 곳에 쓰게 할 수 있다.
- 다른 프로그램(`schtasks.exe`)은 시스템 폴더의 전체 경로로 실행한다.
- 로그에는 계정 이름과 SID를 쓰지 않는다. 예외 메시지에 사용자 폴더의 경로가 들어 있으면 `%USERPROFILE%`로 바꿔 적는다.
- 라이브러리를 0.9.7 이상으로 올릴 때는 도우미가 PawnIO를 쓰도록 코드에서 지정한다. 0.9.7부터는 기본이 HAWK 드라이버다.

## 6. 받는 쪽

- `SensorFeed`는 연결해서 줄을 읽고, 올바른 메시지마다 `SensorSelector`로 고른 결과를 저장소의 `sensors` 항목에 넣는다.
- 연결이 없으면 실패를 한 번 넣어 화면이 "—"를 보이게 하고, 5초마다 다시 연결해 본다(개요 7절).
- 주기 관리자(`PollScheduler`)를 거치지 않는다. 주기적으로 읽는 것이 아니라 도우미가 보내올 때 받기 때문이다.
- 값의 시각은 도우미가 적은 시각이 아니라 HUD가 받은 시각이다. 도우미가 적은 시각은 믿지 않는 입력이라 "값이 오래됐는지" 판단에 쓰지 않는다.

## 7. 보여줄 센서

자동으로 고르고 설정으로 조정한다(사용자 결정, 2026-12-16).

| 보이는 것 | 고르는 규칙 |
|---|---|
| CPU 온도 | CPU에 달린 온도 중 가장 높은 것. "TjMax까지의 거리"와 0도 이하·150도 이상인 값은 뺀다 |
| GPU 온도 | 센서가 가장 많은 그래픽 장치의 `GPU Core`. 없으면 그 장치에서 가장 높은 온도. 내장과 외장이 함께 있으면 센서가 많은 외장이 골라진다 |
| 팬 | HUD가 뜬 뒤로 한 번이라도 0보다 큰 값이 나온 팬. 꽂지 않은 단자는 계속 0이라 나오지 않는다 |
| 메인보드 온도 | 자동으로는 보여주지 않는다. 어느 채널이 무엇을 재는지 알 수 없다 |

| 설정 | 기본값 | 내용 |
|---|---|---|
| `sensor.labels` | 없음 | 센서 id와 이름의 쌍. 이름을 붙인 센서는 항상 그 이름으로 보인다. 이름은 32자까지 |
| `sensor.hidden` | 없음 | 숨길 센서의 id 목록. 고르는 대상에서 빠진다 |
| `sensor.driver` | (지움) | 드라이버를 고르는 설정은 두지 않는다(사용자 결정, 2026-12-16). 옛 설정 파일에 남아 있어도 무시한다 |

센서 id는 `feed` 명령의 결과 파일에 나온다.

## 8. 확인 방법

**자동 테스트.** 푸시할 때 자동 빌드(windows-latest)에서 돈다.

| 프로젝트 | 지금 | 끝난 뒤 | 더하는 테스트 |
|---|---|---|---|
| `WinHud.Core.Tests` | 153 | 206 | 설정, 메시지, 센서 고르기, 줄 읽기, 받은 값 넣기(가짜 시계), 로그 파일 |
| `WinHud.Sources.Windows.Tests` | 80 | 87 | 파이프 연결, 서버 확인(맞는 경로, 다른 경로, 파이프 없음) |
| `WinHud.SensorHost.Tests` | 0 | 45 | 센서 변환, 파이프 서버(실제로 띄워 연결: 접근 권한, 같은 이름 거절, 읽지 않는 클라이언트 끊기, 다음 클라이언트 받기), 작업 정의, 설치 절차 |
| `WinHud.Experiments.Tests` | 49 | 63 | `feed`의 판정 기준 |

**`feed` 명령.** HUD가 받는 방식 그대로(`SensorPipeClient` → `SensorFeed` → `SensorSelector` → 저장소) 값을 받아 결과 파일을 쓴다. 결과에는 센서의 id·이름·값과 판정이 들어가고, 계정 이름·SID·경로는 넣지 않는다.

| 옵션 | 뜻 |
|---|---|
| `--seconds N` | 받는 시간. 기본 20초 |
| `--out 경로` | 결과 파일 |
| `--restart` | 받는 도중에 도우미를 멈췄다가 다시 시작해서, 값이 끊겼다가 돌아오는지 본다 |
| `--pipe-only`, `--helper 경로` | 자동 빌드용. 센서가 없어도 문제로 치지 않고, 설치하지 않은 도우미를 직접 띄운다 |

| 보는 것 | 통과 기준 |
|---|---|
| 연결 | 한 번 이상 연결됐다(서버 확인 포함) |
| 메시지 | 3개 이상, 버린 줄 없음, 평균 간격 1.5~3초 |
| 센서 | CPU 온도와 GPU 온도가 골라졌고 팬이 하나 이상 |
| 도우미의 CPU 사용률 | 1% 미만 |
| 다시 시작(`--restart`) | 멈춘 동안 값이 실패로 바뀌고, 다시 연결돼 메시지를 2개 이상 받았다 |

**자동 빌드에서 실제로 돌리는 것.** 자동 빌드 기계는 관리자 권한이지만 온도·팬 센서가 없다. 그래서 값이 아니라 흐름을 본다.

1. 게시한 도우미를 직접 띄워 `feed`로 받는다.
2. 도우미를 `install`로 설치하고, 등록된 작업이 띄운 도우미에서 `feed --restart`로 받고, `uninstall`로 지운다.

**PC에서 확인하는 것.** 실제 센서 값, "관리자 권한 도우미 ↔ 일반 권한 HUD" 조합, 로그온 때 자동 시작. 절차는 10절.

## 9. 작업 순서

브랜치는 `develop`에서 만든 `feature/sensor-host`다. 작업마다 테스트를 먼저 커밋해 자동 빌드에서 실패를 확인하고, 구현을 커밋해 통과를 확인한다. 커밋 메시지는 아래 것을 그대로 쓴다.

| 작업 | 내용 | 커밋 |
|---|---|---|
| 준비 | `artifacts/`를 git에서 빼기, 설계 문서 고치기, 이 문서 | `chore(repo): ignore the artifacts folder`<br/>`docs(design): describe sensor selection and helper install`<br/>`docs(plan): add sensor host plan` |
| 1 | 설정: `sensor.driver`를 지우고 `sensor.labels`, `sensor.hidden` | `test(core): cover sensor label and hidden settings`<br/>`feat(core): replace the sensor driver setting with labels and hidden ids` |
| 2 | 메시지에 장치 종류와 장치 이름 | `test(core): cover sensor source and device in the message`<br/>`feat(core): carry the sensor source and device in the message` |
| 3 | 보여줄 센서 고르기 | `test(core): cover sensor selection`<br/>`feat(core): choose which sensors to show` |
| 4 | 길이 한도가 있는 줄 읽기, 파이프의 이름 | `test(core): cover bounded line reading and pipe names`<br/>`feat(core): add bounded line reader and pipe names` |
| 5 | 받은 값을 저장소에 넣기 | `test(core): cover the sensor feed`<br/>`feat(core): feed sensor messages into the store` |
| 6 | 날짜별 로그 파일 | `test(core): cover the daily log file`<br/>`feat(core): add a daily log file with seven-day retention` |
| 7 | 파이프 연결과 서버 확인 | `test(sources): cover the sensor pipe client`<br/>`feat(sources): connect to the sensor pipe and verify its server` |
| 8 | 도우미 프로젝트, 센서 읽기 | `test(sensorhost): cover the sensor conversion`<br/>`feat(sensorhost): add the helper project and read hardware sensors` |
| 9 | 파이프 서버 | `test(sensorhost): cover the pipe server`<br/>`feat(sensorhost): serve sensor messages over a named pipe` |
| 10 | `run`, `install`, `uninstall` | `test(sensorhost): cover the task definition and installer`<br/>`feat(sensorhost): add run, install and uninstall commands` |
| 11 | `feed` 명령, 자동 빌드의 확인 단계 | `test(experiments): cover the feed checks`<br/>`feat(experiments): add the feed command`<br/>`ci(build): smoke-run the sensor helper and its install` |
| 12~14 | PC에서 설치와 확인 (10절) | `docs(experiments): record sensor feed results`<br/>`docs(experiments): record sensor feed result after logon` |
| 15 | 결과를 이 문서 13절에 적고 PR | `docs(design): record sensor helper check result` |

작업 7의 테스트는 자동 빌드에서 시간 초과로 실패해 `test(sources): give the test pipe a write buffer`로 한 번 고쳤다. 테스트용 파이프에 쓰기 버퍼가 없어서 상대가 읽기 전에는 쓰기가 끝나지 않았다.

## 10. PC 확인 절차 (PC의 Claude 세션)

이 절은 Windows PC에서 연 Claude 세션이 실행한다. 코드는 `feature/sensor-host` 브랜치에 있다. 할 일은 빌드하고, 도우미를 이 PC에 설치하고, 값이 오는지 확인하고, 결과 파일을 커밋해 푸시하는 것이다.

**지킬 것**

- 가상 머신이 아니라 사용자가 실제로 쓰는 PC에서 한다.
- 커밋하기 전에 메시지 전체를 사용자에게 보여주고 승인받는다. 메시지는 한 줄, 영어, `type(scope): subject`, 본문과 Co-Authored-By 없음. 9절의 메시지를 쓴다. 커밋 전에 `git config user.email`이 개인 GitHub 계정 메일인지 사용자에게 확인한다.
- 관리자 승인 창의 "예"는 사용자가 직접 누른다. 승인 창은 설치할 때 한 번만 뜬다. 뜨기 전에 무엇이 뜨는지 사용자에게 알린다. 다른 곳에서 뜨면 멈춘다.
- 드라이버나 다른 프로그램을 설치하지 않는다. PawnIO가 없다고 나오면 멈추고 사용자에게 알린다.
- 이 PC의 화면에서 연, 관리자 권한이 아닌 터미널에서 한다(원격 데스크톱은 괜찮다). SSH 터미널에서는 파이프가 연결을 거절한다.
- 창 제목, 프로세스 이름, 미디어 제목과 가수, IP 주소, 계정 이름, SID는 묻지 않고, 읽지 않고, 출력하지 않는다. 그래서 `whoami`, `schtasks /Query /V`, `schtasks /Query /XML`, `Get-Process`, `tasklist`는 돌리지 않는다. 센서와 장치의 이름은 개인정보가 아니다.
- 실패하면 원인을 찾는다. 코드의 잘못이면 고치고 `fix(...)` 메시지로 사용자 승인을 받아 커밋한다. 판정 기준, 파이프의 접근 권한, 서버 확인은 느슨하게 고치지 않는다. 그것이 원인이면 멈추고 사용자에게 알린다.
- 기준과 다르게 나온 항목은 결과를 그대로 기록하고 멈춘다. 어떻게 할지는 사용자가 정한다.

**10.1 준비** (작업 12)

사용자에게 PC에 어떻게 접속해 있는지 묻는다(PC 앞, 원격 데스크톱, SSH). 그다음 레포 폴더에서:

```powershell
dotnet --version
([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
git fetch; git switch feature/sensor-host; git pull --ff-only
dotnet build WinHud.slnx --configuration Release
dotnet test WinHud.slnx --configuration Release --no-build
dotnet publish src/WinHud.SensorHost/WinHud.SensorHost.csproj --configuration Release --output artifacts/SensorHost
```

기대: 버전이 `10.`으로 시작, 둘째 줄은 `False`(관리자 권한 터미널이 아님), 테스트는 8절 표의 "끝난 뒤" 수만큼 모두 통과.

**10.2 설치와 값 확인** (작업 13)

1. 사용자에게 알린다: 관리자 승인 창이 한 번 뜬다(`WinHud.SensorHost.exe`, 게시자 "알 수 없음"). "예"를 누르면 도우미가 `C:\Program Files\WinHUD\SensorHost\`에 복사되고, 로그온 때마다 시작하도록 등록되고, 바로 시작된다. 준비됐다는 답을 듣고 진행한다.
2. 설치하고 로그를 본다.

```powershell
$exe = (Resolve-Path artifacts/SensorHost/WinHud.SensorHost.exe).Path
(Start-Process -FilePath $exe -ArgumentList 'install' -Verb RunAs -Wait -PassThru).ExitCode
Get-Content "$env:ProgramFiles\WinHUD\SensorHost\logs\*.log"
```

기대: 종료 코드 `0`(다른 값은 5절의 표). 로그에 `install: done`과 `run: started with … sensors (…, PawnIO 2.2.0)`. 센서는 20개 안팎이다.

3. 값을 받는다. 관리자 권한 없이 돌린다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- feed --seconds 20 --out experiments/results/feed.txt
```

기대: `connects: 1`, `firstError: none`, `messages` 9~10, `invalidLines: 0`, 센서마다 `sensor:` 줄, `panel.cpuTemperature`와 `panel.gpuTemperature`에 온도, 돌고 있는 팬마다 `panel.fan` 줄, `helperCpuPercent` 1 미만, `verdict: PASS`.

4. 고른 센서가 맞는지 견주고, 항목마다 `ok`나 `differs (두 값)`를 결과 파일에 덧붙인다(`Add-Content experiments/results/feed.txt "check.gpuTemperature: ok"`).

| 항목 | 견줄 것 | 같다고 보는 기준 |
|---|---|---|
| `check.gpuTemperature` | `panel.gpuTemperature`와 `nvidia-smi --query-gpu=temperature.gpu --format=csv` | 차이 5도 이내. `nvidia-smi`가 없으면 `skipped` |
| `check.gpuDevice` | `panel.gpuTemperature`와, 장치 이름에 `NVIDIA`가 들어 있는 `GPU Core` 줄의 값 | 같다. 내장 그래픽의 값이면 다른 것이다 |
| `check.cpuTemperature` | `panel.cpuTemperature`와, 장치 종류가 `cpu`인 온도 줄 중 가장 높은 값 | 같고 20~100도 |
| `check.fans` | `panel.fan` 줄들과, 값이 0보다 큰 팬 줄들 | 같은 센서들(id로 견준다) |

5. 도우미를 멈췄다가 다시 시작해 본다. 승인 창은 뜨지 않아야 한다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- feed --restart --seconds 40 --out experiments/results/feed-restart.txt
```

기대: `connects: 2`, `restart.endExitCode: 0`, `restart.runExitCode: 0`, `restart.failedReadingSeen: yes`, `verdict: PASS`.

6. 결과 파일에 경로나 SID가 없는지 본 뒤(아래 명령이 `False`여야 한다) 커밋하고 푸시한다.

```powershell
[bool](Select-String -Path experiments/results/feed*.txt -Pattern 'S-1-5-', '\\Users\\' -Quiet)
git add experiments/results/feed.txt experiments/results/feed-restart.txt
git commit -m "docs(experiments): record sensor feed results"
git push
```

**통과하지 못했을 때**

| `problem:` 줄 | 뜻 | 할 일 |
|---|---|---|
| `never connected (TimeoutException)` | 파이프가 없다. 도우미가 돌고 있지 않다 | 로그를 본다. `run: started`가 없으면 작업이 도우미를 시작하지 못한 것이다 |
| `never connected (UnauthorizedAccessException)` | 접근 권한이 연결을 거절했다 | 터미널이 SSH이거나 설치한 계정과 다르다. 사용자에게 확인한다 |
| `never connected (Win32Exception)` | 서버 프로세스의 실행 파일 경로를 읽지 못했다 | 이 계획의 가정과 다르다(11절). 결과를 그대로 두고 멈춰서 알린다 |
| `never connected (UnexpectedPipeServerException)` | 서버가 설치된 도우미가 아니다 | 다른 프로그램이 같은 이름을 쓰거나 빌드 출력의 도우미가 따로 돌고 있다. 멈추고 알린다 |
| `sensors: no …` | 도우미가 그 센서를 읽지 못했다 | 로그에서 센서 수와 PawnIO 버전을 보고 알린다 |
| `restart: stopping/starting the task failed` | 일반 권한으로 작업을 멈추거나 시작하지 못했다 | HUD는 작업을 직접 다루지 않아 설계에는 영향이 없다. 결과를 그대로 두고 알린다 |
| `restart: did not reconnect` | 다시 시작한 도우미에 붙지 못했다 | 로그에 두 번째 `run: started`가 있으면 받는 쪽의 잘못이다. 원인을 찾는다 |

**10.3 로그온 때 시작 확인** (작업 14)

1. 사용자에게 부탁한다: 로그아웃했다가 다시 로그인한다(다시 시작해도 된다). 로그인할 때 관리자 승인 창이 뜨는지 본다. 1분쯤 뒤 이 폴더에서 Claude 세션을 다시 열고 "docs/04-sensor-host.md의 10.3을 2번부터 이어서 해 줘"라고 한다. 로그아웃하면 세션도 끝나므로 여기서 멈춘다.
2. 다시 열린 세션은 "지킬 것"을 다시 읽고, 도우미를 손으로 시작하지 않은 채 값을 받는다.

```powershell
dotnet run --project experiments/WinHud.Experiments --configuration Release --no-build -- feed --seconds 20 --out experiments/results/feed-logon.txt
```

기대: `connects: 1`, `firstError: none`, `verdict: PASS`.

3. 로그인할 때 승인 창이 떴는지 사용자에게 묻고 적는다. 뜨지 않았으면 `ok`, 떴으면 `differs`.

```powershell
Add-Content experiments/results/feed-logon.txt "check.noPromptAtLogon: ok"
```

4. 10.2의 6번과 같은 확인을 한 뒤 커밋하고 푸시한다.

```powershell
git add experiments/results/feed-logon.txt
git commit -m "docs(experiments): record sensor feed result after logon"
git push
```

끝나면 사용자에게 알린다: 세 파일의 판정, `differs`인 항목, `helperCpuPercent`. 도우미는 설치된 채로 둔다(계획 5의 HUD가 쓴다). 사용자가 지워 달라고 하면 2번의 설치 명령에서 `install`을 `uninstall`로 바꿔 돌린다.

**결과 반영** (작업 15, Mac). 세 결과 파일을 읽어 이 문서 13절에 적고, `develop`으로 PR을 올린다. 병합은 사용자가 요청하면 한다.

## 11. 돌려 봐야 아는 것

| 가정 | 어디서 확인되나 | 틀리면 |
|---|---|---|
| 일반 권한 프로세스가 관리자 권한 도우미의 실행 파일 경로를 읽을 수 있다 | PC (10.2) | 서버 확인 방법을 다시 정한다. 확인을 빼지는 않는다 |
| 자동 빌드 기계의 세션에서 작업 스케줄러가 대화형 작업을 시작해 준다 | 자동 빌드 (작업 11) | 설치 확인 단계를 자동 빌드에서 뺄지 사용자가 정한다 |
| 자동 빌드 기계의 로그온이 네트워크 로그온이 아니다 | 자동 빌드 (작업 9) | 파이프 테스트가 거절로 실패한다. 멈추고 사용자에게 알린다 |
| 일반 권한에서 `schtasks`로 그 작업을 멈추고 시작할 수 있다 | PC (10.2의 5번) | 다시 시작 확인만 영향을 받는다. HUD 동작과는 무관하다 |

## 12. 정한 것과 이유

- **도우미는 고르지 않고 다 보낸다.** 고르는 규칙과 설정 읽기를 관리자 권한 밖에 두기 위해서다.
- **`sensor.driver`를 지웠다.** PawnIO로 다 읽혔고 HAWK는 정식판이 없다(사용자 결정, 2026-12-16).
- **설치는 도우미의 `install` 명령이 한다.** 별도 설치 프로그램 없이 승인 한 번으로 끝난다. 관리자 계정인 사용자가 자기 자신을 위해 설치하는 것을 전제로 한다.
- **도우미의 로그는 설치 폴더에 둔다.** HUD의 로그(`%LOCALAPPDATA%`, 개요 6절)와 위치가 다르다. 이유는 5절.
- **도우미 테스트 프로젝트를 따로 둔다.** 파이프 서버와 설치 절차를 자동 빌드에서 실제로 돌려 보기 위해서다.
- **로그 파일(`FileLog`)은 Core에 둔다.** 도우미가 지금 쓰고 앱이 계획 5에서 쓴다.
- **도우미가 Core를 참조한다.** 그래서 Core가 쓰는 일정 라이브러리 파일도 설치 폴더에 같이 복사된다. 도우미는 그 코드를 부르지 않는다.
- **자동 빌드가 도우미를 실제로 설치해 본다.** 작업 정의가 받아들여지는지, `Program Files`의 실행 파일이 시작되는지, 서버 확인이 통과하는지는 단위 테스트로 볼 수 없다.

## 13. 확인 결과

### 자동 빌드 (2026-12-16)

마지막 커밋에서 테스트가 모두 통과했다: Core 206, 수집기 87, 도우미 45, 실험 63.

| 본 것 | 결과 |
|---|---|
| 직접 띄운 도우미에서 20초 받기 | 메시지 9개, 평균 간격 2.01초, 버린 줄 없음, 도우미의 CPU 사용률 0.35% |
| 설치(`install`) | 종료 코드 0. 작업 스케줄러가 작업을 받아들이고 설치 폴더의 도우미를 시작했다 |
| 설치한 도우미에서 받다가 멈췄다 다시 시작 | 연결 2번, 멈춘 동안 값이 실패로 바뀜, 다시 연결된 뒤 메시지 12개 |
| 제거(`uninstall`) | 종료 코드 0. 설치 폴더가 남지 않았다 |

11절의 가정 가운데 자동 빌드에서 확인되는 둘(대화형 작업이 시작된다, 네트워크 로그온이 아니다)은 맞았다. 자동 빌드 기계에는 센서가 없어서 값은 보지 못했다.

### PC (2026-12-16)

PC의 세션이 대상 PC에서 10절의 절차대로 돌렸다.

| 본 것 | 결과 |
|---|---|
| 판정(20초 받기) | PASS. 연결 1번, 메시지 10개, 평균 간격 2.10초, 버린 줄 없음 |
| 서버 확인 | 통과. 일반 권한 프로세스가 관리자 권한 도우미의 실행 파일 경로를 읽을 수 있다(11절의 가정) |
| 받은 센서 | 21개: 메인보드 온도 6·팬 7, CPU 온도 2, 내장 그래픽 온도 1, 그래픽카드 온도 3·팬 2 |
| 골라진 것 | CPU 온도 49.0도, GPU 온도 39.0도(그래픽카드의 `GPU Core`), 팬 2개(메인보드의 `Fan #2`, `Fan #7`) |
| 다른 경로와 비교(GPU 온도, GPU 장치, CPU 온도, 팬) | 모두 같음 |
| 도우미의 CPU 사용률 | 0.14%. 받는 쪽은 0.06% |
| 멈췄다 다시 시작(40초) | PASS. 일반 권한에서 작업을 멈추고 시작할 수 있었다(종료 코드 0, 0). 멈춘 동안 값이 실패로 바뀌고, 다시 연결된 뒤 메시지 12개 |
| 로그온 때 자동 시작(로그아웃했다 다시 로그인한 뒤, 손으로 시작하지 않고 받기) | PASS. 연결 1번, 메시지 10개, 센서 21개. 로그인할 때 관리자 승인 창이 뜨지 않았다 |

결과에서 알게 된 것:

- 그래픽카드의 팬 2개는 돌지 않고 있어서(0) 나오지 않았다. 부하가 걸려 한 번 돌면 그때부터 보인다(7절의 규칙).
- CPU 온도는 "가장 높은 것"이라서 고른 센서가 두 CPU 온도 센서 사이에서 바뀐다(첫 실행은 `Core (Tctl/Tdie)`, 둘째 실행은 `CCD1 (Tdie)`). 화면에는 "CPU" 한 줄로만 나오므로 보이는 것은 같다.
- 메인보드의 온도 채널 가운데 15~20도로 나오는 넷은 쓰지 않는 채널로 보인다. 자동으로는 보여주지 않는다(7절).

11절의 가정 넷은 모두 맞았다. 원자료는 `experiments/results/`의 `feed.txt`, `feed-restart.txt`, `feed-logon.txt`다.
