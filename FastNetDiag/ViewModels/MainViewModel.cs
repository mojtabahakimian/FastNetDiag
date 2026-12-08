using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using FastNetDiag.Infrastructure;
using FastNetDiag.Models;
using FastNetDiag.Remediation;
using FastNetDiag.Resources;
using FastNetDiag.Services;
using Microsoft.Win32;

namespace FastNetDiag.ViewModels;

public sealed record FixItem(string Text, RelayCommand? Action, bool IsAdmin)
{
    public override string ToString() => Text;
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly DiagnosticOrchestrator _orchestrator;
    private readonly ConfigService _config;
    private readonly ReportService _reports = new();
    private readonly UiDispatcher _dispatcher;
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _scan;
    private DiagnosticSnapshot? _snapshot;
    private bool _ready;
    private bool _busy;
    private bool _simpleDetails;
    private bool _technicalRedacted;
    private string _elapsed = "";
    private string _title = "در حال بارگذاری تنظیمات";
    private string _status = "نامشخص";
    private string _message = "";
    private string _networkNotice = "";
    private VerdictStatus _verdict;
    private int _selectedTab;

    public MainViewModel(DiagnosticOrchestrator orchestrator, ConfigService config, Dispatcher dispatcher)
    {
        _orchestrator = orchestrator;
        _config = config;
        _dispatcher = new(dispatcher);
        Privilege = PrivilegeService.GetCurrent();
        Settings = new(config, _lifetime.Token);
        RunCommand = new(RunAsync, ReportUnexpected, () => _ready && !_busy);
        CancelCommand = new(CancelScan, () => _scan is { IsCancellationRequested: false });
        RestartCommand = new(RestartAsync, ReportUnexpected, () => _ready && !_busy && Privilege == PrivilegeState.Standard);
        CopySimpleCommand = new(() => Copy(false), () => _snapshot is not null);
        CopyTechnicalCommand = new(() => Copy(true), () => _snapshot is not null);
        SaveLogCommand = new(SaveLogAsync, ReportUnexpected, () => _snapshot is not null);
    }

    public PrivilegeState Privilege { get; }
    public string PrivilegeLabel => Strings.Privilege(Privilege);
    public SettingsViewModel Settings { get; }
    public AsyncRelayCommand RunCommand { get; }
    public RelayCommand CancelCommand { get; }
    public AsyncRelayCommand RestartCommand { get; }
    public RelayCommand CopySimpleCommand { get; }
    public RelayCommand CopyTechnicalCommand { get; }
    public AsyncRelayCommand SaveLogCommand { get; }

    public int SelectedTab { get => _selectedTab; set => Set(ref _selectedTab, value); }
    public string Elapsed { get => _elapsed; private set => Set(ref _elapsed, value); }
    public string Title { get => _title; private set => Set(ref _title, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string Message { get => _message; private set => Set(ref _message, value); }
    public VerdictStatus Verdict { get => _verdict; private set => Set(ref _verdict, value); }
    public bool HasSnapshot => _snapshot is not null;
    public bool IsScanning => _scan is not null;
    public string NetworkNotice { get => _networkNotice; private set => Set(ref _networkNotice, value); }
    public IReadOnlyList<FixItem> Fixes { get; private set; } = [];
    public IReadOnlyList<DiagnosticResultViewModel> Results => _snapshot?.Results
        .Select(result => new DiagnosticResultViewModel(result, TechnicalRedacted)).ToArray() ?? [];

    public string NetworkSummary => _snapshot is { } snapshot
        ? $"تعداد رابط‌ها: {Strings.Number(snapshot.Adapters.Count)}   |   پراکسی دستی: {Strings.OnOff(snapshot.Proxy.WindowsEnabled)}\n" +
          $"تونل VPN (تخمینی): {Strings.OnOff(snapshot.Vpn.Active)}   |   دیوار آتش: {snapshot.Firewall}"
        : "پس از اجرای عیب‌یابی، وضعیت رابط‌ها و نتایج آزمون‌ها در این زبانه نمایش داده می‌شود.";
    public string RawReport => _snapshot is null ? "" : _reports.Create(_snapshot, technical: true, TechnicalRedacted);
    public string SimpleDetailsReport => _snapshot is null || !SimpleDetails ? "" : _reports.Create(_snapshot, technical: false, redact: false);

    public bool SimpleDetails
    {
        get => _simpleDetails;
        set
        {
            Set(ref _simpleDetails, value);
            Notify(nameof(SimpleDetailsReport));
        }
    }

    public bool TechnicalRedacted
    {
        get => _technicalRedacted;
        set
        {
            Set(ref _technicalRedacted, value);
            Notify(nameof(Results));
            Notify(nameof(RawReport));
        }
    }

    public async Task InitializeAsync()
    {
        try
        {
            var loaded = await Task.Run(() => _config.LoadAsync(_lifetime.Token), _lifetime.Token);
            Settings.Initialize(loaded);
            NetworkNotice = loaded.Notice ?? "";
            _ready = true;
            await RunCoreAsync();
        }
        catch (OperationCanceledException) { Message = "بارگذاری تنظیمات متوقف شد."; }
        catch (Exception exception) { ReportUnexpected(exception); }
    }

    private void CancelScan()
    {
        _scan?.Cancel();
        CancelCommand.Refresh();
    }

    private Task RunAsync()
    {
        Message = "";
        return RunCoreAsync();
    }

    private async Task RunCoreAsync()
    {
        using var scan = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _scan = scan;
        _busy = true;
        _snapshot = null;
        SimpleDetails = false;
        Status = "در حال بررسی";
        Title = "در حال بررسی اتصال شبکه و سرویس دمو";
        Verdict = VerdictStatus.Unknown;
        NotifySnapshot();
        RefreshCommands();

        var stopwatch = Stopwatch.StartNew();
        Elapsed = FormatElapsed(0);
        var timer = _dispatcher.StartTimer(TimeSpan.FromMilliseconds(100),
            (_, _) => Elapsed = FormatElapsed(stopwatch.Elapsed.TotalMilliseconds));
        try
        {
            _snapshot = await _orchestrator.RunAsync(Settings.Current, Privilege, scan.Token);
            Verdict = _snapshot.RootCause?.Status ?? VerdictStatus.Unknown;
            Status = Strings.Verdict(Verdict);
            Title = _snapshot.RootCause?.Title ?? "نتیجهٔ عیب‌یابی در دسترس نیست.";
            Elapsed = FormatElapsed(_snapshot.TotalElapsedMs);
        }
        catch (OperationCanceledException)
        {
            Status = "لغو شد";
            Title = "عیب‌یابی متوقف شد. برای آغاز دوباره، F5 را بزنید.";
            Elapsed = FormatElapsed(stopwatch.Elapsed.TotalMilliseconds);
        }
        catch (Exception exception)
        {
            Status = "نامشخص";
            Title = "عیب‌یابی کامل نشد. دوباره اجرا کنید.";
            ReportUnexpected(exception);
            Elapsed = FormatElapsed(stopwatch.Elapsed.TotalMilliseconds);
        }
        finally
        {
            timer.Stop();
            _scan = null;
            _busy = false;
            NotifySnapshot();
            RefreshCommands();
        }
    }

    private async Task RunFixAsync(string action)
    {
        if (_busy || _snapshot is not { } snapshot)
            return;

        if (action == "technical")
        {
            SelectedTab = 1;
            return;
        }
        if (action == "run")
        {
            await RunAsync();
            return;
        }

        IRemediationAction? fix = action switch
        {
            "network" => new OpenNetworkSettingsAction(),
            "portal" => new OpenCaptivePortalAction(new Uri(snapshot.Config.NcsiUrl)),
            "proxy-off" => new DisableProxyAction(),
            "flush-dns" => new FlushDnsAction(),
            "renew" when snapshot.PrimaryPhysicalAdapter is { } adapter => new AdminFixAction(adapter.Id),
            _ => null
        };
        if (fix is null)
            return;

        _busy = true;
        RefreshCommands();
        Message = "در حال اجرای اقدام پیشنهادی…";
        try
        {
            Message = await Task.Run(() => fix.ExecuteAsync(_lifetime.Token), _lifetime.Token);
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            Message = "اقدام پیشنهادی انجام نشد. دسترسی یا تنظیمات ویندوز را بررسی کنید.";
        }
        finally
        {
            _busy = false;
            RefreshCommands();
        }

        if (!_lifetime.IsCancellationRequested)
            await RunCoreAsync();
    }

    private async Task RestartAsync()
    {
        _busy = true;
        RefreshCommands();
        try
        {
            if (await Task.Run(AdminRelaunchService.Restart, _lifetime.Token))
                Application.Current.Shutdown();
            else
                Message = "درخواست دسترسی مدیر لغو شد.";
        }
        catch (Exception exception) { ReportUnexpected(exception); }
        finally
        {
            _busy = false;
            if (!_lifetime.IsCancellationRequested)
                RefreshCommands();
        }
    }

    private void Copy(bool technical)
    {
        if (_snapshot is null)
            return;
        try
        {
            Clipboard.SetText(_reports.Create(_snapshot, technical, technical ? TechnicalRedacted : !SimpleDetails));
            Message = "گزارش در کلیپ‌بورد کپی شد.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Message = "کلیپ‌بورد در دسترس نیست. دوباره امتحان کنید.";
        }
    }

    private async Task SaveLogAsync()
    {
        if (_snapshot is null)
            return;
        var report = _reports.Create(_snapshot, technical: true, TechnicalRedacted);
        var dialog = new SaveFileDialog
        {
            Title = "ذخیرهٔ گزارش فنی",
            Filter = "فایل متنی (*.txt)|*.txt",
            DefaultExt = ".txt",
            AddExtension = true,
            FileName = $"FastNetDiag-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
            return;
        await File.WriteAllTextAsync(dialog.FileName, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), _lifetime.Token);
        Message = "گزارش فنی ذخیره شد.";
    }

    private void NotifySnapshot()
    {
        Fixes = _snapshot?.RootCause?.Fixes.Select(fix => new FixItem(fix.Text,
            fix.ActionId is { } id
                ? new RelayCommand(() => ExecuteFix(id), () => !_busy && _snapshot is not null) : null,
            fix.ActionId == "renew")).ToArray() ?? [];
        foreach (var property in new[] { nameof(HasSnapshot), nameof(IsScanning), nameof(Fixes), nameof(Results),
            nameof(NetworkSummary), nameof(RawReport), nameof(SimpleDetailsReport) })
            Notify(property);
    }

    private async void ExecuteFix(string action)
    {
        try { await RunFixAsync(action); }
        catch (Exception exception) { ReportUnexpected(exception); }
    }

    private void RefreshCommands()
    {
        RunCommand.Refresh();
        CancelCommand.Refresh();
        RestartCommand.Refresh();
        CopySimpleCommand.Refresh();
        CopyTechnicalCommand.Refresh();
        SaveLogCommand.Refresh();
        foreach (var fix in Fixes)
            fix.Action?.Refresh();
    }

    private static string FormatElapsed(double milliseconds) =>
        $"{Strings.Number(milliseconds / 1000, "0.0")} ثانیه";

    private void ReportUnexpected(Exception exception)
    {
        Trace.TraceError(exception.ToString());
        Message = "عملیات کامل نشد. دوباره امتحان کنید.";
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
