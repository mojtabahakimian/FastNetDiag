using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FastNetDiag;
using FastNetDiag.Analysis;
using FastNetDiag.Models;
using FastNetDiag.Resources;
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

        var errorKind = settings.MessageKind;
        settings.ResetCommand.Execute(null);
        var infoKind = settings.MessageKind;
        settings.ValidateCommand.Execute(null);
        var successKind = settings.MessageKind;
        var sampleProbe = new DiagnosticResult("internal", "سرویس دمو", "دسترسی وب داخلی",
            DiagnosticStatus.Warning, "هشدار نمونه", "http://192.168.1.10:80/secret");
        var unredactedRow = new DiagnosticResultViewModel(sampleProbe, redact: false);
        var redactedRow = new DiagnosticResultViewModel(sampleProbe, redact: true);
        if (errorKind != "Error" || infoKind != "Info" || successKind != "Success" ||
            !unredactedRow.Matches("192.168.1.10", "Warning") ||
            redactedRow.Matches("192.168.1.10", "Warning") ||
            !redactedRow.Matches("سرویس", "All") ||
            redactedRow.Matches("", "Error"))
        {
            Console.Error.WriteLine("FAIL F3: ViewModel search redaction, filter, or settings MessageKind failed.");
            failed++;
        }
        else
        {
            Console.WriteLine("PASS F3: ViewModel search redaction, status filter, and settings MessageKind verified.");
        }

        failed += VerifyEnglishLocalization();

        failed += AdapterInventoryTests.Run();
        failed += Task.Run(DiagnosticChecksTests.RunAsync).GetAwaiter().GetResult();
        failed += Task.Run(LifecycleTests.RunAsync).GetAwaiter().GetResult();
        return failed == 0 ? 0 : 1;
    }

    private static int VerifyEnglishLocalization()
    {
        var prev = Strings.IsEnglish;
        try
        {
            Strings.IsEnglish = true;
            var ui = new UiStrings();
            var cfgErrors = (new AppConfig { TargetHost = "", TimeoutMs = 10 }).Validate();
            var analyzer = new RootCauseAnalyzer();
            var enSnap = new DiagnosticSnapshot(
                DateTimeOffset.UtcNow, 120, 30, 90,
                new AppConfig(), PrivilegeState.Standard,
                [], ProxyState.Empty, new VpnState(false, false), Strings.Unknown,
                [
                    new("adapters", Strings.CategoryLocal, "Network Adapters", DiagnosticStatus.Success, "OK"),
                    new("gateway", Strings.CategoryLocal, "Gateway Ping", DiagnosticStatus.Success, "OK", LatencyMs: 5),
                    new("internet", Strings.CategoryInternet, "IP Reachability", DiagnosticStatus.Success, "OK", LatencyMs: 12),
                    new("dns", Strings.CategoryInternet, "DNS Resolution", DiagnosticStatus.Error, "DNS failed")
                ], null);
            var rootCause = analyzer.Analyze(enSnap);
            var report = new ReportService().Create(enSnap with { RootCause = rootCause }, technical: true, redact: false);
            var enSettings = new SettingsViewModel(new ConfigService(), CancellationToken.None, ui);
            enSettings.Initialize(new ConfigLoadResult(new AppConfig(), null));
            var enFieldLabel = enSettings.Fields[0].Label;
            enSettings.ValidateCommand.Execute(null);
            var enMessage = enSettings.Message;
            Strings.IsEnglish = false;
            enSettings.RefreshLanguage();
            var clearedMessage = enSettings.Message;
            var switchedLabel = enSettings.Fields[0].Label;
            Strings.IsEnglish = true;
            var row = new DiagnosticResultViewModel(
                new DiagnosticResult("port-80", Strings.CategoryDemo, "TCP Port 80", DiagnosticStatus.Error, "Failed", PacketLossPercent: 100),
                redact: true);

            if (ui.RunButton != "Run Diagnostics" ||
                Strings.Number(12.5) != "12.5" ||
                Strings.Status(DiagnosticStatus.Success) != "Passed" ||
                Strings.Verdict(VerdictStatus.Critical) != "Critical" ||
                cfgErrors.Count != 2 || cfgErrors[0].Contains('،') ||
                rootCause.Fixes.All(f => f.Text != "Flush DNS cache.") ||
                !report.Contains("FastNetDiag Technical Report", StringComparison.Ordinal) ||
                enFieldLabel != "Demo host name or IP" ||
                enMessage != "Settings are valid." ||
                clearedMessage != "" ||
                switchedLabel != "نام یا IP میزبان دمو" ||
                row.Loss != "100%")
            {
                Console.Error.WriteLine("FAIL F4: English localization verification failed.");
                return 1;
            }

            Console.WriteLine("PASS F4: English localization verified across UI strings, validation, analyzer, report, and settings.");
            return 0;
        }
        finally
        {
            Strings.IsEnglish = prev;
        }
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
