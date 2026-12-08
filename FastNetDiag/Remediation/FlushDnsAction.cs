using FastNetDiag.Native;

namespace FastNetDiag.Remediation;

public sealed class FlushDnsAction : IRemediationAction
{
    public Task<string> ExecuteAsync(CancellationToken token) => Task.Run(() =>
    {
        NativeDns.Flush();
        return "حافظهٔ نهان DNS پاک شد.";
    }, token);
}
