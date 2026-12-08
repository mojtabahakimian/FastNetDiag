using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using FastNetDiag.Analysis;
using FastNetDiag.Checks;
using FastNetDiag.Models;

internal static class DiagnosticChecksTests
{
    public static async Task<int> RunAsync()
    {
        var config = new AppConfig { NcsiUrl = "http://127.0.0.1/check" };
        var unavailable = await CheckNcsiAsync(config, HttpStatusCode.ServiceUnavailable);
        var redirect = await CheckNcsiAsync(config, HttpStatusCode.Redirect, new Uri("/login", UriKind.Relative));
        var redirectWithoutLocation = await CheckNcsiAsync(config, HttpStatusCode.Redirect);
        var seeOtherWithoutLocation = await CheckNcsiAsync(config, HttpStatusCode.SeeOther);
        var notModified = await CheckNcsiAsync(config, HttpStatusCode.NotModified);
        var auth = await CheckNcsiAsync(config, HttpStatusCode.NetworkAuthenticationRequired);
        var expected = await CheckNcsiAsync(config, HttpStatusCode.OK, body: config.ExpectedNcsiBody);
        var unexpected = await CheckNcsiAsync(config, HttpStatusCode.OK, body: "<html>Sign in</html>");

        var failed = 0;
        if (unavailable.Status != DiagnosticStatus.Warning || SuggestsPortal(unavailable, config))
        {
            Console.Error.WriteLine("FAIL NCSI: HTTP 503 must warn without recommending network sign-in.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS NCSI: HTTP 503 warns without recommending network sign-in.");
        }

        if (!SuggestsPortal(redirect, config) || !SuggestsPortal(auth, config) ||
            !SuggestsPortal(unexpected, config) || expected.Status != DiagnosticStatus.Success ||
            SuggestsPortal(expected, config))
        {
            Console.Error.WriteLine("FAIL NCSI: expected response, redirect, authentication, or replacement body misclassified.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS NCSI: expected response, redirect, authentication, and replacement body classified.");
        }

        if (!SuggestsPortal(redirectWithoutLocation, config) || !SuggestsPortal(seeOtherWithoutLocation, config) ||
            SuggestsPortal(notModified, config))
        {
            Console.Error.WriteLine("FAIL NCSI: redirects without Location or HTTP 304 were misclassified.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS NCSI: HTTP 302 and 303 without Location suggest sign-in, while HTTP 304 does not.");
        }

        const int gatewayTimeoutMs = 100;
        await new GatewayPingCheck(IPAddress.Loopback, 500).RunAsync(500, CancellationToken.None);
        var gateway = await new GatewayPingCheck(IPAddress.Loopback, gatewayTimeoutMs)
            .RunAsync(gatewayTimeoutMs, CancellationToken.None);
        if (gateway.Status != DiagnosticStatus.Success || gateway.PacketLossPercent != 0)
        {
            Console.Error.WriteLine($"FAIL gateway: healthy loopback did not produce four replies at {gatewayTimeoutMs} ms (status: {gateway.Status}).");
            failed++;
        }
        else
        {
            Console.WriteLine($"PASS gateway: healthy loopback produced four replies at {gatewayTimeoutMs} ms.");
        }

        var timedOutGateway = new DiagnosticResult("gateway", "شبکهٔ محلی", "پاسخ دروازه",
            DiagnosticStatus.Error, "پاسخی در مهلت آزمون دریافت نشد.", ExceptionType: nameof(TimeoutException));
        var gatewayTimeoutVerdict = AnalyzeSnapshot(config, ProxyState.Empty, [
            new("adapters", "", "", DiagnosticStatus.Success, ""),
            timedOutGateway
        ], physicalAdapter: true);
        if (gatewayTimeoutVerdict.Status != VerdictStatus.Critical ||
            !gatewayTimeoutVerdict.Fixes.Any(fix => fix.ActionId == "network"))
        {
            Console.Error.WriteLine("FAIL root cause: gateway timeout without PacketLossPercent did not report unreachable gateway.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS root cause: gateway timeout without PacketLossPercent still diagnoses unreachable gateway.");
        }

        DiagnosticResult[] unavailablePublicProbes = [
            new("adapters", "", "", DiagnosticStatus.Success, ""),
            new("gateway", "", "", DiagnosticStatus.Success, ""),
            new("internet", "", "", DiagnosticStatus.Error, ""),
            new("http", "", "", DiagnosticStatus.Error, ""),
            new("ncsi", "", "", DiagnosticStatus.Error, "")
        ];
        var limited = AnalyzeSnapshot(config, ProxyState.Empty, [
            ..unavailablePublicProbes,
            new("internal", "سرویس دمو", "", DiagnosticStatus.Success, "")
        ], physicalAdapter: true);
        var publicOnly = AnalyzeSnapshot(config, ProxyState.Empty, unavailablePublicProbes, physicalAdapter: true);
        if (limited.Status != VerdictStatus.Warning || !limited.Fixes.Any(fix => fix.ActionId == "technical") ||
            publicOnly.Status != VerdictStatus.Critical)
        {
            Console.Error.WriteLine("FAIL root cause: a reachable demo should be distinguished from a public-probe failure alone.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS root cause: public probes failed while the demo remained reachable.");
        }

        using var liveProxy = new TcpListener(IPAddress.Loopback, 0);
        liveProxy.Start();
        var livePort = ((IPEndPoint)liveProxy.LocalEndpoint).Port;
        using var deadProxy = new TcpListener(IPAddress.Loopback, 0);
        deadProxy.Start();
        var deadPort = ((IPEndPoint)deadProxy.LocalEndpoint).Port;
        deadProxy.Stop();

        var partialProxyState = new ProxyState(true, false, false,
            [new("WinINET (http)", "127.0.0.1", livePort), new("WinINET (https)", "127.0.0.1", deadPort)], [], []);
        var partialProxyResult = await new ProxyCheck(partialProxyState, 1000).RunAsync(1000, CancellationToken.None);
        var partialProxyVerdict = AnalyzeSnapshot(config, partialProxyState, [
            new("adapters", "", "", DiagnosticStatus.Success, ""),
            new("gateway", "", "", DiagnosticStatus.Success, ""),
            new("internet", "", "", DiagnosticStatus.Error, ""),
            new("http", "", "", DiagnosticStatus.Error, ""),
            new("ncsi", "", "", DiagnosticStatus.Error, ""),
            partialProxyResult
        ], physicalAdapter: true);
        if (partialProxyResult.Status != DiagnosticStatus.Warning ||
            !partialProxyVerdict.Fixes.Any(fix => fix.ActionId == "proxy-off"))
        {
            Console.Error.WriteLine("FAIL proxy: partial proxy failure was not diagnosed as a proxy issue.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS proxy: partial proxy failure is classified and offers disabling manual proxy.");
        }

        var envOnlyProxyState = new ProxyState(false, false, false,
            [new("HTTP_PROXY", "127.0.0.1", deadPort)], [], ["HTTP_PROXY"]);
        var envOnlyProxyResult = await new ProxyCheck(envOnlyProxyState, 1000).RunAsync(1000, CancellationToken.None);
        if (envOnlyProxyResult.Status != DiagnosticStatus.Error ||
            envOnlyProxyResult.RecommendedActionIds?.Contains("proxy-off") == true)
        {
            Console.Error.WriteLine("FAIL proxy: failed environment proxy unexpectedly recommended WinINET proxy-off.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS proxy: failed environment proxy does not recommend disabling WinINET.");
        }

        if ((config with { HttpUrl = "http://example.com:0" }).Validate().Count == 0 ||
            (config with { NcsiUrl = "http://example.com:0" }).Validate().Count == 0 ||
            (config with { InternalApiUrl = "http://example.com:0" }).Validate().Count == 0)
        {
            Console.Error.WriteLine("FAIL config: port 0 URL was accepted by validation.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS config: port 0 URL is rejected by validation.");
        }

        return failed;
    }

    private static RootCauseResult AnalyzeSnapshot(AppConfig config, ProxyState proxy,
        IReadOnlyList<DiagnosticResult> results, bool physicalAdapter = false)
    {
        AdapterSummary[] adapters = physicalAdapter
            ? [new("eth0", "Ethernet", "Ethernet", NetworkInterfaceType.Ethernet, true, false,
                [IPAddress.Parse("192.168.1.50")], [IPAddress.Parse("192.168.1.1")], [IPAddress.Parse("192.168.1.1")])]
            : [];
        var snapshot = new DiagnosticSnapshot(DateTimeOffset.Now, 0, 0, 0, config, PrivilegeState.Standard,
            adapters, proxy, new VpnState(false, false), "", results, null);
        return new RootCauseAnalyzer().Analyze(snapshot);
    }

    private static async Task<DiagnosticResult> CheckNcsiAsync(AppConfig config, HttpStatusCode status,
        Uri? location = null, string body = "")
    {
        using var client = new HttpClient(new StaticResponseHandler(status, location, body));
        return await new NcsiCaptivePortalCheck(config, client).RunAsync(1000, CancellationToken.None);
    }

    private static bool SuggestsPortal(DiagnosticResult result, AppConfig config)
    {
        var snapshot = new DiagnosticSnapshot(DateTimeOffset.Now, 0, 0, 0, config, PrivilegeState.Standard,
            [], ProxyState.Empty, new VpnState(false, false), "", [
                new("adapters", "", "", DiagnosticStatus.Success, ""),
                new("internet", "", "", DiagnosticStatus.Success, ""),
                new("dns", "", "", DiagnosticStatus.Success, ""),
                new("http", "", "", DiagnosticStatus.Success, ""),
                result
            ], null);
        return new RootCauseAnalyzer().Analyze(snapshot).Fixes.Any(fix => fix.ActionId == "portal");
    }

    private sealed class StaticResponseHandler(HttpStatusCode status, Uri? location, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
            response.Headers.Location = location;
            return Task.FromResult(response);
        }
    }
}
