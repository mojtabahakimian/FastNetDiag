using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FastNetDiag;
using FastNetDiag.Models;
using FastNetDiag.Services;
using FastNetDiag.ViewModels;
using FastNetDiag.Views;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        new App().InitializeComponent();
        var failed = 0;

        var settings = new SettingsViewModel(new ConfigService(), CancellationToken.None);
        settings.Initialize(new ConfigLoadResult(new AppConfig(), null));
        foreach (var field in settings.Fields)
            field.Value = "";
        settings.ValidateCommand.Execute(null);

        var view = new SettingsView
        {
            DataContext = settings,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = new FontFamily("Tahoma"),
            FontSize = 14
        };
        var size = new Size(365, 150);
        view.Measure(size);
        view.Arrange(new Rect(size));
        view.UpdateLayout();
        var scroll = FindDescendant<ScrollViewer>(view);
        if (scroll is null || scroll.ViewportHeight < 40 || scroll.ScrollableHeight <= 0)
        {
            Console.Error.WriteLine($"FAIL F1: settings viewport height = {scroll?.ViewportHeight}");
            failed++;
        }
        else
        {
            Console.WriteLine($"PASS F1: scrollable settings viewport height = {scroll.ViewportHeight}");
        }

        const string action = "حافظهٔ نهان DNS را پاک کنید.";
        var fix = new FixItem(action, null, false);
        if (fix.ToString() != action)
        {
            Console.Error.WriteLine("FAIL F2: the item name differs from the displayed action.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS F2: the item name matches the displayed action.");
        }

        failed += AdapterInventoryTests.Run();
        failed += Task.Run(DiagnosticChecksTests.RunAsync).GetAwaiter().GetResult();
        failed += Task.Run(LifecycleTests.RunAsync).GetAwaiter().GetResult();
        return failed == 0 ? 0 : 1;
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T result)
                return result;
            if (FindDescendant<T>(child) is { } descendant)
                return descendant;
        }
        return null;
    }
}
