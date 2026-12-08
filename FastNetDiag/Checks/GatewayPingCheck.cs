using System.Net;
using System.Net.NetworkInformation;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

internal sealed class GatewayPingCheck(IPAddress? gateway, int budgetMs)
    : DiagnosticCheck("gateway", Strings.CategoryLocal, Strings.T("پاسخ دروازه", "Gateway Ping"), true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        if (gateway is null)
            return Result(DiagnosticStatus.Skipped, Strings.T("دروازه‌ای برای آزمون پیدا نشد.", "No gateway found to test."));

        var spacingMs = Math.Min(35, budgetMs / 14);
        var sampleTimeout = TimeSpan.FromMilliseconds(Math.Max(20, budgetMs / 2));
        using var sampleBudget = CancellationTokenSource.CreateLinkedTokenSource(token);
        sampleBudget.CancelAfter(Math.Max(25, budgetMs * 4 / 5));
        var samples = await Task.WhenAll(Enumerable.Range(0, 4)
                .Select(index => SampleAsync(gateway, index * spacingMs, sampleTimeout, sampleBudget.Token, token)))
            .ConfigureAwait(false);
        var received = samples.Where(value => value.HasValue).Select(value => (double)value!.Value).ToArray();
        var loss = 100 - received.Length * 25;
        if (received.Length == 0)
            return Result(DiagnosticStatus.Error, Strings.T("دروازه به پینگ پاسخ نداد.", "Gateway did not respond to ping."), gateway.ToString(), loss: loss);

        var jitter = received.Length < 2 ? (double?)null :
            received.Zip(received.Skip(1), (a, b) => Math.Abs(a - b)).Average();
        var latency = received.Average();
        var degraded = loss > 0 || latency >= 100 || jitter >= 40;
        return Result(degraded ? DiagnosticStatus.Warning : DiagnosticStatus.Success,
            degraded
                ? Strings.T("پاسخ دروازه کند یا ناپایدار است.", "Gateway response is slow or unstable.")
                : Strings.T("دروازه پاسخ می‌دهد.", "Gateway is responding."),
            gateway.ToString(), latency, jitter, loss);
    }

    private static async Task<long?> SampleAsync(IPAddress gateway, int delayMs, TimeSpan timeout,
        CancellationToken sampleToken, CancellationToken outerToken)
    {
        try
        {
            await Task.Delay(delayMs, sampleToken).ConfigureAwait(false);
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(gateway, timeout, cancellationToken: sampleToken)
                .WaitAsync(sampleToken)
                .ConfigureAwait(false);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        }
        catch (PingException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!outerToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
