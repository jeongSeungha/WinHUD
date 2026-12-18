namespace WinHud.Sources.Windows;

/// <summary>네트워크 인터페이스 하나에서 고르는 데 필요한 것만 뽑은 것. IsVirtual은 루프백이나 터널이라는 뜻이다.</summary>
internal sealed record InterfaceInfo(string Id, string Name, bool IsUp, bool IsVirtual, bool HasGateway, string Address);

internal static class NetworkPicker
{
    /// <summary>
    /// 인터넷으로 나가는 인터페이스를 고른다. 켜져 있고, 루프백이나 터널이 아니고, 게이트웨이와 IPv4 주소가 있는 첫 번째 것이다.
    /// 가상 스위치나 가상 머신용 어댑터는 게이트웨이가 없어서 걸러진다.
    /// </summary>
    public static InterfaceInfo? Pick(IEnumerable<InterfaceInfo> interfaces) =>
        interfaces.FirstOrDefault(candidate =>
            candidate.IsUp && !candidate.IsVirtual && candidate.HasGateway && candidate.Address.Length > 0);
}
