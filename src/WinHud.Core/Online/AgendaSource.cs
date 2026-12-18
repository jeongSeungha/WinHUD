using WinHud.Core.Metrics;

namespace WinHud.Core.Online;

/// <summary>
/// 일정 주소에서 오늘 일정을 받아 저장소에 넣는다. 받기와 해석은 CalendarClient가 한다.
/// 주소는 비밀이다. 이 클래스는 주소를 로그나 예외 메시지에 넣지 않는다.
/// </summary>
public sealed class AgendaSource : MetricSource<IReadOnlyList<AgendaItem>>
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(10);

    private readonly CalendarClient _client;
    private readonly Uri _address;
    private readonly TimeZoneInfo _zone;
    private readonly TimeProvider _time;

    public AgendaSource(CalendarClient client, Uri address, TimeZoneInfo zone, SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Agenda, PollInterval, store, time)
    {
        _client = client;
        _address = address;
        _zone = zone;
        _time = time;
    }

    protected override Task<IReadOnlyList<AgendaItem>> ReadAsync(CancellationToken cancellationToken)
    {
        // "오늘"은 받는 순간에 화면의 시간대에서 본 날짜다. 자정이 지나면 다음 조회부터 새 날짜의 일정을 받는다.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _zone).DateTime);
        return _client.FetchDayAsync(_address, today, _zone, cancellationToken);
    }
}
