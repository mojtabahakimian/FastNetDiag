using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FastNetDiag.Services;

public static class ThemeService
{
    private const int DwmUseImmersiveDarkMode = 20;
    private static readonly Uri LightUri = new("pack://application:,,,/FastNetDiag;component/Themes/Light.xaml", UriKind.Absolute);
    private static readonly Uri DarkUri = new("pack://application:,,,/FastNetDiag;component/Themes/Dark.xaml", UriKind.Absolute);

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int attributeValue, int size);

    public static void Apply(bool dark)
    {
        if (Application.Current is not { Resources.MergedDictionaries: { Count: > 0 } dictionaries })
            return;

        var targetUri = dark ? DarkUri : LightUri;
        dictionaries[0] = new ResourceDictionary { Source = targetUri };

        if (Application.Current.MainWindow is { } window)
            SyncWindowTitleBar(window, dark);
    }

    public static void SyncWindowTitleBar(Window window, bool dark)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0)
            return;

        var useDark = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref useDark, sizeof(int));
    }
}
