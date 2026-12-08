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
    private bool _rescanForLanguage;
    private bool _simpleDetails;
    private bool _technicalRedacted;
    private string _elapsed = "";
    private string _title = Strings.T("در حال بارگذاری تنظیمات", "Loading settings");
    private string _status = Strings.Unknown;
    private string _scanOutcome = "";
    private double? _lastElapsedMs;
    private string _message = "";
    private string _networkNotice = "";
    private VerdictStatus _verdict;
    private int _selectedTab;
    private bool _isDarkTheme;
    private bool _isRightToLeft;
    private bool _isEnglish = Strings.IsEnglish;
    private string _searchQuery = "";
    private string _statusFilter = "All";
    private DiagnosticResultViewModel? _selectedResult;
    private IReadOnlyList<DiagnosticResultViewModel> _allResults = [];
    private IReadOnlyList<DiagnosticResultViewModel> _filteredResults = [];

    public MainViewModel(DiagnosticOrchestrator orchestrator, ConfigService config, Dispatcher dispatcher)
    {
        _orchestrator = orchestrator;
        _config = config;
        _dispatcher = new(dispatcher);
        Privilege = PrivilegeService.GetCurrent();
        Settings = new(config, _lifetime.Token, Ui);
        RunCommand = new(RunAsync, ReportUnexpected, () => _ready && !_busy);
        CancelCommand = new(CancelScan, () => _scan is { IsCancellationRequested: false });
        RestartCommand = new(RestartAsync, ReportUnexpected, () => _ready && !_busy && Privilege == PrivilegeState.Standard);
        CopySimpleCommand = new(() => Copy(false), () => _snapshot is not null);
        CopyTechnicalCommand = new(() => Copy(true), () => _snapshot is not null);
        SaveLogCommand = new(SaveLogAsync, ReportUnexpected, () => _snapshot is not null);
        ToggleThemeCommand = new(ToggleTheme);
        ToggleDirectionCommand = new(() => IsRightToLeft = !IsRightToLeft);
        ToggleLanguageCommand = new(() => IsEnglish = !IsEnglish);
        ClearFilterCommand = new(ClearFilter, () => HasActiveFilter);
        CopySelectedSummaryCommand = new(() => CopyText(SelectedResult?.Summary), () => SelectedResult is not null);
        CopySelectedTechnicalCommand = new(() => CopyText(SelectedResult?.TechnicalDetails),
            () => SelectedResult is { HasTechnicalDetails: true });
        DismissNoticeCommand = new(() => NetworkNotice = "", () => !string.IsNullOrEmpty(NetworkNotice));
        DismissMessageCommand = new(() => Message = "", () => !string.IsNullOrEmpty(Message));
    }

    public PrivilegeState Privilege { get; }
    public string PrivilegeLabel => Strings.Privilege(Privilege);
    public UiStrings Ui { get; } = new();
    public SettingsViewModel Settings { get; }
    public AsyncRelayCommand RunCommand { get; }
    public RelayCommand CancelCommand { get; }
    public AsyncRelayCommand RestartCommand { get; }
    public RelayCommand CopySimpleCommand { get; }
    public RelayCommand CopyTechnicalCommand { get; }
    public AsyncRelayCommand SaveLogCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand ToggleDirectionCommand { get; }
    public RelayCommand ToggleLanguageCommand { get; }
    public RelayCommand ClearFilterCommand { get; }
    public RelayCommand CopySelectedSummaryCommand { get; }
    public RelayCommand CopySelectedTechnicalCommand { get; }
    public RelayCommand DismissNoticeCommand { get; }
    public RelayCommand DismissMessageCommand { get; }

    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (_selectedTab == value)
                return;
            _selectedTab = value;
            Notify(nameof(SelectedTab));
            Notify(nameof(IsTabOverview));
            Notify(nameof(IsTabTechnical));
            Notify(nameof(IsTabSettings));
            Notify(nameof(ActivePageTitle));
            Notify(nameof(ActivePageSubtitle));
        }
    }

    public bool IsTabOverview { get => SelectedTab == 0; set { if (value) SelectedTab = 0; } }
    public bool IsTabTechnical { get => SelectedTab == 1; set { if (value) SelectedTab = 1; } }
    public bool IsTabSettings { get => SelectedTab == 2; set { if (value) SelectedTab = 2; } }

    public string ActivePageTitle => SelectedTab switch
    {
        1 => Strings.T("نمای فنی و آزمون‌ها", "Technical Diagnostics"),
        2 => Strings.T("تنظیمات شبکه و مهلت‌ها", "Network & Timeout Settings"),
        _ => Strings.T("نمای ساده عیب‌یابی", "Diagnostic Overview")
    };

    public string ActivePageSubtitle => SelectedTab switch
    {
        1 => Strings.T("نتیجهٔ تفکیکی هر آزمون، شاخص‌های تأخیر و خروجی گزارش فنی", "Per-check breakdown, latency metrics, and technical report output"),
        2 => Strings.T("پیکربندی میزبان دمو، پورت‌ها، نشانی‌های آزمون و مهلت‌ها", "Configure target demo host, TCP ports, probe URLs, and timeouts"),
        _ => Strings.T("ارزیابی سریع وضعیت شبکه و اقدام‌های پیشنهادی پیش از ارائه", "Quick network health assessment and recommended fixes")
    };

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set
        {
            if (_isDarkTheme == value)
                return;
            _isDarkTheme = value;
            ThemeService.Apply(value);
            Notify(nameof(IsDarkTheme));
            Notify(nameof(ThemeLabel));
        }
    }

    public string ThemeLabel => IsDarkTheme ? Strings.T("حالت روشن", "Light Mode") : Strings.T("حالت تیره", "Dark Mode");

    public bool IsRightToLeft
    {
        get => _isRightToLeft;
        set
        {
            if (_isRightToLeft == value)
                return;
            _isRightToLeft = value;
            Notify(nameof(IsRightToLeft));
            Notify(nameof(CurrentFlowDirection));
            Notify(nameof(DirectionLabel));
        }
    }

    public FlowDirection CurrentFlowDirection => IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    public string DirectionLabel => IsRightToLeft ? Strings.T("چیدمان چپ‌به‌راست", "LTR Layout") : Strings.T("چیدمان راست‌به‌چپ", "RTL Layout");

    public bool IsEnglish
    {
        get => _isEnglish;
        set
        {
            if (_isEnglish == value)
                return;
            _isEnglish = value;
            Strings.IsEnglish = value;
            Ui.Refresh();
            Settings.RefreshLanguage();
            if (!string.IsNullOrEmpty(Message))
                Message = "";
            Notify(nameof(IsEnglish));
            Notify(nameof(LanguageLabel));
            Notify(nameof(ThemeLabel));
            Notify(nameof(DirectionLabel));
            Notify(nameof(PrivilegeLabel));
            Notify(nameof(ActivePageTitle));
            Notify(nameof(ActivePageSubtitle));
            Notify(nameof(NetworkSummary));
            if (_lastElapsedMs is { } ms)
                Elapsed = FormatElapsed(ms);
            if (_busy)
            {
                Status = Strings.T("در حال بررسی", "Running");
                Title = Strings.T("در حال بررسی اتصال شبکه و سرویس دمو", "Running network & demo service diagnostics");
                if (_scan is { } activeScan)
                {
                    _rescanForLanguage = true;
                    activeScan.Cancel();
                }
            }
            else if (_snapshot is not null)
            {
                Status = Strings.Verdict(Verdict);
                NotifySnapshot();
                if (_ready)
                    _ = RunCoreAsync();
            }
            else if (_scanOutcome == "Cancelled")
            {
                Status = Strings.T("لغو شد", "Cancelled");
                Title = Strings.T("عیب‌یابی متوقف شد. برای آغاز دوباره، F5 را بزنید.", "Diagnostics cancelled. Press F5 to run again.");
            }
            else if (_scanOutcome == "Error")
            {
                Status = Strings.Unknown;
                Title = Strings.T("عیب‌یابی کامل نشد. دوباره اجرا کنید.", "Diagnostics did not complete. Please run again.");
            }
            else if (!_ready)
            {
                Status = Strings.Unknown;
                Title = Strings.T("در حال بارگذاری تنظیمات", "Loading settings");
            }
        }
    }

    public string LanguageLabel => IsEnglish ? "زبان فارسی" : "English";
    public string Elapsed { get => _elapsed; private set => Set(ref _elapsed, value); }
    public string Title { get => _title; private set => Set(ref _title, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string Message
    {
        get => _message;
        private set
        {
            Set(ref _message, value);
            DismissMessageCommand.Refresh();
        }
    }
    public VerdictStatus Verdict { get => _verdict; private set => Set(ref _verdict, value); }
    public bool HasSnapshot => _snapshot is not null;
    public bool IsScanning => _scan is not null;
    public bool ShowEmptyState => !HasSnapshot && !IsScanning;
    public string NetworkNotice
    {
        get => _networkNotice;
        private set
        {
            Set(ref _networkNotice, value);
            DismissNoticeCommand.Refresh();
        }
    }
    public IReadOnlyList<FixItem> Fixes { get; private set; } = [];
    public bool HasFixes => Fixes.Count > 0;
    public IReadOnlyList<DiagnosticResultViewModel> Results => _allResults;
    public IReadOnlyList<DiagnosticResultViewModel> FilteredResults => _filteredResults;
    public bool HasFilteredResults => _filteredResults.Count > 0;
    public bool HasActiveFilter => !string.IsNullOrWhiteSpace(SearchQuery) || _statusFilter != "All";

    public DiagnosticResultViewModel? SelectedResult
    {
        get => _selectedResult;
        set
        {
            if (ReferenceEquals(_selectedResult, value))
                return;
            _selectedResult = value;
            Notify(nameof(SelectedResult));
            CopySelectedSummaryCommand.Refresh();
            CopySelectedTechnicalCommand.Refresh();
        }
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (_searchQuery == value)
                return;
            _searchQuery = value;
            Notify(nameof(SearchQuery));
            ApplyFilter();
        }
    }

    public bool IsFilterAll { get => _statusFilter == "All"; set { if (value) SetFilter("All"); } }
    public bool IsFilterSuccess { get => _statusFilter == "Success"; set { if (value) SetFilter("Success"); } }
    public bool IsFilterWarning { get => _statusFilter == "Warning"; set { if (value) SetFilter("Warning"); } }
    public bool IsFilterError { get => _statusFilter == "Error"; set { if (value) SetFilter("Error"); } }

    public string AdaptersCountDisplay => _snapshot is { } snapshot ? Strings.Number(snapshot.Adapters.Count) : "–";
    public string ProxyStateDisplay => _snapshot is { } snapshot ? Strings.OnOff(snapshot.Proxy.WindowsEnabled) : "–";
    public string VpnStateDisplay => _snapshot is { } snapshot ? Strings.OnOff(snapshot.Vpn.Active) : "–";
    public string FirewallStateDisplay => _snapshot is { } snapshot ? snapshot.Firewall : "–";
    public string TotalDurationDisplay => _snapshot is { } snapshot ? $"{Strings.Number(snapshot.TotalElapsedMs)} ms" : "–";
    public string Stage1DurationDisplay => _snapshot is { } snapshot ? $"{Strings.Number(snapshot.Stage1ElapsedMs)} ms" : "–";
    public string Stage2DurationDisplay => _snapshot is { } snapshot ? $"{Strings.Number(snapshot.Stage2ElapsedMs)} ms" : "–";

    public string NetworkSummary => _snapshot is { } snapshot
        ? Strings.T(
            $"تعداد رابط‌ها: {Strings.Number(snapshot.Adapters.Count)}   |   پراکسی دستی: {Strings.OnOff(snapshot.Proxy.WindowsEnabled)}\n" +
            $"تونل VPN (تخمینی): {Strings.OnOff(snapshot.Vpn.Active)}   |   دیوار آتش: {snapshot.Firewall}",
            $"Adapters: {Strings.Number(snapshot.Adapters.Count)}   |   Manual proxy: {Strings.OnOff(snapshot.Proxy.WindowsEnabled)}\n" +
            $"VPN tunnel (est.): {Strings.OnOff(snapshot.Vpn.Active)}   |   Firewall: {snapshot.Firewall}")
        : Strings.T(
            "پس از اجرای عیب‌یابی، وضعیت رابط‌ها و نتایج آزمون‌ها در این زبانه نمایش داده می‌شود.",
            "Adapter state and diagnostic probe results will appear here once a scan runs.");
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
            RebuildResults();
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
        catch (OperationCanceledException) { Message = Strings.T("بارگذاری تنظیمات متوقف شد.", "Settings loading cancelled."); }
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
        do
        {
            _rescanForLanguage = false;
            using var scan = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _scan = scan;
            _busy = true;
            _snapshot = null;
            _scanOutcome = "";
            SimpleDetails = false;
            Status = Strings.T("در حال بررسی", "Running");
            Title = Strings.T("در حال بررسی اتصال شبکه و سرویس دمو", "Running network & demo service diagnostics");
            Verdict = VerdictStatus.Unknown;
            NotifySnapshot();
            RefreshCommands();

            var stopwatch = Stopwatch.StartNew();
            _lastElapsedMs = 0;
            Elapsed = FormatElapsed(0);
            var timer = _dispatcher.StartTimer(TimeSpan.FromMilliseconds(100), (_, _) =>
            {
                _lastElapsedMs = stopwatch.Elapsed.TotalMilliseconds;
                Elapsed = FormatElapsed(_lastElapsedMs.Value);
            });
            try
            {
                _snapshot = await _orchestrator.RunAsync(Settings.Current, Privilege, scan.Token);
                Verdict = _snapshot.RootCause?.Status ?? VerdictStatus.Unknown;
                Status = Strings.Verdict(Verdict);
                Title = _snapshot.RootCause?.Title ?? Strings.T("نتیجهٔ عیب‌یابی در دسترس نیست.", "Diagnostic result unavailable.");
                _lastElapsedMs = _snapshot.TotalElapsedMs;
                Elapsed = FormatElapsed(_lastElapsedMs.Value);
            }
            catch (OperationCanceledException) when (_rescanForLanguage && !_lifetime.IsCancellationRequested)
            {
            }
            catch (OperationCanceledException)
            {
                _scanOutcome = "Cancelled";
                Status = Strings.T("لغو شد", "Cancelled");
                Title = Strings.T("عیب‌یابی متوقف شد. برای آغاز دوباره، F5 را بزنید.", "Diagnostics cancelled. Press F5 to run again.");
                _lastElapsedMs = stopwatch.Elapsed.TotalMilliseconds;
                Elapsed = FormatElapsed(_lastElapsedMs.Value);
            }
            catch (Exception exception)
            {
                _scanOutcome = "Error";
                Status = Strings.Unknown;
                Title = Strings.T("عیب‌یابی کامل نشد. دوباره اجرا کنید.", "Diagnostics did not complete. Please run again.");
                ReportUnexpected(exception);
                _lastElapsedMs = stopwatch.Elapsed.TotalMilliseconds;
                Elapsed = FormatElapsed(_lastElapsedMs.Value);
            }
            finally
            {
                timer.Stop();
                _scan = null;
                _busy = false;
                if (!_rescanForLanguage || _lifetime.IsCancellationRequested)
                {
                    NotifySnapshot();
                    RefreshCommands();
                }
            }
        }
        while (_rescanForLanguage && !_lifetime.IsCancellationRequested);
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
        Message = Strings.T("در حال اجرای اقدام پیشنهادی…", "Applying recommended fix…");
        try
        {
            Message = await Task.Run(() => fix.ExecuteAsync(_lifetime.Token), _lifetime.Token);
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            Message = Strings.T("اقدام پیشنهادی انجام نشد. دسترسی یا تنظیمات ویندوز را بررسی کنید.", "Could not apply the recommended fix. Check permissions or Windows settings.");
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
                Message = Strings.T("درخواست دسترسی مدیر لغو شد.", "Administrator prompt was cancelled.");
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
        CopyText(_reports.Create(_snapshot, technical, technical ? TechnicalRedacted : !SimpleDetails),
            Strings.T("گزارش در کلیپ‌بورد کپی شد.", "Report copied to clipboard."));
    }

    private void CopyText(string? text, string? successMessage = null)
    {
        if (string.IsNullOrEmpty(text))
            return;
        try
        {
            Clipboard.SetText(text);
            Message = successMessage ?? Strings.T("متن در کلیپ‌بورد کپی شد.", "Text copied to clipboard.");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Message = Strings.T("کلیپ‌بورد در دسترس نیست. دوباره امتحان کنید.", "Clipboard is unavailable. Please try again.");
        }
    }

    private async Task SaveLogAsync()
    {
        if (_snapshot is null)
            return;
        var report = _reports.Create(_snapshot, technical: true, TechnicalRedacted);
        var dialog = new SaveFileDialog
        {
            Title = Strings.T("ذخیرهٔ گزارش فنی", "Save Technical Report"),
            Filter = Strings.T("فایل متنی (*.txt)|*.txt", "Text files (*.txt)|*.txt"),
            DefaultExt = ".txt",
            AddExtension = true,
            FileName = $"FastNetDiag-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
            return;
        await File.WriteAllTextAsync(dialog.FileName, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), _lifetime.Token);
        Message = Strings.T("گزارش فنی ذخیره شد.", "Technical report saved.");
    }

    private void NotifySnapshot()
    {
        Fixes = _snapshot?.RootCause?.Fixes.Select(fix => new FixItem(fix.Text,
            fix.ActionId is { } id
                ? new RelayCommand(() => ExecuteFix(id), () => !_busy && _snapshot is not null) : null,
            fix.ActionId == "renew")).ToArray() ?? [];
        RebuildResults();
        foreach (var property in new[] { nameof(HasSnapshot), nameof(IsScanning), nameof(ShowEmptyState), nameof(Fixes),
            nameof(HasFixes), nameof(NetworkSummary), nameof(RawReport), nameof(SimpleDetailsReport),
            nameof(AdaptersCountDisplay), nameof(ProxyStateDisplay), nameof(VpnStateDisplay),
            nameof(FirewallStateDisplay), nameof(TotalDurationDisplay), nameof(Stage1DurationDisplay),
            nameof(Stage2DurationDisplay) })
            Notify(property);
    }

    private void ToggleTheme() => IsDarkTheme = !IsDarkTheme;

    private void SetFilter(string filter)
    {
        if (_statusFilter == filter)
            return;
        _statusFilter = filter;
        Notify(nameof(IsFilterAll));
        Notify(nameof(IsFilterSuccess));
        Notify(nameof(IsFilterWarning));
        Notify(nameof(IsFilterError));
        ApplyFilter();
    }

    private void ClearFilter()
    {
        _searchQuery = "";
        _statusFilter = "All";
        Notify(nameof(SearchQuery));
        Notify(nameof(IsFilterAll));
        Notify(nameof(IsFilterSuccess));
        Notify(nameof(IsFilterWarning));
        Notify(nameof(IsFilterError));
        ApplyFilter();
    }

    private void RebuildResults()
    {
        _allResults = _snapshot?.Results
            .Select(result => new DiagnosticResultViewModel(result, TechnicalRedacted)).ToArray() ?? [];
        Notify(nameof(Results));
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        _filteredResults = _allResults.Where(item => item.Matches(_searchQuery, _statusFilter)).ToArray();
        if (SelectedResult is not null && !_filteredResults.Contains(SelectedResult))
            SelectedResult = null;
        Notify(nameof(FilteredResults));
        Notify(nameof(HasFilteredResults));
        Notify(nameof(HasActiveFilter));
        ClearFilterCommand.Refresh();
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
        $"{Strings.Number(milliseconds / 1000, "0.0")} {Strings.T("ثانیه", "s")}";

    private void ReportUnexpected(Exception exception)
    {
        Trace.TraceError(exception.ToString());
        Message = Strings.T("عملیات کامل نشد. دوباره امتحان کنید.", "Operation did not complete. Please try again.");
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
