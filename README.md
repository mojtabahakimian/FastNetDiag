# FastNetDiag

[دریافت نسخهٔ اجرایی ویندوز](https://github.com/mojtabahakimian/FastNetDiag/releases/latest)

ابزار همراه ارائه برای عیب‌یابی شبکه در ویندوز ۱۰ و ۱۱ نسخهٔ ۶۴ بیتی. متن برنامه فارسی و راست‌به‌چپ است. نشانی‌ها، IPها و مقادیر فنی در فرم تنظیمات چپ‌به‌راست نمایش داده می‌شوند. بخش‌های سیستمی ویندوز، از جمله پنجرهٔ ذخیرهٔ فایل و درخواست دسترسی مدیر، از زبان ویندوز پیروی می‌کنند.

## اجرا

۱. هر دو فایل `FastNetDiag.exe` و `appsettings.json` را از بستهٔ مستقل در یک پوشه استخراج کنید.

۲. `FastNetDiag.exe` را باز کنید. برای نسخهٔ مستقل نیازی به نصب .NET Desktop Runtime نیست. عیب‌یابی هنگام باز شدن برنامه شروع می‌شود.

۳. در «تنظیمات»، نام یا IP سرویس دمو، پورت‌ها و نشانی‌های وب را متناسب با ارائهٔ خود وارد و ذخیره کنید. پیش‌فرض سرویس دمو `192.168.1.10` است.

- با **F5** آزمون را اجرا کنید و با **Esc** یا دکمهٔ «لغو» آن را متوقف کنید.
- «کپی گزارش» در نمای ساده، به‌صورت پیش‌فرض، فقط نتیجه، مدت و اقدام‌های پیشنهادی را کپی می‌کند. انتخاب «نمایش جزئیات حساس در گزارش» همان جزئیات را به متن کپی‌شده نیز می‌افزاید.
- «پنهان‌کردن جزئیات حساس» در نمای فنی بر جدول آزمون‌ها و گزارشِ نمایشی، ذخیره‌شده و کپی‌شده اعمال می‌شود.
- برنامه با سطح دسترسی فراخواننده اجرا می‌شود. برای تمدید DHCP فقط پردازش مربوط به همان اقدام درخواست دسترسی مدیر می‌کند.
- اگر فایل تنظیمات وجود نداشته باشد ساخته می‌شود. اگر نوشتن کنار برنامه ممکن نباشد، فایل زیر `%AppData%\FastNetDiag\appsettings.json` ذخیره می‌شود و در اجراهای بعدی اولویت دارد.

## درخت پروژه

```text
FastNetDiag/
  FastNetDiag.csproj
  app.manifest
  appsettings.json
  App.xaml
  App.xaml.cs
  MainWindow.xaml
  MainWindow.xaml.cs
  Analysis/
    RootCauseAnalyzer.cs
  Checks/
    AdapterInventoryCheck.cs
    DnsResolutionCheck.cs
    FirewallStatusCheck.cs
    GatewayPingCheck.cs
    HttpReachabilityCheck.cs
    IDiagnosticCheck.cs
    InternetReachabilityCheck.cs
    NcsiCaptivePortalCheck.cs
    ProxyCheck.cs
    TargetPortCheck.cs
    VpnHeuristicCheck.cs
  Infrastructure/
    AsyncRelayCommand.cs
    ObservableObject.cs
    RelayCommand.cs
    UiDispatcher.cs
  Models/
    AppConfig.cs
    DiagnosticResult.cs
    DiagnosticSnapshot.cs
    DiagnosticStatus.cs
    PrivilegeState.cs
    RootCauseResult.cs
  Native/
    NativeDns.cs
    NativeFirewall.cs
  Properties/PublishProfiles/
    win-x64.pubxml
  Remediation/
    AdminFixAction.cs
    DisableProxyAction.cs
    FlushDnsAction.cs
    IRemediationAction.cs
    OpenCaptivePortalAction.cs
    OpenNetworkSettingsAction.cs
  Resources/
    Strings.cs
  Services/
    AdminRelaunchService.cs
    ConfigService.cs
    DiagnosticOrchestrator.cs
    HttpClientProvider.cs
    PrivilegeService.cs
    ReportService.cs
  ViewModels/
    DiagnosticResultViewModel.cs
    MainViewModel.cs
    SettingsViewModel.cs
  Views/
    SettingsView.xaml
    SettingsView.xaml.cs
    SimpleModeView.xaml
    SimpleModeView.xaml.cs
    TechnicalModeView.xaml
    TechnicalModeView.xaml.cs
```

## ساخت و انتشار

دستورها را در پوشهٔ دارای `FastNetDiag.csproj` اجرا کنید.

### ساخت

```powershell
dotnet build -c Release
```

### نسخهٔ مستقل

```powershell
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:PublishTrimmed=false /p:PublishReadyToRun=true
```

پروفایل معادل با `dotnet publish -p:PublishProfile=win-x64` اجرا می‌شود.

### نسخهٔ وابسته به .NET Desktop Runtime 8

```powershell
dotnet publish -c Release -r win-x64 --self-contained false /p:PublishSingleFile=true /p:PublishTrimmed=false
```

خروجی انتشار در `bin\Release\net8.0-windows\win-x64\publish` قرار می‌گیرد. فایل JSON جداگانه کنار فایل اجرایی قرار می‌گیرد تا قابل ویرایش باشد.

## آزمون رگرسیون

از ریشهٔ مخزن اجرا کنید:

```powershell
dotnet run --project FastNetDiag.ReviewTests/FastNetDiag.ReviewTests.csproj -c Release
```

این پروژه آزمون‌ها را با یک برنامهٔ کنسولی WPF روی ویندوز اجرا می‌کند. در صورت شکست آزمون، کد خروج غیرصفر است. گردش کار Windows CI همین فرمان را پس از ساخت پروژه برای push و pull request اجرا می‌کند.

## چک‌لیست آزمون دستی

| سناریو | نتیجهٔ مورد انتظار |
|---|---|
| وای‌فای خاموش، بدون اتصال جایگزین | گزارش نبود رابط فعال و پیشنهاد باز کردن تنظیمات شبکه |
| کابل اترنت جدا، بدون اتصال جایگزین | اجرای عیب‌یابی بدون توقف برنامه و نمایش وضعیت قطع اتصال |
| سرور DNS اشتباه | اگر دسترسی با IP برقرار باشد، نمایش اختلال DNS و پیشنهاد پاک‌کردن حافظهٔ نهان |
| پراکسی دستی روی `127.0.0.1:9999` بدون سرویس محلی | آزمون پراکسی ناموفق، همراه با اقدام غیرفعال‌کردن پراکسی دستی در صورت تشخیص علت |
| نشانی آزمون ورود با پاسخ `302` | هشدار ورود به شبکه و دکمهٔ باز کردن نشانی آزمون در مرورگر |
| پورت بسته روی میزبان دمو | نتیجهٔ ناموفق برای همان پورت در نمای فنی |
| VPN روشن و خاموش | تغییر در وضعیت تخمینی VPN و نمایش نتیجهٔ آزمون‌ها بر اساس اتصال جاری |
| اجرا با دسترسی عادی و مدیر | نمایش سطح دسترسی درست و درخواست دسترسی مدیر فقط هنگام اقدامِ نیازمند آن یا انتخاب اجرای دوباره با دسترسی مدیر |
| نبود `appsettings.json` در یک نسخهٔ آزمایشی با پوشهٔ قابل‌نوشتن | ساخته‌شدن فایل پیش‌فرض و شروع عیب‌یابی |
| پوشهٔ برنامه فقط‌خواندنی | ذخیره در `%AppData%\FastNetDiag` و بازیابی تنظیمات پس از راه‌اندازی دوباره |

## مراحل پیاده‌سازی

- **مرحلهٔ ۱ تحویل شد.** سه نمای فارسی WPF، تنظیماتِ قابل اعتبارسنجی و ذخیره، آزمون‌های موازیِ دارای مهلت و امکان لغو، تحلیل علت محتمل، گزارش ساده و فنی و انتشار مستقل و وابسته.
- **بخشی از مرحلهٔ ۲ تحویل شد.** خواندن وضعیت دیوار آتش از Windows Firewall COM و پاک‌کردن حافظهٔ نهان DNS از DLL ویندوز پیاده شده است. موجودی رابط‌ها فعلاً از API مدیریت‌شدهٔ .NET می‌آید و برای جایگزینی با `GetAdaptersAddresses` پشت رابط جداگانه قرار دارد. نمایش کامل رابط‌های غیرفعال، SSID و قدرت سیگنال و Network List Manager برای مرحلهٔ بعد مانده‌اند.
- **بخشی از مرحلهٔ ۳ تحویل شد.** پاک‌کردن DNS، غیرفعال‌کردن پراکسی دستی WinINET، بازکردن صفحهٔ ورود و تنظیمات شبکه و تمدید DHCP برای رابط انتخاب‌شده پیاده شده‌اند. راه‌اندازی دوبارهٔ رابط، تغییر پروفایل شبکه، قانون دیوار آتش و بازنشانی Winsock می‌مانند. تنظیمات خودکار پراکسی و متغیرهای محیطی در تشخیص لحاظ می‌شوند. اقدام غیرفعال‌کردن پراکسی روی پیکربندی دستی کاربر فعلی عمل می‌کند.
- **آزمون‌های پس‌زمینهٔ مرحلهٔ بعد.** مسیر‌یابی پرش‌ها و پیمایش زیرشبکه پیاده نشده‌اند. کلید `ScanSubnet` برای سازگاری در JSON نگه داشته شده و در این نسخه اثری ندارد.

## آزمون‌های انجام‌شده

آزمون‌های محلی پاسخ ICMP، DNS، TCP، HTTP و NCSI، تغییر مسیر صفحهٔ ورود، پورت بسته، دامنهٔ نامعتبر، پراکسی خراب و پراکسی بی‌پاسخ، محدودیت زمانی، لغو، پنهان‌سازی IP در گزارش‌ها، ایجاد تنظیمات پیش‌فرض و ذخیره و بارگذاری دوباره را پوشش دادند. حالت‌های بدون رابط و APIPA با ورودی شبیه‌سازی‌شده به تحلیلگر آزموده شدند. آزمون فیزیکی شبکه، تأیید چیدمان در مقیاس نمایش ۱۵۰٪ و اجرای اقدام‌های تغییردهندهٔ شبکه در چک‌لیست دستی باقی می‌مانند.
