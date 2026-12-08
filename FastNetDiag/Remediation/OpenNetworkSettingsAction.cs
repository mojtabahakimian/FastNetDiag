using System.Diagnostics;

namespace FastNetDiag.Remediation;

public sealed class OpenNetworkSettingsAction : IRemediationAction
{
    public Task<string> ExecuteAsync(CancellationToken token) => Task.Run(() =>
    {
        using var process = Process.Start(new ProcessStartInfo("ms-settings:network-status") { UseShellExecute = true });
        return "تنظیمات شبکهٔ ویندوز باز شد.";
    }, token);
}
