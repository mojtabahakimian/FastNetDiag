using System.Net.NetworkInformation;
using FastNetDiag.Checks;
using FastNetDiag.Models;

internal static class AdapterInventoryTests
{
    public static int Run()
    {
        var broken = new TestAdapter();
        var healthy = new TestAdapter();
        var inactive = new TestAdapter(OperationalStatus.Down);
        var failure = new NetworkInformationException(50);
        var summary = new AdapterSummary("test", "test", "test", NetworkInterfaceType.Ethernet,
            true, false, [], [], []);

        AdapterSummary Read(NetworkInterface adapter) =>
            ReferenceEquals(adapter, broken)
                ? throw failure
                : summary with { IsUp = adapter.OperationalStatus == OperationalStatus.Up };

        try
        {
            var adapters = AdapterInventoryCheck.ReadAdapters([broken, healthy], Read, CancellationToken.None);
            if (adapters.Count != 1 || adapters[0] != summary)
            {
                Console.Error.WriteLine("FAIL adapter inventory: the healthy adapter was not preserved.");
                return 1;
            }
        }
        catch (NetworkInformationException)
        {
            Console.Error.WriteLine("FAIL adapter inventory: one adapter broke the whole snapshot.");
            return 1;
        }

        try
        {
            AdapterInventoryCheck.ReadAdapters([broken], Read, CancellationToken.None);
            Console.Error.WriteLine("FAIL adapter inventory: a complete read failure looked like an empty inventory.");
            return 1;
        }
        catch (InvalidOperationException exception) when (ReferenceEquals(exception.InnerException, failure))
        {
            Console.WriteLine("PASS adapter inventory: a complete read failure remains an error.");
        }

        try
        {
            AdapterInventoryCheck.ReadAdapters([broken, inactive], Read, CancellationToken.None);
            Console.Error.WriteLine("FAIL adapter inventory: an unreadable active adapter looked like an offline inventory.");
            return 1;
        }
        catch (InvalidOperationException exception) when (ReferenceEquals(exception.InnerException, failure))
        {
            Console.WriteLine("PASS adapter inventory: unreadable active adapter is not treated as offline.");
        }

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try
        {
            AdapterInventoryCheck.ReadAdapters([healthy], Read, cancelled.Token);
            Console.Error.WriteLine("FAIL adapter inventory: cancellation was ignored.");
            return 1;
        }
        catch (OperationCanceledException exception) when (exception.CancellationToken == cancelled.Token)
        {
            Console.WriteLine("PASS adapter inventory: partial failure and cancellation handled.");
            return 0;
        }
    }

    private sealed class TestAdapter(OperationalStatus status = OperationalStatus.Up) : NetworkInterface
    {
        public override NetworkInterfaceType NetworkInterfaceType => NetworkInterfaceType.Ethernet;
        public override OperationalStatus OperationalStatus => status;
    }
}
