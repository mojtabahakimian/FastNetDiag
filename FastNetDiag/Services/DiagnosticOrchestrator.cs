using System.Diagnostics;
using System.Net.Sockets;
using FastNetDiag.Analysis;
using FastNetDiag.Checks;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Services;

public sealed class DiagnosticOrchestrator(IAdapterInventory inventory, HttpClientProvider clients, RootCauseAnalyzer analyzer)
{
    public Task<DiagnosticSnapshot> RunAsync(AppConfig config, PrivilegeState privilege, CancellationToken token) =>
        Task.Run(() => RunOnWorkerAsync(config, privilege, token), token);

    private async Task<DiagnosticSnapshot> RunOnWorkerAsync(AppConfig config, PrivilegeState privilege, CancellationToken token)
    {
        var start = DateTimeOffset.Now;
        var clock = Stopwatch.StartNew();
        var adaptersTask = ReadLocalAsync("adapters", Strings.T("رابط‌های شبکه", "Network Adapters"), ct => inventory.GetAdapters(ct), token);
        var proxyTask = ReadLocalAsync("proxy-config", Strings.T("تنظیمات پراکسی", "Proxy Settings"), _ => ProxyCheck.Read(), token);
        var firewallTask = new FirewallStatusCheck().RunAsync(450, token);
        var (adapterInfo, adapterResult) = await adaptersTask.ConfigureAwait(false);
        var (proxyInfo, proxyResult) = await proxyTask.ConfigureAwait(false);
        var firewall = await firewallTask.ConfigureAwait(false);
        token.ThrowIfCancellationRequested();

        var adapters = adapterInfo ?? [];
        var proxy = proxyInfo ?? ProxyState.Empty;
        var vpn = VpnHeuristicCheck.Read(adapters);
        var preliminary = new DiagnosticSnapshot(start, 0, clock.Elapsed.TotalMilliseconds, 0, config, privilege,
            adapters, proxy, vpn, firewall.Status == DiagnosticStatus.Success ? firewall.SimpleSummary : Strings.Unknown, [], null);
        var primary = preliminary.PrimaryPhysicalAdapter;
        var gateway = primary?.Gateways.OrderBy(address => address.AddressFamily != AddressFamily.InterNetwork).FirstOrDefault();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(config.TotalProbeBudgetMs);
        var localElapsed = clock.Elapsed.TotalMilliseconds;
        var timeout = Math.Min(config.TimeoutMs, config.TotalProbeBudgetMs);
        var gatewayTimeout = Math.Min(timeout, 500);
        var tasks = new List<Task<DiagnosticResult>>
        {
            new GatewayPingCheck(gateway, gatewayTimeout).RunAsync(gatewayTimeout, budget.Token),
            new InternetReachabilityCheck(config.ExternalPingIps, timeout).RunAsync(timeout, budget.Token),
            new DnsResolutionCheck(config.DnsTestDomain).RunAsync(timeout, budget.Token),
            new HttpReachabilityCheck("http", Strings.T("دسترسی وب عمومی", "Public Web Access"), config.HttpUrl, clients.System).RunAsync(timeout, budget.Token),
            new NcsiCaptivePortalCheck(config, clients.Direct).RunAsync(timeout, budget.Token),
            new HttpReachabilityCheck("internal", Strings.T("دسترسی وب داخلی", "Internal Web Access"), config.InternalApiUrl, clients.System).RunAsync(timeout, budget.Token),
            new ProxyCheck(proxy, timeout).RunAsync(timeout, budget.Token)
        };
        tasks.AddRange(config.TcpPorts.Distinct().Select(port =>
            new TargetPortCheck(config.TargetHost, port).RunAsync(timeout, budget.Token)));

        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var total = clock.Elapsed.TotalMilliseconds;
        var snapshot = preliminary with
        {
            TotalElapsedMs = total,
            Stage1ElapsedMs = localElapsed,
            Stage2ElapsedMs = total - localElapsed,
            Results = [adapterResult, proxyResult, firewall, .. results]
        };
        return snapshot with { RootCause = analyzer.Analyze(snapshot) };
    }

    private static async Task<(T? Value, DiagnosticResult Result)> ReadLocalAsync<T>(string id, string name,
        Func<CancellationToken, T> read, CancellationToken token) where T : class
    {
        var started = DateTimeOffset.Now;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(575);
        var work = Task.Run<(T? Value, Exception? Error)>(() =>
        {
            try { return (read(timeout.Token), null); }
            catch (Exception exception) { return (null, exception); }
        }, timeout.Token);
        try
        {
            var (value, error) = await work.WaitAsync(timeout.Token).ConfigureAwait(false);
            return (value, new DiagnosticResult(id, Strings.CategoryLocal, name,
                error is null ? DiagnosticStatus.Success : DiagnosticStatus.Error,
                error is null
                    ? Strings.T("وضعیت محلی خوانده شد.", "Local state read.")
                    : Strings.T("خواندن وضعیت محلی ممکن نبود.", "Could not read local state."),
                error?.ToString() ?? "", StartedAt: started, CompletedAt: DateTimeOffset.Now,
                ExceptionType: error?.GetType().Name, IsPrivacySensitive: true));
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return (null, new DiagnosticResult(id, Strings.CategoryLocal, name, DiagnosticStatus.Error,
                Strings.T("مهلت خواندن وضعیت محلی پایان یافت.", "Local state inspection timed out."), StartedAt: started, CompletedAt: DateTimeOffset.Now));
        }
    }
}
