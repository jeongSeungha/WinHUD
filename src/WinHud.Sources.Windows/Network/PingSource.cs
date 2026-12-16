using System.Net.NetworkInformation;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>설정한 주소로 내용 없는 핑을 보내 응답 시간(ms)을 잰다.</summary>
public sealed class PingSource : MetricSource<double>, IDisposable
{
    /// <summary>이 시간 안에 응답이 없으면 실패로 본다.</summary>
    public static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(2);

    private readonly Ping _ping = new();
    private readonly string _host;

    public PingSource(string host, SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Ping, TimeSpan.FromSeconds(5), store, time)
    {
        _host = host;
    }

    public void Dispose() => _ping.Dispose();

    protected override async Task<double> ReadAsync(CancellationToken cancellationToken)
    {
        var reply = await _ping.SendPingAsync(_host, ReplyTimeout, Array.Empty<byte>(), null, cancellationToken).ConfigureAwait(false);
        if (reply.Status != IPStatus.Success)
        {
            throw new IOException($"The ping was not answered: {reply.Status}.");
        }

        return reply.RoundtripTime;
    }
}
