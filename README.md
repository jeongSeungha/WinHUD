# WinHUD

A heads-up display for a Windows PC, written in C# and WPF (.NET 10). A thin overlay on the screen edge shows CPU, GPU, memory, network, the clock and the next calendar event; a hotkey opens a full-screen HUD with more detail. Phase 1 (system monitor) is released as v1.0.0. Phase 2 (an AI assistant with an embedded local model) is being designed and tested. The documentation below and in `docs/` is in Korean.

---

WinHUD는 Windows PC 화면 위에 PC 상태를 띄우는 HUD다. 평소에는 화면 가장자리에 작은 띠로 떠 있고, 단축키를 누르면 전체 화면으로 펼쳐진다. 개인이 매일 쓰려고 만든 프로그램이다.

| 평소: 오버레이 | 호출: 전체 화면 HUD |
|---|---|
| ![화면 오른쪽 가장자리의 세로 띠](docs/images/overlay.svg) | ![가운데의 코어와 양쪽 기둥의 패널](docs/images/fullscreen.svg) |

그림은 배치를 보여 주는 약식 그림이고 수치는 예시다.

## 상태

| 단계 | 내용 | 상태 |
|---|---|---|
| 1단계 | 시스템 모니터: 오버레이와 전체 화면 HUD | v1.0.0 |
| 2단계 | AI 비서: 프로세스 안에 내장한 로컬 모델, 고르면 클라우드 모델 | 설계와 실험 중 ([07](docs/07-assistant.md), [08](docs/08-assistant-experiments.md)) |

## 하는 일

- 화면 가장자리의 반투명 띠에 시계, CPU·GPU·메모리 사용률과 온도, 네트워크 속도, 다음 일정을 보인다. 클릭은 뒤의 창으로 통과하고, 다른 앱이 전체 화면이면 숨는다.
- 단축키(기본 `Ctrl+Alt+H`)로 전체 화면 HUD를 연다. 코어별 사용률, 디스크, 온도·팬, 네트워크, 재생 중 미디어, 오늘 일정, 날씨, 프로세스 상위 다섯 개를 보인다.
- HUD는 일반 권한으로 돈다. 온도와 팬만 읽는 작은 도우미를 관리자 권한으로 따로 띄우고, 둘은 파이프로 값만 주고받는다.
- 보기 전용이다. 화면에서 PC를 조작하지 않는다.

## 요구 사항

- Windows 11, 모니터 한 대. QHD(2560×1440) 한 대에서 확인했다. 다중 모니터는 지원하지 않는다.
- .NET 10 SDK
- 온도와 팬을 보려면 PawnIO 드라이버를 따로 설치한다. 없으면 그 칸만 빈다.
- 도우미를 설치하는 계정은 관리자 계정이어야 한다.

## 빌드와 설치

레포 폴더의 PowerShell에서 돌린다. 설치 파일은 없고, 빌드한 실행 파일의 `install` 명령이 설치한다.

```powershell
dotnet build WinHud.slnx --configuration Release
dotnet test WinHud.slnx --configuration Release --no-build
dotnet publish src/WinHud.App/WinHud.App.csproj --configuration Release --output artifacts/App
dotnet publish src/WinHud.SensorHost/WinHud.SensorHost.csproj --configuration Release --output artifacts/SensorHost
```

앱은 `%LOCALAPPDATA%\Programs\WinHUD\`에 복사되고 로그온 때 시작하도록 등록된다. 관리자 승인은 필요 없다.

```powershell
$exe = (Resolve-Path artifacts/App/WinHud.App.exe).Path
(Start-Process -FilePath $exe -ArgumentList 'install' -Wait -PassThru).ExitCode
Start-Process (Join-Path $env:LOCALAPPDATA 'Programs\WinHUD\WinHud.App.exe')
```

도우미는 `%ProgramFiles%\WinHUD\SensorHost\`에 복사되고 작업 스케줄러에 등록된다. 관리자 승인 창이 한 번 뜬다.

```powershell
$exe = (Resolve-Path artifacts/SensorHost/WinHud.SensorHost.exe).Path
(Start-Process -FilePath $exe -ArgumentList 'install' -Verb RunAs -Wait -PassThru).ExitCode
```

지울 때는 같은 실행 파일에 `uninstall`을 준다. 설정과 일정 주소는 남는다. 명령과 종료 코드의 뜻은 [04](docs/04-sensor-host.md) 5절과 [05](docs/05-app-overlay.md) 3절에 있다.

## 설정

- 설정 파일은 `%APPDATA%\WinHUD\settings.json`이다. 레포의 [`settings.example.json`](settings.example.json)을 복사해 고친다. 저장하면 다시 시작하지 않아도 반영된다. 항목은 [01](docs/01-core.md)에 있다.
- 일정은 Outlook 캘린더의 게시 주소(ICS)에서 읽는다. 주소는 트레이 메뉴의 "일정 주소 입력"으로 넣는다. 이 주소는 비밀번호처럼 다루고, DPAPI로 암호화해 `secrets.dat`에 저장한다. 설정 파일과 로그에는 쓰지 않는다.

## 개인정보

- 1단계에서 PC 밖으로 나가는 통신은 세 가지다: 날씨를 받는 Open-Meteo(좌표를 보낸다), 사용자가 넣은 캘린더 주소, 설정한 주소로 보내는 내용 없는 핑.
- 창 제목, 프로세스 목록, 일정 내용은 PC 밖으로 보내지 않고 로그에도 남기지 않는다.
- `experiments/results/`의 결과 파일은 만든 사람의 PC에서 잰 숫자와 판정이다. 창 제목, 프로세스 이름, 계정 이름은 들어 있지 않다.

## 구조

| 프로젝트 | 역할 |
|---|---|
| `WinHud.Core` | 데이터 모델, 주기 관리, 상태 저장소, 설정, 날씨·일정. Windows API를 쓰지 않는다 |
| `WinHud.Sources.Windows` | 일반 권한 수집기, 도우미의 파이프에 연결하는 부분 |
| `WinHud.SensorHost` | 관리자 권한 도우미: 온도·팬을 읽어 파이프로 내보낸다 |
| `WinHud.App` | 오버레이 창, 전체 화면 창, 단축키, 트레이 (WPF) |
| `experiments/` | PC에서 돌려 보는 실험과 그 결과. 본 구현은 이 코드를 참조하지 않는다 |

설계와 확인 결과는 [설계문서 목록](docs/README.md)의 번호 문서에 있다.

## 주의

- 개인 프로젝트이고 보증이 없다. 자기 책임으로 쓴다.
- 도우미는 관리자 권한으로 돌고, 온도·팬을 읽는 데 커널 드라이버(PawnIO)를 쓴다. 무엇을 설치하는지는 [04](docs/04-sensor-host.md)를 읽고 정한다.
- 보안 문제는 공개 이슈로 올리지 말고 이 레포의 Security 탭에서 비공개로 알린다.

## 기여

이슈와 PR을 받는다.

- PR은 `develop` 브랜치로 보낸다. `main`에는 릴리스만 들어간다.
- 커밋 메시지는 `type(scope): subject` 한 줄, 영어로 쓴다.
- 자동 빌드(빌드, 테스트, 시험 실행)가 통과해야 한다.
- 구조나 동작을 바꾸는 제안은 이슈로 먼저 이야기한다.

## 라이선스와 출처

- 코드는 [MIT](LICENSE) 라이선스다.
- 쓰는 패키지는 각자의 라이선스를 따른다: LibreHardwareMonitorLib(MPL-2.0), Ical.Net(MIT).
- 날씨 자료는 [Open-Meteo](https://open-meteo.com/)의 것이다(CC BY 4.0).
