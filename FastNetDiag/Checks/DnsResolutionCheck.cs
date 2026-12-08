using System.Diagnostics;
using System.Net;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

internal sealed class DnsResolutionCheck(string domain)
    : DiagnosticCheck("dns", Strings.CategoryInternet, Strings.T("پاسخ DNS", "DNS Resolution"), true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        var addresses = await Dns.GetHostAddressesAsync(domain, token).WaitAsync(token).ConfigureAwait(false);
        return addresses.Length == 0
            ? Result(DiagnosticStatus.Error, Strings.T("سامانهٔ DNS نشانی‌ای برنگرداند.", "DNS returned no addresses."), domain)
            : Result(DiagnosticStatus.Success, Strings.T("نام دامنه به نشانی IP تبدیل شد.", "Domain name resolved to an IP address."),
                $"{domain}: {string.Join(", ", addresses.AsEnumerable())}", timer.Elapsed.TotalMilliseconds);
    }
}
