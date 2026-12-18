namespace WinHud.App;

/// <summary>
/// 앱의 종료 코드. 명령(install, uninstall, stop, check)의 결과는 종료 코드와 로그로 알린다.
/// 뜻이 같은 것은 도우미의 번호와 맞췄다.
/// </summary>
internal enum ExitCode
{
    Ok = 0,

    /// <summary>check가 끝까지 돌았지만 기준에 못 미쳤다.</summary>
    CheckNotMet = 1,

    /// <summary>명령이 틀렸다.</summary>
    Usage = 2,

    /// <summary>HUD가 이미 돌고 있다. 한 번에 하나만 돈다.</summary>
    AlreadyRunning = 4,

    /// <summary>처리하지 못한 예외로 끝났다.</summary>
    Crashed = 9,

    /// <summary>설치 폴더로 파일을 복사하지 못했다.</summary>
    CopyFailed = 10,

    /// <summary>자동 시작을 등록하지 못했다. 제거할 때는 등록을 지우지 못했다.</summary>
    RegistrationFailed = 11,

    /// <summary>uninstall을 설치 폴더 안의 실행 파일로 돌렸다. 자기 자신은 지울 수 없다.</summary>
    RunFromInstallFolder = 13,

    /// <summary>설치 폴더나 로그 폴더를 지우지 못했다.</summary>
    FolderNotRemoved = 15,

    /// <summary>돌고 있는 HUD가 정한 시간 안에 끝나지 않았다.</summary>
    StillRunning = 16,
}
