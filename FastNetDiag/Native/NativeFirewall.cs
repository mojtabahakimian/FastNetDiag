using System.Runtime.InteropServices;
using FastNetDiag.Resources;

namespace FastNetDiag.Native;

internal static class NativeFirewall
{
    public static string Read()
    {
        var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!;
        var instance = Activator.CreateInstance(type) ?? throw new COMException("HNetCfg.FwPolicy2");
        try
        {
            dynamic policy = instance;
            int current = policy.CurrentProfileTypes;
            var profiles = new (int Flag, string Name)[]
            {
                (1, Strings.T("دامنه", "Domain")),
                (2, Strings.T("خصوصی", "Private")),
                (4, Strings.T("عمومی", "Public"))
            };
            var labels = new List<string>();
            foreach (var profile in profiles.Where(profile => (current & profile.Flag) != 0))
            {
                bool enabled = policy.FirewallEnabled[profile.Flag];
                labels.Add($"{profile.Name} ({Strings.OnOff(enabled)})");
            }
            return labels.Count == 0 ? Strings.Unknown : string.Join(Strings.T("، ", ", "), labels);
        }
        finally
        {
            Marshal.ReleaseComObject(instance);
        }
    }
}
