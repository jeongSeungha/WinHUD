using WinHud.Core.Metrics;
using WinHud.Core.Settings;

namespace WinHud.Core.Online;

/// <summary>
/// 설정의 좌표로 현재 날씨와 6시간 예보를 받아 저장소에 넣는다(06 문서 4절). 받기와 해석은 WeatherClient가 한다.
/// 접속하는 주소에 좌표가 들어 있다. 이 클래스는 주소와 좌표를 로그나 예외 메시지에 넣지 않는다.
/// </summary>
public sealed class WeatherSource : MetricSource<WeatherReport>
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(15);

    private readonly WeatherClient _client;
    private readonly WeatherLocation _location;

    public WeatherSource(WeatherClient client, WeatherLocation location, SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Weather, PollInterval, store, time)
    {
        _client = client;
        _location = location;
    }

    protected override Task<WeatherReport> ReadAsync(CancellationToken cancellationToken) =>
        _client.FetchAsync(_location.Latitude, _location.Longitude, cancellationToken);
}
