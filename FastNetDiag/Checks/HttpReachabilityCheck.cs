using System.Diagnostics;
using System.Net.Http;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

internal sealed class HttpReachabilityCheck(string id, string name, string? url, HttpClient client)
    : DiagnosticCheck(id, id == "internal" ? Strings.CategoryDemo : Strings.CategoryInternet, name, true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(url))
            return Result(DiagnosticStatus.Skipped, Strings.T("نشانی وب داخلی تنظیم نشده است.", "Internal web URL is not configured."));

        var timer = Stopwatch.StartNew();
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        var code = (int)response.StatusCode;
        var detail = $"{url}  HTTP {code}";
        return code < 400
            ? Result(DiagnosticStatus.Success, Strings.T("پاسخ وب دریافت شد.", "Web response received."), detail, timer.Elapsed.TotalMilliseconds)
            : Result(code >= 500 || code == 407 ? DiagnosticStatus.Error : DiagnosticStatus.Warning,
                Strings.T("وب‌سرور کد خطا برگرداند.", "Web server returned an error status."), detail, timer.Elapsed.TotalMilliseconds);
    }
}
