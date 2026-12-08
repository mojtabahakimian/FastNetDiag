using System.Globalization;
using System.IO;
using FastNetDiag.Infrastructure;
using FastNetDiag.Models;
using FastNetDiag.Resources;
using FastNetDiag.Services;

namespace FastNetDiag.ViewModels;

public sealed class SettingInput(Func<string> label) : ObservableObject
{
    private string _value = "";
    public string Label => label();
    public string Value { get => _value; set => Set(ref _value, value); }
    public void RefreshLabel() => Notify(nameof(Label));
}

public sealed class SettingsViewModel : ObservableObject
{
    private readonly ConfigService _service;
    private readonly CancellationToken _token;
    private readonly SettingInput _target = new(() => Strings.T("نام یا IP میزبان دمو", "Demo host name or IP"));
    private readonly SettingInput _ports = new(() => Strings.T("پورت‌های TCP (جداشده با ویرگول)", "TCP ports (comma-separated)"));
    private readonly SettingInput _http = new(() => Strings.T("نشانی وب عمومی", "Public web URL"));
    private readonly SettingInput _internal = new(() => Strings.T("نشانی وب داخلی (اختیاری)", "Internal web URL (optional)"));
    private readonly SettingInput _domain = new(() => Strings.T("دامنهٔ آزمون DNS", "DNS test domain"));
    private readonly SettingInput _ips = new(() => Strings.T("نشانی‌های IP آزمون اینترنت (جداشده با ویرگول)", "Internet test IPs (comma-separated)"));
    private readonly SettingInput _ncsi = new(() => Strings.T("نشانی آزمون ورود به شبکه", "Captive portal probe URL"));
    private readonly SettingInput _body = new(() => Strings.T("متن مورد انتظار آزمون ورود به شبکه", "Expected captive portal body"));
    private readonly SettingInput _timeout = new(() => Strings.T("مهلت هر آزمون، به میلی‌ثانیه", "Per-probe timeout (ms)"));
    private readonly SettingInput _budget = new(() => Strings.T("مهلت کل آزمون‌ها، به میلی‌ثانیه", "Total probe budget (ms)"));
    private string _message = "";
    private string _messageKind = "Info";
    private string _path = "";
    private bool _ready;
    private bool _saving;

    public SettingsViewModel(ConfigService service, CancellationToken token, UiStrings? ui = null)
    {
        _service = service;
        _token = token;
        Ui = ui ?? new UiStrings();
        Fields = [_target, _ports, _http, _internal, _domain, _ips, _ncsi, _body, _timeout, _budget];
        ResetCommand = new(() =>
        {
            _resetAdvanced = true;
            LoadFields(new AppConfig());
            SetMessage(Strings.T("مقادیر پیش‌فرض در فرم قرار گرفت. برای اعمال، ذخیره کنید.", "Default values loaded. Click Save to apply."), "Info");
        }, () => CanEdit);
        ValidateCommand = new(() =>
        {
            if (ReadForm() is not null)
                SetMessage(Strings.T("مقادیر معتبرند.", "Settings are valid."), "Success");
        }, () => CanEdit);
        SaveCommand = new(SaveAsync, _ => SetMessage(Strings.T("ذخیرهٔ تنظیمات ممکن نبود.", "Could not save settings."), "Error"), () => CanEdit);
    }

    public UiStrings Ui { get; }
    public IReadOnlyList<SettingInput> Fields { get; }
    private bool _resetAdvanced;
    public AppConfig Current { get; private set; } = new();
    public string Message { get => _message; private set => Set(ref _message, value); }
    public string MessageKind { get => _messageKind; private set => Set(ref _messageKind, value); }
    public string SavedPath { get => _path; private set => Set(ref _path, value); }
    public bool CanEdit => _ready && !_saving;
    public RelayCommand ResetCommand { get; }
    public RelayCommand ValidateCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }

    public void RefreshLanguage()
    {
        foreach (var field in Fields)
            field.RefreshLabel();
        if (!string.IsNullOrEmpty(Message))
            SetMessage("", "Info");
    }

    public void Initialize(ConfigLoadResult result)
    {
        Current = result.Config;
        LoadFields(result.Config);
        SetMessage(result.Notice ?? "", string.IsNullOrWhiteSpace(result.Notice) ? "Info" : "Error");
        _ready = true;
        RefreshControls();
    }

    private void LoadFields(AppConfig config)
    {
        _target.Value = config.TargetHost;
        _ports.Value = string.Join(", ", config.TcpPorts);
        _http.Value = config.HttpUrl;
        _internal.Value = config.InternalApiUrl ?? "";
        _domain.Value = config.DnsTestDomain;
        _ips.Value = string.Join(", ", config.ExternalPingIps);
        _ncsi.Value = config.NcsiUrl;
        _body.Value = config.ExpectedNcsiBody;
        _timeout.Value = config.TimeoutMs.ToString(CultureInfo.InvariantCulture);
        _budget.Value = config.TotalProbeBudgetMs.ToString(CultureInfo.InvariantCulture);
    }

    private AppConfig? ReadForm()
    {
        var config = Current with
        {
            TargetHost = NormalizeDigits(_target.Value.Trim()),
            TcpPorts = Split(_ports.Value).Select(ReadInt).ToArray(),
            HttpUrl = _http.Value.Trim(),
            InternalApiUrl = string.IsNullOrWhiteSpace(_internal.Value) ? null : _internal.Value.Trim(),
            DnsTestDomain = _domain.Value.Trim(),
            ExternalPingIps = Split(_ips.Value).Select(NormalizeDigits).ToArray(),
            NcsiUrl = _ncsi.Value.Trim(),
            ExpectedNcsiBody = _body.Value,
            TimeoutMs = ReadInt(_timeout.Value),
            TotalProbeBudgetMs = ReadInt(_budget.Value),
            ScanSubnet = !_resetAdvanced && Current.ScanSubnet
        };
        var errors = config.Validate();
        if (errors.Count == 0)
            return config;
        SetMessage(string.Join('\n', errors), "Error");
        return null;
    }

    private async Task SaveAsync()
    {
        var config = ReadForm();
        if (config is null)
            return;
        _saving = true;
        RefreshControls();
        try
        {
            SavedPath = await Task.Run(() => _service.SaveAsync(config, _token), _token);
            Current = config;
            _resetAdvanced = false;
            SetMessage(Strings.T("تنظیمات ذخیره شد و در اجرای بعدی عیب‌یابی استفاده می‌شود.", "Settings saved and will apply on the next diagnostic run."), "Success");
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            SetMessage(Strings.T("فایل تنظیمات ذخیره نشد. دسترسی نوشتن و فضای دیسک را بررسی کنید.", "Failed to save settings. Check write permissions and disk space."), "Error");
        }
        finally
        {
            _saving = false;
            RefreshControls();
        }
    }

    private void SetMessage(string text, string kind)
    {
        MessageKind = kind;
        Message = text;
    }

    private void RefreshControls()
    {
        Notify(nameof(CanEdit));
        ValidateCommand.Refresh();
        ResetCommand.Refresh();
        SaveCommand.Refresh();
    }

    private static string[] Split(string value) => value.Split([',', '،', ';', '؛', '\n'],
        StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static int ReadInt(string value) =>
        int.TryParse(NormalizeDigits(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static string NormalizeDigits(string value) => string.Concat(value.Select(c => c switch
    {
        >= '۰' and <= '۹' => (char)('0' + c - '۰'),
        >= '٠' and <= '٩' => (char)('0' + c - '٠'),
        _ => c
    }));
}
