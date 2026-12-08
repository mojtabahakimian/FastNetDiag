using System.Diagnostics;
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
    public IReadOnlyList<AdapterSummary> GetAdapters(CancellationToken token) =>
        ReadAdapters(NetworkInterface.GetAllNetworkInterfaces(), ReadAdapter, token);

    internal static IReadOnlyList<AdapterSummary> ReadAdapters(IEnumerable<NetworkInterface> interfaces,
        Func<NetworkInterface, AdapterSummary> readAdapter, CancellationToken token)
    {
        var adapters = new List<AdapterSummary>();
        NetworkInformationException? readFailure = null;
        NetworkInformationException? activeReadFailure = null;
        foreach (var adapter in interfaces)
        {
            token.ThrowIfCancellationRequested();
            if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;

            try
            {
                adapters.Add(readAdapter(adapter));
            }
            catch (NetworkInformationException exception)
            {
                readFailure ??= exception;
                if (adapter.OperationalStatus == OperationalStatus.Up)
                    activeReadFailure ??= exception;
                Trace.TraceWarning("Could not read a network adapter's IP properties (error {0}).",
                    exception.NativeErrorCode);
            }
        }

        token.ThrowIfCancellationRequested();
        if (adapters.Count == 0 && readFailure is not null)
            throw new InvalidOperationException("No network adapter IP properties could be read.", readFailure);

        if (activeReadFailure is not null && !adapters.Any(adapter => adapter.IsUp && !adapter.IsTunnel))
            throw new InvalidOperationException("An active adapter could not be read and no active physical adapter was confirmed.",
                activeReadFailure);

        return adapters;
    }

    private static AdapterSummary ReadAdapter(NetworkInterface adapter)
    {
        var properties = adapter.GetIPProperties();
        var type = adapter.NetworkInterfaceType;
        return new(adapter.Id, adapter.Name, adapter.Description, type,
            adapter.OperationalStatus == OperationalStatus.Up,
            VpnHeuristicCheck.IsTunnel(type, adapter.Name, adapter.Description),
            properties.UnicastAddresses.Select(address => address.Address).ToArray(),
            properties.GatewayAddresses.Select(gateway => gateway.Address).Where(IsGateway).ToArray(),
            properties.DnsAddresses.ToArray());
    }

    private static bool IsGateway(IPAddress address) =>
        !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any);
}
