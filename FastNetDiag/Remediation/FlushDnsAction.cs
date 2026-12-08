using FastNetDiag.Native;
using FastNetDiag.Resources;

namespace FastNetDiag.Remediation;

public sealed class FlushDnsAction : IRemediationAction
{
    public Task<string> ExecuteAsync(CancellationToken token) => Task.Run(() =>
    {
        NativeDns.Flush();
        return Strings.T("حافظهٔ نهان DNS پاک شد.", "DNS cache flushed.");
    }, token);
}
