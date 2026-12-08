using System.ComponentModel;
using System.Runtime.InteropServices;
using FastNetDiag.Checks;
using FastNetDiag.Resources;
using Microsoft.Win32;

namespace FastNetDiag.Remediation;

public sealed class DisableProxyAction : IRemediationAction
{
    [DllImport("wininet.dll", EntryPoint = "InternetSetOptionW", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InternetSetOption(nint handle, int option, nint buffer, int length);

    public Task<string> ExecuteAsync(CancellationToken token) => Task.Run(() =>
    {
        using var key = Registry.CurrentUser.OpenSubKey(ProxyCheck.SettingsKey, writable: true)
            ?? throw new InvalidOperationException("WinINET");
        key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
        int[] notifications = [39, 95, 37];
        var lastError = 0;
        foreach (var option in notifications)
        {
            if (!InternetSetOption(0, option, 0, 0))
                lastError = Marshal.GetLastWin32Error();
        }
        return lastError == 0
            ? Strings.T("پراکسی دستی کاربر فعلی غیرفعال شد.", "Current-user manual proxy disabled.")
            : Strings.T(
                $"پراکسی دستی غیرفعال شد. اگر مرورگر هنوز از آن استفاده می‌کند، مرورگر را دوباره باز کنید ({new Win32Exception(lastError).NativeErrorCode}).",
                $"Manual proxy disabled. Restart your browser if it continues using the old setting ({new Win32Exception(lastError).NativeErrorCode}).");
    }, token);
}
