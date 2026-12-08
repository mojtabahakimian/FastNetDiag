using FastNetDiag.Models;
using FastNetDiag.Native;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

internal sealed class FirewallStatusCheck : DiagnosticCheck
{
    public FirewallStatusCheck() : base("firewall", Strings.CategoryLocal, Strings.T("دیوار آتش ویندوز", "Windows Firewall")) { }

    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        var state = await Task.Run(NativeFirewall.Read, token).ConfigureAwait(false);
        return Result(state == Strings.Unknown ? DiagnosticStatus.Skipped : DiagnosticStatus.Success, state);
    }
}
