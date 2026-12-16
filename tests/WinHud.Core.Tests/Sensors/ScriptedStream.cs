using System.Text;
using System.Threading.Channels;

namespace WinHud.Core.Tests.Sensors;

/// <summary>테스트가 넣어 주는 조각을 차례로 내주는 읽기 전용 스트림. 파이프의 읽는 쪽을 흉내 낸다.</summary>
internal sealed class ScriptedStream : Stream
{
    private readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>();
    private byte[] _current = [];
    private int _offset;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>한 번의 읽기로 도착할 조각을 넣는다. 빈 조각은 넣지 않는다.</summary>
    public void Send(string text) => Send(Encoding.UTF8.GetBytes(text));

    public void Send(byte[] bytes) => _chunks.Writer.TryWrite(bytes);

    /// <summary>상대가 연결을 닫았다. 남은 조각을 다 읽은 뒤의 읽기가 0을 돌려준다.</summary>
    public void End() => _chunks.Writer.TryComplete();

    /// <summary>연결이 끊겼다. 남은 조각을 다 읽은 뒤의 읽기가 IOException을 던진다.</summary>
    public void Break() => _chunks.Writer.TryComplete(new IOException("The pipe is broken."));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_offset == _current.Length)
        {
            try
            {
                _current = await _chunks.Reader.ReadAsync(cancellationToken);
                _offset = 0;
            }
            catch (ChannelClosedException closed)
            {
                if (closed.InnerException is { } error)
                {
                    throw error;
                }

                return 0;
            }
        }

        var count = Math.Min(buffer.Length, _current.Length - _offset);
        _current.AsMemory(_offset, count).CopyTo(buffer);
        _offset += count;
        return count;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count) =>
        ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
