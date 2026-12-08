using System.Net.NetworkInformation;
using FastNetDiag.Models;

namespace FastNetDiag.Checks;

public static class VpnHeuristicCheck
{
    private static readonly string[] TunnelTerms =
        ["vpn", "wireguard", "wintun", "openvpn", "anyconnect", "globalprotect", "tailscale", "tap-windows", "wan miniport"];

    public static bool IsTunnel(NetworkInterfaceType type, string name, string description) =>
        type is NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp ||
        TunnelTerms.Any(term => name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            description.Contains(term, StringComparison.OrdinalIgnoreCase));

    public static VpnState Read(IReadOnlyList<AdapterSummary> adapters)
    {
        var tunnels = adapters.Where(adapter => adapter.IsTunnel && adapter.IsUp && adapter.HasRoutableAddress).ToArray();
        return new(tunnels.Length > 0, tunnels.Any(adapter => adapter.Gateways.Length > 0));
    }
}
