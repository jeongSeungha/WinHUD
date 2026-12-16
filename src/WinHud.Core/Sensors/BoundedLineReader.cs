using System.Text;

namespace WinHud.Core.Sensors;

/// <summary>
/// 스트림에서 줄을 하나씩 읽는다. 한도보다 긴 줄은 쌓지 않고 줄 끝까지 건너뛴다.
/// 믿지 않는 상대가 줄바꿈 없이 끝없이 보내도 쓰는 메모리가 한도를 넘지 않는다.
/// </summary>
public sealed class BoundedLineReader
{
    private const byte NewLine = (byte)'\n';
    private const byte CarriageReturn = (byte)'\r';

    private readonly Stream _stream;
    private readonly int _maxLineBytes;
    private readonly byte[] _buffer = new byte[4096];
    private readonly MemoryStream _line = new();
    private int _start;
    private int _end;
    private bool _skipping;

    public BoundedLineReader(Stream stream, int maxLineBytes)
    {
        _stream = stream;
        _maxLineBytes = maxLineBytes;
    }

    /// <summary>한도를 넘어서 버린 줄의 수.</summary>
    public long DiscardedLines { get; private set; }

    /// <summary>다음 줄을 돌려준다. 스트림이 끝나면 null이다. 줄바꿈 없이 끝난 마지막 조각은 버린다.</summary>
    public async Task<string?> ReadLineAsync(CancellationToken cancellation)
    {
        while (true)
        {
            if (TryTakeLine(out var line))
            {
                return line;
            }

            _start = 0;
            _end = await _stream.ReadAsync(_buffer.AsMemory(), cancellation).ConfigureAwait(false);
            if (_end == 0)
            {
                _line.SetLength(0);
                _skipping = false;
                return null;
            }
        }
    }

    // 버퍼에 남은 바이트에서 줄 하나를 꺼낸다. 줄이 아직 끝나지 않았으면 읽은 만큼 모아 두고 false를 돌려준다.
    private bool TryTakeLine(out string? line)
    {
        line = null;
        while (_start < _end)
        {
            var rest = _buffer.AsSpan(_start, _end - _start);
            var newline = rest.IndexOf(NewLine);
            var take = newline < 0 ? rest.Length : newline;

            if (!_skipping)
            {
                if (_line.Length + take > _maxLineBytes)
                {
                    _skipping = true;
                    _line.SetLength(0);
                }
                else
                {
                    _line.Write(rest[..take]);
                }
            }

            if (newline < 0)
            {
                _start = _end;
                return false;
            }

            _start += newline + 1;
            if (_skipping)
            {
                _skipping = false;
                DiscardedLines++;
                continue;
            }

            line = TakeText();
            return true;
        }

        return false;
    }

    private string TakeText()
    {
        var bytes = _line.GetBuffer().AsSpan(0, (int)_line.Length);
        if (bytes.Length > 0 && bytes[^1] == CarriageReturn)
        {
            bytes = bytes[..^1];
        }

        var text = Encoding.UTF8.GetString(bytes);
        _line.SetLength(0);
        return text;
    }
}
