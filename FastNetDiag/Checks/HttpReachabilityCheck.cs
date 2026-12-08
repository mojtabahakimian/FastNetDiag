using System.Diagnostics;
using System.Net.Http;
using FastNetDiag.Models;

namespace FastNetDiag.Checks;

internal sealed class HttpReachabilityCheck(string id, string name, string? url, HttpClient client)
    : DiagnosticCheck(id, id == "internal" ? "سرویس دمو" : "اینترنت", name, true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(url))
            return Result(DiagnosticStatus.Skipped, "نشانی وب داخلی تنظیم نشده است.");

        var timer = Stopwatch.StartNew();
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        var code = (int)response.StatusCode;
        var detail = $"{url}  HTTP {code}";
        return code < 400
            ? Result(DiagnosticStatus.Success, "پاسخ وب دریافت شد.", detail, timer.Elapsed.TotalMilliseconds)
            : Result(code >= 500 || code == 407 ? DiagnosticStatus.Error : DiagnosticStatus.Warning,
                "وب‌سرور کد خطا برگرداند.", detail, timer.Elapsed.TotalMilliseconds);
    }
}
