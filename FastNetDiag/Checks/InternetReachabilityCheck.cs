using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

internal sealed class InternetReachabilityCheck(string[] addresses, int timeoutMs)
    : DiagnosticCheck("internet", Strings.CategoryInternet, Strings.T("دسترسی با IP", "IP Reachability"), true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        var results = await Task.WhenAll(addresses.Distinct().Select(address => ProbeAddressAsync(address, token)))
            .ConfigureAwait(false);
        var available = results.Where(result => result.Latency.HasValue).ToArray();
        var details = string.Join(Environment.NewLine, results.Select(result => result.Details));
        if (available.Length == 0)
            return Result(DiagnosticStatus.Error, Strings.T("هیچ مقصد آزمون اینترنت پاسخ نداد.", "No internet test endpoint responded."), details);

        var latency = available.Min(result => result.Latency!.Value);
        return Result(latency >= 300 ? DiagnosticStatus.Warning : DiagnosticStatus.Success,
            Strings.T("دسترسی به دست‌کم یک مقصد اینترنتی برقرار است.", "At least one internet endpoint is reachable."), details, latency);
    }

    private async Task<(double? Latency, string Details)> ProbeAddressAsync(string address, CancellationToken token)
    {
        string icmp;
        var icmpTimeoutMs = Math.Clamp(timeoutMs / 3, 30, 400);
        using (var icmpTimeout = CancellationTokenSource.CreateLinkedTokenSource(token))
        using (var ping = new Ping())
        {
            icmpTimeout.CancelAfter(icmpTimeoutMs);
            try
            {
                var reply = await ping.SendPingAsync(IPAddress.Parse(address),
                    TimeSpan.FromMilliseconds(icmpTimeoutMs), cancellationToken: icmpTimeout.Token)
                    .WaitAsync(icmpTimeout.Token)
                    .ConfigureAwait(false);
                if (reply.Status == IPStatus.Success)
                    return (reply.RoundtripTime, $"{address}  ICMP {reply.RoundtripTime} ms");
                icmp = reply.Status.ToString();
            }
            catch (PingException exception)
            {
                icmp = exception.GetType().Name;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                icmp = nameof(IPStatus.TimedOut);
            }
        }

        using var tcpTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        tcpTimeout.CancelAfter(Math.Max(35, timeoutMs / 2));
        try
        {
            var latency = await ConnectAsync(address, 443, tcpTimeout.Token).ConfigureAwait(false);
            return (latency, $"{address}  ICMP {icmp} / TCP 443 {latency:0.#} ms");
        }
        catch (Exception exception) when (exception is SocketException || exception is OperationCanceledException && !token.IsCancellationRequested)
        {
            return (null, $"{address}  ICMP {icmp} / TCP 443 {exception.Message}");
        }
    }
}
