using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using WinHud.Core.Sensors;

namespace WinHud.SensorHost.Tests;

public sealed class SensorPipeServerTests : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(20);

    private static readonly IReadOnlyList<SensorSample> Samples = new[]
    {
        new SensorSample("f1", SensorKind.Fan, SensorSource.Board, "Board", "Fan #1", 900),
    };

    private readonly string _name = "WinHUD.Test." + Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _stop = new();
    private readonly List<string> _log = new();

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    private SensorPipeServer Server(TimeSpan? writeTimeout = null) =>
        new(_name, Interval, writeTimeout ?? SensorPipeServer.DefaultWriteTimeout, TimeProvider.System, Log);

    private void Log(string message)
    {
        lock (_log)
        {
            _log.Add(message);
        }
    }

    private async Task<NamedPipeClientStream> ConnectAsync()
    {
        var client = new NamedPipeClientStream(".", _name, PipeDirection.In, PipeOptions.Asynchronous);
        await client.ConnectAsync(5000);
        return client;
    }

    private static async Task<SensorMessage> ReadMessageAsync(StreamReader reader)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var line = await reader.ReadLineAsync(timeout.Token);
        Assert.True(SensorMessage.TryParse(line, out var message));
        return message!;
    }

    [Fact]
    public async Task Sends_a_message_line_every_interval()
    {
        using var server = Server();
        var run = server.RunAsync(() => Samples, _stop.Token);
        using var reader = new StreamReader(await ConnectAsync(), Encoding.UTF8);

        var first = await ReadMessageAsync(reader);
        var second = await ReadMessageAsync(reader);
        _stop.Cancel();
        await run;

        Assert.Equal(Samples, first.Sensors);
        Assert.Equal(Samples, second.Sensors);
    }

    [Fact]
    public async Task Does_not_read_sensors_while_no_client_is_connected()
    {
        var reads = 0;
        using var server = Server();
        var run = server.RunAsync(
            () =>
            {
                Interlocked.Increment(ref reads);
                return Samples;
            },
            _stop.Token);

        await Task.Delay(200);
        var readsWithoutClient = Volatile.Read(ref reads);
        using var reader = new StreamReader(await ConnectAsync(), Encoding.UTF8);
        await ReadMessageAsync(reader);
        _stop.Cancel();
        await run;

        Assert.Equal(0, readsWithoutClient);
        Assert.True(Volatile.Read(ref reads) >= 1);
    }

    [Fact]
    public async Task Serves_the_next_client_after_one_leaves()
    {
        using var server = Server();
        var run = server.RunAsync(() => Samples, _stop.Token);

        // 읽는 쪽을 닫으면 파이프의 클라이언트 쪽도 닫힌다.
        using (var first = new StreamReader(await ConnectAsync(), Encoding.UTF8))
        {
            await ReadMessageAsync(first);
        }

        using var second = new StreamReader(await ConnectAsync(), Encoding.UTF8);
        var message = await ReadMessageAsync(second);
        _stop.Cancel();
        await run;

        Assert.Equal(Samples, message.Sensors);
    }

    [Fact]
    public async Task Recovers_when_a_client_leaves_before_the_server_listens()
    {
        using var server = Server();
        using (var early = await ConnectAsync())
        {
        }

        var run = server.RunAsync(() => Samples, _stop.Token);
        using var reader = new StreamReader(await ConnectAsync(), Encoding.UTF8);
        var message = await ReadMessageAsync(reader);
        _stop.Cancel();
        await run;

        Assert.Equal(Samples, message.Sensors);
    }

    [Fact]
    public void Refuses_a_name_that_is_already_taken()
    {
        using var taken = new NamedPipeServerStream(_name, PipeDirection.Out, 1);

        Assert.Throws<PipeNameTakenException>(() => Server());
    }

    [Fact]
    public void No_other_server_can_use_the_name_afterwards()
    {
        using var server = Server();

        var error = Record.Exception(
            () => new NamedPipeServerStream(_name, PipeDirection.Out, NamedPipeServerStream.MaxAllowedServerInstances));

        Assert.True(error is IOException or UnauthorizedAccessException);
    }

    [Fact]
    public async Task Disconnects_a_client_that_does_not_read()
    {
        // 한 줄이 약 58KB다. 파이프의 버퍼(64KB)가 두 번째 줄에서 찬다.
        var big = Enumerable.Range(0, SensorMessage.MaxSensors)
            .Select(i => new SensorSample($"{new string('i', 120)}{i}", SensorKind.Fan, SensorSource.Board, new string('d', 128), new string('n', 128), i))
            .ToList();
        using var server = Server(writeTimeout: TimeSpan.FromMilliseconds(200));
        var run = server.RunAsync(() => big, _stop.Token);

        using var idle = await ConnectAsync();

        // 서버가 읽지 않는 연결을 끊어야 다음 클라이언트가 붙는다.
        using var reader = new StreamReader(await ConnectAsync(), Encoding.UTF8);
        var message = await ReadMessageAsync(reader);
        _stop.Cancel();
        await run;

        Assert.Equal(SensorMessage.MaxSensors, message.Sensors.Count);
        lock (_log)
        {
            Assert.Contains(_log, line => line.Contains("did not read"));
        }
    }

    [Fact]
    public async Task Grants_read_to_the_current_user_and_denies_network_logons()
    {
        using var server = Server();
        using var client = await ConnectAsync();

        var rules = client.GetAccessControl()
            .GetAccessRules(true, true, typeof(SecurityIdentifier))
            .Cast<PipeAccessRule>()
            .ToList();

        using var identity = WindowsIdentity.GetCurrent();
        Assert.Equal(2, rules.Count);
        var allow = Assert.Single(rules, rule => rule.AccessControlType == AccessControlType.Allow);
        Assert.Equal(identity.User, allow.IdentityReference);
        Assert.True(allow.PipeAccessRights.HasFlag(PipeAccessRights.Read));
        Assert.Equal((PipeAccessRights)0, allow.PipeAccessRights & PipeAccessRights.WriteData);
        var deny = Assert.Single(rules, rule => rule.AccessControlType == AccessControlType.Deny);
        Assert.Equal(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), deny.IdentityReference);
    }

    [Fact]
    public async Task Refuses_a_client_that_asks_to_write()
    {
        using var server = Server();
        using var client = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.Asynchronous);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => client.ConnectAsync(5000));
    }

    [Fact]
    public async Task Stops_when_cancelled()
    {
        using var server = Server();
        var run = server.RunAsync(() => Samples, _stop.Token);

        _stop.Cancel();

        await run.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
