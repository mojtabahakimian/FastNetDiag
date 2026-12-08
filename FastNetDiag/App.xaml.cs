using System.Diagnostics;
using System.Globalization;
using System.Windows;
using FastNetDiag.Analysis;
using FastNetDiag.Checks;
using FastNetDiag.Remediation;
using FastNetDiag.Services;
using FastNetDiag.ViewModels;

namespace FastNetDiag;

public partial class App : Application
{
    private HttpClientProvider? _clients;
    private MainViewModel? _viewModel;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var culture = CultureInfo.GetCultureInfo("fa-IR");
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        if (e.Args.Contains("--elevated-fix", StringComparer.OrdinalIgnoreCase))
        {
            var exitCode = 1;
            try { exitCode = await Task.Run(() => AdminFixAction.ExecuteElevatedAsync(e.Args, CancellationToken.None)); }
            catch (Exception exception) { Trace.TraceError(exception.ToString()); }
            Shutdown(exitCode);
            return;
        }

        _clients = new HttpClientProvider();
        _viewModel = new MainViewModel(new DiagnosticOrchestrator(new AdapterInventoryCheck(), _clients,
            new RootCauseAnalyzer()), new ConfigService(), Dispatcher);
        MainWindow = new MainWindow { DataContext = _viewModel };
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow.Show();
        await _viewModel.InitializeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _viewModel?.Dispose();
        _clients?.Dispose();
        base.OnExit(e);
    }
}
