using System.Net;
using System.Net.Http;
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

        return failed;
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
