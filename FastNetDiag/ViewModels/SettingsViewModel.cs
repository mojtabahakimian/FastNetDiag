using System.Globalization;
using System.IO;
using FastNetDiag.Infrastructure;
using FastNetDiag.Models;
using FastNetDiag.Services;

namespace FastNetDiag.ViewModels;

public sealed class SettingInput(string label) : ObservableObject
{
    private string _value = "";
    public string Label { get; } = label;
    public string Value { get => _value; set => Set(ref _value, value); }
}

public sealed class SettingsViewModel : ObservableObject
{
    private readonly ConfigService _service;
    private readonly CancellationToken _token;
    private readonly SettingInput _target = new("نام یا IP میزبان دمو");
    private readonly SettingInput _ports = new("پورت‌های TCP (جداشده با ویرگول)");
    private readonly SettingInput _http = new("نشانی وب عمومی");
    private readonly SettingInput _internal = new("نشانی وب داخلی (اختیاری)");
    private readonly SettingInput _domain = new("دامنهٔ آزمون DNS");
    private readonly SettingInput _ips = new("نشانی‌های IP آزمون اینترنت (جداشده با ویرگول)");
    private readonly SettingInput _ncsi = new("نشانی آزمون ورود به شبکه");
    private readonly SettingInput _body = new("متن مورد انتظار آزمون ورود به شبکه");
    private readonly SettingInput _timeout = new("مهلت هر آزمون، به میلی‌ثانیه");
    private readonly SettingInput _budget = new("مهلت کل آزمون‌ها، به میلی‌ثانیه");
    private string _message = "";
    private string _path = "";
    private bool _ready;
    private bool _saving;

    public SettingsViewModel(ConfigService service, CancellationToken token)
    {
        _service = service;
        _token = token;
        Fields = [_target, _ports, _http, _internal, _domain, _ips, _ncsi, _body, _timeout, _budget];
        ResetCommand = new(() =>
        {
            _resetAdvanced = true;
            LoadFields(new AppConfig());
            Message = "مقادیر پیش‌فرض در فرم قرار گرفت. برای اعمال، ذخیره کنید.";
        }, () => CanEdit);
        ValidateCommand = new(() =>
        {
            if (ReadForm() is not null)
                Message = "مقادیر معتبرند.";
        }, () => CanEdit);
        SaveCommand = new(SaveAsync, _ => Message = "ذخیرهٔ تنظیمات ممکن نبود.", () => CanEdit);
    }

    public IReadOnlyList<SettingInput> Fields { get; }
    private bool _resetAdvanced;
    public AppConfig Current { get; private set; } = new();
    public string Message { get => _message; private set => Set(ref _message, value); }
    public string SavedPath { get => _path; private set => Set(ref _path, value); }
    public bool CanEdit => _ready && !_saving;
    public RelayCommand ResetCommand { get; }
    public RelayCommand ValidateCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }

    public void Initialize(ConfigLoadResult result)
    {
        Current = result.Config;
        LoadFields(result.Config);
        Message = result.Notice ?? "";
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
        Message = string.Join('\n', errors);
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
            Message = "تنظیمات ذخیره شد و در اجرای بعدی عیب‌یابی استفاده می‌شود.";
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            Message = "فایل تنظیمات ذخیره نشد. دسترسی نوشتن و فضای دیسک را بررسی کنید.";
        }
        finally
        {
            _saving = false;
            RefreshControls();
        }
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
