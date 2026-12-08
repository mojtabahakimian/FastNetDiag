using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

internal sealed class NcsiCaptivePortalCheck(AppConfig config, HttpClient client)
    : DiagnosticCheck("ncsi", Strings.CategoryInternet, Strings.T("صفحهٔ ورود شبکه", "Captive Portal"), true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        using var response = await client.GetAsync(config.NcsiUrl, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        var details = $"{config.NcsiUrl}  HTTP {(int)response.StatusCode}";
        if (response.StatusCode != HttpStatusCode.OK)
        {
            var signIn = response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Redirect or
                HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect or
                HttpStatusCode.NetworkAuthenticationRequired;
            return Result(DiagnosticStatus.Warning, Strings.T("پاسخ آزمون ورود به شبکه غیرمنتظره بود.", "Unexpected captive portal probe response."), details,
                timer.Elapsed.TotalMilliseconds, actions: signIn ? ["portal"] : null);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[8193];
        var count = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, token)
            .ConfigureAwait(false);
        var matches = count < buffer.Length &&
            Encoding.UTF8.GetString(buffer, 0, count).Trim('\uFEFF', ' ', '\t', '\r', '\n') == config.ExpectedNcsiBody.Trim();
        return matches
            ? Result(DiagnosticStatus.Success, Strings.T("پاسخ آزمون ورود به شبکه مطابق انتظار بود.", "Captive portal probe matched expected response."), details, timer.Elapsed.TotalMilliseconds)
            : Result(DiagnosticStatus.Warning, Strings.T("شبکه ممکن است صفحهٔ ورود را به‌جای پاسخ آزمون نمایش دهد.", "Network may be serving a sign-in page instead of the probe response."),
                details, timer.Elapsed.TotalMilliseconds, actions: ["portal"]);
    }
}
