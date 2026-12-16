namespace WinHud.App;

/// <summary>돌고 있는 HUD를 멈춰 본 결과.</summary>
internal enum StopResult
{
    /// <summary>돌고 있는 HUD가 없었다.</summary>
    NotRunning,

    /// <summary>HUD가 끝났다.</summary>
    Stopped,

    /// <summary>정한 시간 안에 끝나지 않았다.</summary>
    TimedOut,
}

/// <summary>
/// 같은 로그온 세션에서 HUD가 하나만 돌게 하고, 돌고 있는 HUD에 끝내라고 알린다(05 문서 3절).
/// 이름 있는 이벤트 두 개를 쓴다. 하나는 HUD가 도는 동안 쥐고 있는 표시이고, 하나는 끝내라는 신호다.
/// HUD가 어떻게 끝나든 프로세스가 사라지면 표시도 사라진다.
/// </summary>
internal sealed class AppInstance : IDisposable
{
    public const string DefaultName = "WinHUD.App";

    /// <summary>끝내라고 알린 뒤 HUD가 끝나기를 기다리는 한도.</summary>
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan PollGap = TimeSpan.FromMilliseconds(100);

    private readonly EventWaitHandle _running;
    private readonly EventWaitHandle _exit;

    private AppInstance(EventWaitHandle running, EventWaitHandle exit)
    {
        _running = running;
        _exit = exit;
    }

    /// <summary>끝내라는 요청이 오면 켜진다.</summary>
    public WaitHandle ExitRequested => _exit;

    /// <summary>이 로그온 세션의 첫 HUD면 표시를 쥔 인스턴스를 준다. 이미 돌고 있으면 null이다.</summary>
    public static AppInstance? TryAcquire(string name = DefaultName)
    {
        EventWaitHandle running;
        bool createdNew;
        try
        {
            running = new EventWaitHandle(false, EventResetMode.ManualReset, RunningName(name), out createdNew);
        }
        catch (UnauthorizedAccessException)
        {
            // 더 높은 권한으로 뜬 HUD가 표시를 쥐고 있다.
            return null;
        }

        if (!createdNew)
        {
            running.Dispose();
            return null;
        }

        var exit = new EventWaitHandle(false, EventResetMode.ManualReset, ExitName(name));

        // 앞의 HUD에 보낸 신호가 남아 있으면 이 HUD의 것이 아니다.
        exit.Reset();
        return new AppInstance(running, exit);
    }

    public static bool IsRunning(string name = DefaultName)
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(RunningName(name), out var running))
            {
                return false;
            }

            running.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>돌고 있는 HUD에 끝내라고 알리고 timeout까지 기다린다. sleep은 기다리는 방법이다.</summary>
    public static StopResult Stop(string name, TimeSpan timeout, Action<TimeSpan> sleep)
    {
        if (!IsRunning(name))
        {
            return StopResult.NotRunning;
        }

        for (var waited = TimeSpan.Zero; ; waited += PollGap)
        {
            Signal(name);
            if (!IsRunning(name))
            {
                return StopResult.Stopped;
            }

            if (waited >= timeout)
            {
                return StopResult.TimedOut;
            }

            sleep(PollGap);
        }
    }

    public void Dispose()
    {
        _exit.Dispose();
        _running.Dispose();
    }

    // HUD가 막 뜨는 중이면 신호용 이벤트가 아직 없을 수 있다. 그래서 기다리는 동안 되풀이해서 부른다.
    private static void Signal(string name)
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ExitName(name), out var exit))
            {
                using (exit)
                {
                    exit.Set();
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // 더 높은 권한으로 뜬 HUD에는 알릴 수 없다. 기다리다가 시간 한도로 끝난다.
        }
    }

    // Local\: 로그온 세션마다 따로다.
    private static string RunningName(string name) => @"Local\" + name + ".Running";

    private static string ExitName(string name) => @"Local\" + name + ".Exit";
}
