using System.Diagnostics;

namespace FastNetDiag.Remediation;

public sealed class OpenCaptivePortalAction(Uri url) : IRemediationAction
{
    public Task<string> ExecuteAsync(CancellationToken token) => Task.Run(() =>
    {
        if (!url.IsAbsoluteUri || url.Scheme is not ("http" or "https") || url.UserInfo.Length > 0)
            throw new ArgumentException("Invalid portal URL.");
        using var process = Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true });
        return "صفحهٔ ورود در مرورگر باز شد.";
    }, token);
}
