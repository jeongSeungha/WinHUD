namespace WinHud.App.Tests;

public class AppInstanceTests
{
    // 테스트마다 다른 이름을 써서 실제로 돌고 있는 HUD나 다른 테스트와 겹치지 않게 한다.
    private readonly string _name = $"WinHUD.Tests.{Guid.NewGuid():N}";

    [Fact]
    public void The_first_instance_starts_and_the_second_is_refused()
    {
        using var first = AppInstance.TryAcquire(_name);

        Assert.NotNull(first);
        Assert.Null(AppInstance.TryAcquire(_name));
        Assert.True(AppInstance.IsRunning(_name));
    }

    [Fact]
    public void Another_instance_can_start_after_the_first_ends()
    {
        AppInstance.TryAcquire(_name)!.Dispose();

        Assert.False(AppInstance.IsRunning(_name));
        using var second = AppInstance.TryAcquire(_name);
        Assert.NotNull(second);
    }

    [Fact]
    public void Stop_succeeds_at_once_when_nothing_is_running()
    {
        var sleeps = 0;

        Assert.Equal(StopResult.NotRunning, AppInstance.Stop(_name, TimeSpan.FromSeconds(1), _ => sleeps++));

        Assert.Equal(0, sleeps);
    }

    [Fact]
    public async Task Stop_asks_the_running_instance_to_end_and_waits_for_it()
    {
        var instance = AppInstance.TryAcquire(_name)!;
        var hud = Task.Run(() =>
        {
            var asked = instance.ExitRequested.WaitOne(TimeSpan.FromSeconds(30));
            instance.Dispose();
            return asked;
        });

        var result = AppInstance.Stop(_name, TimeSpan.FromSeconds(30), Thread.Sleep);

        Assert.Equal(StopResult.Stopped, result);
        Assert.True(await hud);
    }

    [Fact]
    public void Stop_gives_up_when_the_instance_does_not_end()
    {
        using var instance = AppInstance.TryAcquire(_name)!;
        var sleeps = 0;

        var result = AppInstance.Stop(_name, TimeSpan.FromSeconds(1), _ => sleeps++);

        Assert.Equal(StopResult.TimedOut, result);
        Assert.Equal(10, sleeps);
        Assert.True(instance.ExitRequested.WaitOne(0));
    }

    [Fact]
    public void A_new_instance_does_not_start_with_an_old_request_to_end()
    {
        using (AppInstance.TryAcquire(_name)!)
        {
            AppInstance.Stop(_name, TimeSpan.Zero, _ => { });
        }

        using var next = AppInstance.TryAcquire(_name)!;

        Assert.False(next.ExitRequested.WaitOne(0));
    }

    [Fact]
    public void The_wait_for_a_running_hud_is_ten_seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), AppInstance.StopTimeout);
    }
}
