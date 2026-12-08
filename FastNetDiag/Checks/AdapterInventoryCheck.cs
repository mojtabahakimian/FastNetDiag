using System.Net;
using System.Net.NetworkInformation;
using FastNetDiag.Models;

namespace FastNetDiag.Checks;

public interface IAdapterInventory
{
    IReadOnlyList<AdapterSummary> GetAdapters(CancellationToken token);
}

public sealed class AdapterInventoryCheck : IAdapterInventory
{
    public IReadOnlyList<AdapterSummary> GetAdapters(CancellationToken token)
    {
        var adapters = new List<AdapterSummary>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            token.ThrowIfCancellationRequested();
            if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;

            var properties = adapter.GetIPProperties();
            var type = adapter.NetworkInterfaceType;
            adapters.Add(new(adapter.Id, adapter.Name, adapter.Description, type,
                adapter.OperationalStatus == OperationalStatus.Up,
                VpnHeuristicCheck.IsTunnel(type, adapter.Name, adapter.Description),
                properties.UnicastAddresses.Select(address => address.Address).ToArray(),
                properties.GatewayAddresses.Select(gateway => gateway.Address).Where(IsGateway).ToArray(),
                properties.DnsAddresses.ToArray()));
        }
        return adapters;
    }

    private static bool IsGateway(IPAddress address) =>
        !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any);
}
