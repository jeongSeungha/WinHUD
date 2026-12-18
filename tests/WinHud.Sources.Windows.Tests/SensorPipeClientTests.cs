using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace WinHud.Sources.Windows.Tests;

public class SensorPipeClientTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private static string NewName() => "WinHUD.Test." + Guid.NewGuid().ToString("N");

    // 쓰기 버퍼를 준다. 버퍼가 0이면 상대가 읽을 때까지 쓰기가 끝나지 않는다.
    private static NamedPipeServerStream Server(string name) =>
        new(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 4096);

    // 테스트에서는 서버가 이 테스트 프로세스다.
    private static string ThisExecutable() => PipeServerProcess.ExecutablePath(Environment.ProcessId);

    [Fact]
    public void Server_of_a_pipe_made_by_this_process_is_this_process()
    {
        var name = NewName();
        using var server = Server(name);
        using var client = new NamedPipeClientStream(".", name, PipeDirection.In);
        client.Connect(5000);

        Assert.Equal(Environment.ProcessId, PipeServerProcess.Id(client.SafePipeHandle));
    }

    [Fact]
    public void Executable_path_of_this_process_is_found()
    {
        var path = ThisExecutable();

        Assert.True(Path.IsPathFullyQualified(path));
        Assert.True(File.Exists(path));
        Assert.Equal(Path.GetFileName(Environment.ProcessPath), Path.GetFileName(path), ignoreCase: true);
    }

    [Fact]
    public void Cpu_time_of_this_process_is_positive()
    {
        Assert.True(PipeServerProcess.CpuTime(Environment.ProcessId) > TimeSpan.Zero);
    }

    [Fact]
    public void A_process_that_cannot_be_opened_is_an_error()
    {
        Assert.Throws<Win32Exception>(() => PipeServerProcess.ExecutablePath(0));
    }

    [Fact]
    public async Task Connects_when_the_server_is_the_expected_executable()
    {
        var name = NewName();
        await using var server = Server(name);

        await using var client = await SensorPipeClient.ConnectAsync(name, ThisExecutable(), CancellationToken.None);
        await server.WaitForConnectionAsync().WaitAsync(Patience);
        await server.WriteAsync(Encoding.UTF8.GetBytes("hello\n")).AsTask().WaitAsync(Patience);

        using var reader = new StreamReader(client, Encoding.UTF8);
        Assert.Equal("hello", await reader.ReadLineAsync().WaitAsync(Patience));
    }

    [Fact]
    public async Task Refuses_a_server_that_is_another_executable()
    {
        var name = NewName();
        await using var server = Server(name);
        var other = Path.Combine(Environment.SystemDirectory, "notepad.exe");

        await Assert.ThrowsAsync<UnexpectedPipeServerException>(
            () => SensorPipeClient.ConnectAsync(name, other, CancellationToken.None));
    }

    [Fact]
    public async Task Fails_at_once_when_there_is_no_pipe()
    {
        var clock = Stopwatch.StartNew();

        await Assert.ThrowsAsync<TimeoutException>(
            () => SensorPipeClient.ConnectAsync(NewName(), ThisExecutable(), CancellationToken.None));

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2));
    }
}
