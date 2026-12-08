using System.Diagnostics;
using FastNetDiag.Resources;

namespace FastNetDiag.Remediation;

public sealed class OpenNetworkSettingsAction : IRemediationAction
{
    public Task<string> ExecuteAsync(CancellationToken token) => Task.Run(() =>
    {
        using var process = Process.Start(new ProcessStartInfo("ms-settings:network-status") { UseShellExecute = true });
        return Strings.T("تنظیمات شبکهٔ ویندوز باز شد.", "Windows network settings opened.");
    }, token);
}
