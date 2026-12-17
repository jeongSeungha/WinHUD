namespace WinHud.Sources.Windows;

/// <summary>
/// 앨범 그림을 읽어 본 결과. Offered는 재생하는 프로그램이 그림을 내놓았는지다.
/// 내놓았는데 쓸 수 없으면(너무 크다, 읽다가 실패했다) Bytes가 null이다.
/// </summary>
internal readonly record struct ArtworkRead(bool Offered, byte[]? Bytes)
{
    /// <summary>프로그램이 그림을 (아직) 내놓지 않았다.</summary>
    public static ArtworkRead NotOffered => new(false, null);

    /// <summary>그림이 있지만 쓸 수 없다.</summary>
    public static ArtworkRead Unusable => new(true, null);
}

/// <summary>
/// 앨범 그림을 곡(제목과 가수)이 바뀔 때만 다시 읽게 한다(06 문서 4절). 수집기는 2초마다 돌지만 그림은 곡마다 한 번 읽는다.
/// 같은 곡에는 같은 배열을 준다. 그림은 다른 프로그램이 준 자료라서 크기를 제한한다.
/// </summary>
internal sealed class ArtworkCache
{
    /// <summary>이보다 큰 그림은 쓰지 않는다(2MB).</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    private string? _title;
    private string? _artist;
    private byte[]? _artwork;

    // 이 곡의 그림을 다 알아봤는지. 프로그램이 그림을 아직 내놓지 않았으면 false로 두고 다음에 다시 본다.
    private bool _settled;

    /// <summary>스트림이 알려 준 크기를 보고 읽을지 정한다.</summary>
    public static bool Fits(ulong size) => size > 0 && size <= MaxBytes;

    /// <summary>
    /// 이 곡의 그림. 곡이 바뀌었거나 지난번에 그림이 아직 없었으면 read로 읽고, 아니면 가진 것을 준다.
    /// read가 예외를 던지면 그대로 나가고, 다음에 다시 읽는다.
    /// </summary>
    public async Task<byte[]?> GetAsync(string title, string artist, Func<Task<ArtworkRead>> read)
    {
        if (title != _title || artist != _artist)
        {
            _title = title;
            _artist = artist;
            _artwork = null;
            _settled = false;
        }

        if (_settled)
        {
            return _artwork;
        }

        var result = await read().ConfigureAwait(false);
        _artwork = result.Bytes is { Length: > 0 and <= MaxBytes } bytes ? bytes : null;
        _settled = result.Offered;
        return _artwork;
    }

    /// <summary>재생 중인 미디어가 없어졌다. 다음 곡은 앞의 곡과 같아도 다시 읽는다.</summary>
    public void Forget()
    {
        _title = null;
        _artist = null;
        _artwork = null;
        _settled = false;
    }
}
