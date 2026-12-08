using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using FastNetDiag.Models;
using FastNetDiag.Resources;
using FastNetDiag.Services;

namespace FastNetDiag.Remediation;

public sealed class AdminFixAction(string adapterId) : IRemediationAction
{
    public async Task<string> ExecuteAsync(CancellationToken token)
    {
        var code = await AdminRelaunchService.RunFixAsync("renew", adapterId, token).ConfigureAwait(false);
        return code switch
        {
            null => Strings.T("درخواست دسترسی مدیر لغو شد.", "Administrator prompt was cancelled."),
            0 => Strings.T("درخواست تمدید نشانی IP انجام شد.", "IP lease renewal completed."),
            4 => Strings.T("تمدید نشانی IP در مهلت تعیین‌شده پایان نیافت.", "IP lease renewal timed out."),
            _ => Strings.T("تمدید نشانی IP انجام نشد. وضعیت رابط و DHCP را در تنظیمات ویندوز بررسی کنید.",
                "Could not renew IP lease. Check adapter and DHCP state in Windows settings.")
        };
    }

    public static async Task<int> ExecuteElevatedAsync(string[] args, CancellationToken token)
    {
        if (PrivilegeService.GetCurrent() != PrivilegeState.Administrator ||
            args is not ["--elevated-fix", "renew", "--target", var target] ||
            !Guid.TryParse(target, out var id))
            return 2;

        var adapter = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(nic =>
            Guid.TryParse(nic.Id, out var value) && value == id);
        if (adapter is null || adapter.Name.IndexOfAny(['*', '?', '"', '\r', '\n', '\0']) >= 0)
            return 3;

        var command = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ipconfig.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        command.ArgumentList.Add("/renew");
        command.ArgumentList.Add(adapter.Name);
        using var process = Process.Start(command) ?? throw new InvalidOperationException("ipconfig.exe");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            return process.ExitCode == 0 ? 0 : 3;
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (InvalidOperationException)
            {
            }
            return 4;
        }
    }
}
