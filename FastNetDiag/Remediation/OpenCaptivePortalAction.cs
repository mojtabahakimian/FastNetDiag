using System.Diagnostics;
using FastNetDiag.Resources;

namespace FastNetDiag.Remediation;

public sealed class OpenCaptivePortalAction(Uri url) : IRemediationAction
{
    public Task<string> ExecuteAsync(CancellationToken token) => Task.Run(() =>
    {
        if (!url.IsAbsoluteUri || url.Scheme is not ("http" or "https") || url.UserInfo.Length > 0)
            throw new ArgumentException("Invalid portal URL.");
        using var process = Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true });
        return Strings.T("صفحهٔ ورود در مرورگر باز شد.", "Captive portal page opened in browser.");
    }, token);
}
