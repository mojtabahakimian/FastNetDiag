using System.Diagnostics;
using System.Net;
using FastNetDiag.Models;

namespace FastNetDiag.Checks;

internal sealed class DnsResolutionCheck(string domain) : DiagnosticCheck("dns", "اینترنت", "پاسخ DNS", true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        var addresses = await Dns.GetHostAddressesAsync(domain, token).WaitAsync(token).ConfigureAwait(false);
        return addresses.Length == 0
            ? Result(DiagnosticStatus.Error, "سامانهٔ DNS نشانی‌ای برنگرداند.", domain)
            : Result(DiagnosticStatus.Success, "نام دامنه به نشانی IP تبدیل شد.",
                $"{domain}: {string.Join(", ", addresses.AsEnumerable())}", timer.Elapsed.TotalMilliseconds);
    }
}
