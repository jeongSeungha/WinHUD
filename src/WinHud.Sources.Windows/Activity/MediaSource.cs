using Windows.Media.Control;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>Windows 미디어 세션에서 지금 재생 중이거나 멈춰 둔 미디어의 제목과 가수를 읽는다.</summary>
public sealed class MediaSource : MetricSource<MediaInfo>
{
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
            return MediaInfo.None;
        }

        var properties = await session.TryGetMediaPropertiesAsync().AsTask(cancellationToken).ConfigureAwait(false);
        var playing = session.GetPlaybackInfo()?.PlaybackStatus
            == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        return new MediaInfo(properties?.Title ?? "", properties?.Artist ?? "", playing);
    }
}
