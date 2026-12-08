using System.Net;
using System.Net.NetworkInformation;

namespace FastNetDiag.Models;

public sealed record AdapterSummary(
    string Id, string Name, string Description, NetworkInterfaceType Type, bool IsUp, bool IsTunnel,
    IPAddress[] Addresses, IPAddress[] Gateways, IPAddress[] DnsServers)
{
    public bool HasApipa => Addresses.Any(address => address.GetAddressBytes() is [169, 254, _, _]);
    public bool HasRoutableAddress => Addresses.Any(address =>
        !address.IsIPv6LinkLocal && !IPAddress.IsLoopback(address) &&
        address.GetAddressBytes() is not [169, 254, _, _] &&
        !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any));
}

public sealed record ProxyEndpoint(string Source, string Host, int Port);
public sealed record ProxyState(bool WindowsEnabled, bool AutoDetect, bool HasScript,
    IReadOnlyList<ProxyEndpoint> Endpoints, IReadOnlyList<string> InvalidSources,
    IReadOnlyList<string> EnvironmentSources)
{
    public static ProxyState Empty { get; } = new(false, false, false, [], [], []);
}

public sealed record VpnState(bool Active, bool HasDefaultGateway);
public sealed record DiagnosticSnapshot(DateTimeOffset Timestamp, double TotalElapsedMs, double Stage1ElapsedMs,
    double Stage2ElapsedMs, AppConfig Config, PrivilegeState Privilege,
    IReadOnlyList<AdapterSummary> Adapters, ProxyState Proxy, VpnState Vpn, string Firewall,
    IReadOnlyList<DiagnosticResult> Results, RootCauseResult? RootCause)
{
    public AdapterSummary? PrimaryPhysicalAdapter => Adapters.FirstOrDefault(adapter =>
        adapter.IsUp && !adapter.IsTunnel && adapter.HasRoutableAddress && adapter.Gateways.Length > 0)
        ?? Adapters.FirstOrDefault(adapter => adapter.IsUp && !adapter.IsTunnel && adapter.Gateways.Length > 0)
        ?? Adapters.FirstOrDefault(adapter => adapter.IsUp && !adapter.IsTunnel);
}
