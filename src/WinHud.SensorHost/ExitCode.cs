namespace WinHud.SensorHost;

/// <summary>도우미의 종료 코드. 도우미는 창이 없어서 결과를 종료 코드와 로그로만 알린다.</summary>
internal enum ExitCode
{
    Ok = 0,

    /// <summary>명령이 run, install, uninstall 중 하나가 아니다.</summary>
    Usage = 2,

    /// <summary>관리자 권한이 아니다.</summary>
    NotElevated = 3,

    /// <summary>같은 이름의 파이프가 이미 있다. 도우미가 이미 돌고 있거나 다른 프로그램이 그 이름을 쓴다.</summary>
    PipeNameTaken = 4,

    /// <summary>처리하지 못한 예외로 끝났다.</summary>
    Crashed = 9,

    /// <summary>설치 폴더로 파일을 복사하지 못했다.</summary>
    CopyFailed = 10,

    /// <summary>작업 스케줄러에 등록하지 못했다.</summary>
    RegistrationFailed = 11,

    /// <summary>등록한 작업을 시작하지 못했다.</summary>
    StartFailed = 12,

    /// <summary>uninstall을 설치 폴더 안의 실행 파일로 돌렸다. 자기 자신은 지울 수 없다.</summary>
    RunFromInstallFolder = 13,

    /// <summary>작업을 지웠는데도 남아 있다.</summary>
    TaskStillRegistered = 14,

    /// <summary>설치 폴더를 지우지 못했다.</summary>
    FolderNotRemoved = 15,
}
