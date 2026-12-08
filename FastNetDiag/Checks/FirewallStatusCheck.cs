using FastNetDiag.Models;
using FastNetDiag.Native;

namespace FastNetDiag.Checks;

internal sealed class FirewallStatusCheck : DiagnosticCheck
{
    public FirewallStatusCheck() : base("firewall", "شبکهٔ محلی", "دیوار آتش ویندوز") { }

    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        var state = await Task.Run(NativeFirewall.Read, token).ConfigureAwait(false);
        return Result(state == "نامشخص" ? DiagnosticStatus.Skipped : DiagnosticStatus.Success, state);
    }
}
