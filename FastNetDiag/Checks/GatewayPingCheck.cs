using System.Net;
using System.Net.NetworkInformation;
using FastNetDiag.Models;

namespace FastNetDiag.Checks;

internal sealed class GatewayPingCheck(IPAddress? gateway, int budgetMs)
    : DiagnosticCheck("gateway", "شبکهٔ محلی", "پاسخ دروازه", true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        if (gateway is null)
            return Result(DiagnosticStatus.Skipped, "دروازه‌ای برای آزمون پیدا نشد.");

        var spacingMs = Math.Min(50, budgetMs / 10);
        var sampleTimeout = TimeSpan.FromMilliseconds(budgetMs * 3 / 5);
        var samples = await Task.WhenAll(Enumerable.Range(0, 4)
                .Select(index => SampleAsync(gateway, index * spacingMs, sampleTimeout, token)))
            .ConfigureAwait(false);
        var received = samples.Where(value => value.HasValue).Select(value => (double)value!.Value).ToArray();
        var loss = 100 - received.Length * 25;
        if (received.Length == 0)
            return Result(DiagnosticStatus.Error, "دروازه به پینگ پاسخ نداد.", gateway.ToString(), loss: loss);

        var jitter = received.Length < 2 ? (double?)null :
            received.Zip(received.Skip(1), (a, b) => Math.Abs(a - b)).Average();
        var latency = received.Average();
        var degraded = loss > 0 || latency >= 100 || jitter >= 40;
        return Result(degraded ? DiagnosticStatus.Warning : DiagnosticStatus.Success,
            degraded ? "پاسخ دروازه کند یا ناپایدار است." : "دروازه پاسخ می‌دهد.",
            gateway.ToString(), latency, jitter, loss);
    }

    private static async Task<long?> SampleAsync(IPAddress gateway, int delayMs, TimeSpan timeout, CancellationToken token)
    {
        await Task.Delay(delayMs, token).ConfigureAwait(false);
        using var ping = new Ping();
        try
        {
            var reply = await ping.SendPingAsync(gateway, timeout, cancellationToken: token)
                .ConfigureAwait(false);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        }
        catch (PingException)
        {
            return null;
        }
    }
}
