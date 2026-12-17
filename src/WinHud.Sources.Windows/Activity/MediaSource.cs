using Windows.Media.Control;
using Windows.Storage.Streams;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>
/// Windows 미디어 세션에서 지금 재생 중이거나 멈춰 둔 미디어의 제목, 가수, 재생 위치, 앨범 그림을 읽는다(06 문서 4절).
/// 모두 다른 프로그램이 준 값이다. 로그나 예외 메시지에 넣지 않고, 그림은 메모리에만 둔다.
/// </summary>
public sealed class MediaSource : MetricSource<MediaInfo>
{
    private readonly ArtworkCache _artwork = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;

    public MediaSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Media, TimeSpan.FromSeconds(2), store, time)
    {
    }

    protected override async Task<MediaInfo> ReadAsync(CancellationToken cancellationToken)
    {
        _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync()
            .AsTask(cancellationToken).ConfigureAwait(false);

        var session = _manager.GetCurrentSession();
        if (session is null)
        {
            _artwork.Forget();
            return MediaInfo.None;
        }

        var properties = await session.TryGetMediaPropertiesAsync().AsTask(cancellationToken).ConfigureAwait(false);
        var playback = session.GetPlaybackInfo();
        var playing = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        var title = properties?.Title ?? "";
        var artist = properties?.Artist ?? "";
        var thumbnail = properties?.Thumbnail;
        var artwork = await _artwork.GetAsync(title, artist, () => ReadArtworkAsync(thumbnail, cancellationToken))
            .ConfigureAwait(false);

        return new MediaInfo(title, artist, playing, Timeline(session, playback?.PlaybackRate), artwork);
    }

    private static MediaTimeline? Timeline(GlobalSystemMediaTransportControlsSession session, double? rate)
    {
        var timeline = session.GetTimelineProperties();
        return timeline is null
            ? null
            : MediaTimelines.From(timeline.StartTime, timeline.EndTime, timeline.Position, timeline.LastUpdatedTime, rate);
    }

    // 그림을 읽다가 실패하면 그림이 없는 것으로 둔다. 미디어의 다른 값은 그대로 알린다.
    private static async Task<ArtworkRead> ReadArtworkAsync(IRandomAccessStreamReference? thumbnail, CancellationToken cancellationToken)
    {
        if (thumbnail is null)
        {
            return ArtworkRead.NotOffered;
        }

        try
        {
            using var stream = await thumbnail.OpenReadAsync().AsTask(cancellationToken).ConfigureAwait(false);
            if (!ArtworkCache.Fits(stream.Size))
            {
                return ArtworkRead.Unusable;
            }

            // 스트림이 알려 준 크기까지만 읽는다. 그보다 길어도 더 읽지 않는다.
            using var reader = new DataReader(stream);
            var loaded = await reader.LoadAsync((uint)stream.Size).AsTask(cancellationToken).ConfigureAwait(false);
            var bytes = new byte[loaded];
            reader.ReadBytes(bytes);
            return new ArtworkRead(true, bytes);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return ArtworkRead.Unusable;
        }
    }
}
