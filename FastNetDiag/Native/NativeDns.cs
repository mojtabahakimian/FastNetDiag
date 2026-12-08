using System.ComponentModel;
using System.Runtime.InteropServices;

namespace FastNetDiag.Native;

internal static class NativeDns
{
    [DllImport("dnsapi.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DnsFlushResolverCache();

    public static void Flush()
    {
        if (!DnsFlushResolverCache())
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
