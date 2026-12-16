using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>인터넷으로 나가는 네트워크 인터페이스의 상태, IPv4 주소, 속도를 읽는다.</summary>
public sealed class NetworkSource : MetricSource<NetworkState>, IDisposable
{
    private readonly ByteRate _rate;
    private volatile bool _stale = true;
    private NetworkInterface? _interface;
    private InterfaceInfo? _info;

    public NetworkSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Network, TimeSpan.FromSeconds(1), store, time)
    {
        _rate = new ByteRate(time);
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
    }

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
    }

    protected override Task<NetworkState> ReadAsync(CancellationToken cancellationToken)
    {
        if (_stale)
        {
            // 고르는 도중에 또 바뀌면 다음 번에 다시 고르도록 먼저 내려 둔다.
            _stale = false;
            Select();
        }

        if (_interface is null || _info is null)
        {
            return Task.FromResult(NetworkState.Disconnected);
        }

        try
        {
            var statistics = _interface.GetIPStatistics();
            var (down, up) = _rate.Next(_info.Id, statistics.BytesReceived, statistics.BytesSent);
            return Task.FromResult(new NetworkState(true, _info.Name, _info.Address, down, up));
        }
        catch (NetworkInformationException)
        {
            // 인터페이스가 사라졌다. 다음 번에 다시 고른다.
            _stale = true;
            throw;
        }
    }

    internal static InterfaceInfo Describe(NetworkInterface candidate)
    {
        var properties = candidate.GetIPProperties();
        var address = properties.UnicastAddresses
            .Select(unicast => unicast.Address)
            .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork);
        var hasGateway = properties.GatewayAddresses
            .Any(gateway => !gateway.Address.Equals(IPAddress.Any) && !gateway.Address.Equals(IPAddress.IPv6Any));
        return new InterfaceInfo(
            candidate.Id,
            candidate.Name,
            candidate.OperationalStatus == OperationalStatus.Up,
            candidate.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel,
            hasGateway,
            address?.ToString() ?? "");
    }

    private void OnNetworkChanged(object? sender, EventArgs e) => _stale = true;

    private void Select()
    {
        _interface = null;
        _info = null;
        var byId = new Dictionary<string, NetworkInterface>();
        var infos = new List<InterfaceInfo>();
        foreach (var candidate in NetworkInterface.GetAllNetworkInterfaces())
        {
            var info = Describe(candidate);
            byId[info.Id] = candidate;
            infos.Add(info);
        }

        if (NetworkPicker.Pick(infos) is { } picked)
        {
            _info = picked;
            _interface = byId[picked.Id];
        }
    }
}
