namespace WinHud.Sources.Windows.Tests;

public class NetworkPickerTests
{
    private static readonly InterfaceInfo Loopback = new("lo", "Loopback", true, true, false, "127.0.0.1");
    private static readonly InterfaceInfo VirtualSwitch = new("vs", "vEthernet (Default Switch)", true, false, false, "172.20.0.1");
    private static readonly InterfaceInfo Ethernet = new("eth", "이더넷", true, false, true, "192.168.0.10");

    [Fact]
    public void Picks_the_connected_interface_with_a_gateway()
    {
        var picked = NetworkPicker.Pick(new[] { Loopback, VirtualSwitch, Ethernet });

        Assert.Equal("eth", picked?.Id);
    }

    [Fact]
    public void Nothing_is_picked_when_no_interface_has_a_gateway()
    {
        Assert.Null(NetworkPicker.Pick(new[] { Loopback, VirtualSwitch }));
    }

    [Fact]
    public void An_interface_that_is_down_is_skipped()
    {
        var unplugged = Ethernet with { IsUp = false };

        Assert.Null(NetworkPicker.Pick(new[] { unplugged }));
    }

    [Fact]
    public void An_interface_without_an_ipv4_address_is_skipped()
    {
        var noAddress = Ethernet with { Address = "" };

        Assert.Null(NetworkPicker.Pick(new[] { noAddress }));
    }
}
