using System.Runtime.InteropServices;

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
            var profiles = new (int Flag, string Name)[] { (1, "دامنه"), (2, "خصوصی"), (4, "عمومی") };
            var labels = new List<string>();
            foreach (var profile in profiles.Where(profile => (current & profile.Flag) != 0))
            {
                bool enabled = policy.FirewallEnabled[profile.Flag];
                labels.Add($"{profile.Name} ({Resources.Strings.OnOff(enabled)})");
            }
            return labels.Count == 0 ? "نامشخص" : string.Join("، ", labels);
        }
        finally
        {
            Marshal.ReleaseComObject(instance);
        }
    }
}
