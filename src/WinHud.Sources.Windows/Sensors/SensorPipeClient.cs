using System.IO.Pipes;
using System.Security.Principal;

namespace WinHud.Sources.Windows;

/// <summary>연결한 파이프의 서버가 기대한 실행 파일이 아니다. 메시지에 그 프로세스의 경로는 싣지 않는다.</summary>
public sealed class UnexpectedPipeServerException : Exception
{
    public UnexpectedPipeServerException()
        : base("The pipe server is not the expected sensor helper.")
    {
    }
}

/// <summary>센서 도우미의 파이프에 연결한다(설계 5절).</summary>
public static class SensorPipeClient
{
    /// <summary>
    /// 파이프에 읽기 전용으로 연결하고 서버가 expectedServerPath의 실행 파일인지 확인한다.
    /// 파이프가 없으면 기다리지 않고 TimeoutException을 던진다. 다시 해 보는 것은 부르는 쪽(SensorFeed)의 일이다.
    /// </summary>
    public static async Task<NamedPipeClientStream> ConnectAsync(string pipeName, string expectedServerPath, CancellationToken cancellation)
    {
        // Identification: 서버가 이 프로세스의 권한을 빌려 쓰지 못하게 한다.
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.In, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        try
        {
            await pipe.ConnectAsync(0, cancellation).ConfigureAwait(false);

            var serverPath = PipeServerProcess.ExecutablePath(PipeServerProcess.Id(pipe.SafePipeHandle));
            if (!SamePath(serverPath, expectedServerPath))
            {
                throw new UnexpectedPipeServerException();
            }

            return pipe;
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static bool SamePath(string first, string second) =>
        string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
}
