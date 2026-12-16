using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;
using WinHud.Core.Sensors;

namespace WinHud.SensorHost;

/// <summary>같은 이름의 파이프가 이미 있다.</summary>
internal sealed class PipeNameTakenException : Exception
{
    public PipeNameTakenException(Exception inner)
        : base("A pipe with this name already exists.", inner)
    {
    }
}

/// <summary>
/// 센서 값을 내보내는 파이프 서버(설계 5절). 보내기만 하고 아무것도 받지 않는다.
/// 한 번에 한 클라이언트만 받고, 클라이언트가 연결되어 있는 동안에만 센서를 읽는다.
/// </summary>
internal sealed class SensorPipeServer : IDisposable
{
    public static readonly TimeSpan DefaultWriteTimeout = TimeSpan.FromSeconds(5);

    private const int OutBufferSize = 64 * 1024;
    private static readonly TimeSpan RecoverGap = TimeSpan.FromMilliseconds(100);

    private readonly NamedPipeServerStream _pipe;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _writeTimeout;
    private readonly TimeProvider _time;
    private readonly Action<string> _log;

    public SensorPipeServer(string pipeName, TimeSpan interval, TimeSpan writeTimeout, TimeProvider time, Action<string> log)
    {
        _interval = interval;
        _writeTimeout = writeTimeout;
        _time = time;
        _log = log;
        _pipe = Create(pipeName);
    }

    public async Task RunAsync(Func<IReadOnlyList<SensorSample>> read, CancellationToken cancellation)
    {
        try
        {
            while (true)
            {
                try
                {
                    await _pipe.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // 클라이언트가 붙었다가 서버가 받기 전에 떠났다. 인스턴스를 되돌려 놓고 다시 기다린다.
                    DisconnectNamedPipe(_pipe.SafePipeHandle);
                    await Task.Delay(RecoverGap, cancellation).ConfigureAwait(false);
                    continue;
                }

                _log("pipe: client connected");
                var reason = await ServeAsync(read, cancellation).ConfigureAwait(false);
                _log($"pipe: client disconnected ({reason})");
                _pipe.Disconnect();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // 멈추라는 요청으로 끝났다.
        }
    }

    public void Dispose() => _pipe.Dispose();

    // 클라이언트 하나에게 간격마다 한 줄씩 보낸다. 연결이 끝난 이유를 돌려준다.
    private async Task<string> ServeAsync(Func<IReadOnlyList<SensorSample>> read, CancellationToken cancellation)
    {
        while (true)
        {
            var line = new SensorMessage(_time.GetLocalNow(), read()).ToLine() + "\n";
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(_writeTimeout);
            try
            {
                await _pipe.WriteAsync(Encoding.UTF8.GetBytes(line), timeout.Token).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return "client left";
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                return "client did not read";
            }

            await Task.Delay(_interval, _time, cancellation).ConfigureAwait(false);
        }
    }

    private static NamedPipeServerStream Create(string pipeName)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(identity.User!, PipeAccessRights.Read, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Deny));

        try
        {
            return NamedPipeServerStreamAcl.Create(
                pipeName,
                PipeDirection.Out,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance,
                0,
                OutBufferSize,
                security);
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException)
        {
            throw new PipeNameTakenException(error);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DisconnectNamedPipe(SafePipeHandle pipe);
}
