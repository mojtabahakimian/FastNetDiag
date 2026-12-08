using System.Windows;
using FastNetDiag.Infrastructure;

namespace FastNetDiag.Resources;

public sealed class UiStrings : ObservableObject
{
    public bool IsEnglish => Strings.IsEnglish;
    public FlowDirection TextFlowDirection => Strings.IsEnglish ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;

    public string WindowTitle => Strings.T("FastNetDiag | عیب‌یابی شبکه", "FastNetDiag | Network Diagnostics");
    public string NavGroupName => Strings.T("ناوبری بخش‌ها", "Section navigation");
    public string NavOverview => Strings.T("نمای ساده", "Overview");
    public string NavTechnical => Strings.T("نمای فنی", "Technical");
    public string NavSettings => Strings.T("تنظیمات", "Settings");
    public string ShortcutHint => Strings.T("F5 اجرای آزمون · Esc لغو", "F5 Run · Esc Cancel");
    public string ElapsedName => Strings.T("زمان سپری‌شده", "Elapsed time");
    public string RunButton => Strings.T("اجرای عیب‌یابی", "Run Diagnostics");
    public string RunTooltip => Strings.T("اجرای دوباره عیب‌یابی (F5)", "Run diagnostics again (F5)");
    public string CancelButton => Strings.T("لغو", "Cancel");
    public string CancelTooltip => Strings.T("توقف آزمون جاری (Esc)", "Stop current scan (Esc)");
    public string AdminButton => Strings.T("دسترسی مدیر", "Run as Admin");
    public string AdminName => Strings.T("اجرای دوباره با دسترسی مدیر", "Restart as Administrator");
    public string AdminTooltip => Strings.T("راه‌اندازی مجدد برنامه با دسترسی مدیر سیستم", "Restart application with Administrator privileges");
    public string DismissNoticeName => Strings.T("بستن اعلان تنظیمات", "Dismiss configuration notice");
    public string DismissMessageName => Strings.T("بستن پیام وضعیت", "Dismiss status message");

    public string RunAgainButton => Strings.T("اجرای دوباره عیب‌یابی", "Run Diagnostics Again");
    public string MeasuredSummaryTitle => Strings.T("خلاصهٔ وضعیت اندازه‌گیری‌شده", "Measured Summary");
    public string TotalDurationLabel => Strings.T("مدت کل عیب‌یابی", "Total scan duration");
    public string StageDurationsLabel => Strings.T("زمان خواندن محلی / آزمون موازی", "Local inspect / Parallel probes");
    public string AdaptersLabel => Strings.T("رابط‌های شبکه شناسایی‌شده", "Detected network adapters");
    public string ProxyLabel => Strings.T("پراکسی دستی ویندوز", "Windows manual proxy");
    public string VpnLabel => Strings.T("تونل VPN (تخمینی)", "VPN tunnel (estimated)");
    public string FirewallLabel => Strings.T("دیوار آتش ویندوز", "Windows Firewall");
    public string CopyReportButton => Strings.T("کپی گزارش", "Copy Report");
    public string IncludeSensitiveCheck => Strings.T("نمایش جزئیات حساس در گزارش", "Include sensitive details in report");
    public string SimpleDetailsBoxName => Strings.T("جزئیات کامل گزارش ساده", "Overview report details");
    public string RecommendedActionsTitle => Strings.T("اقدام‌های پیشنهادی", "Recommended Actions");
    public string RecommendedActionsSubtitle => Strings.T(
        "هر گزینهٔ دارای دکمه، اقدام مربوط را اجرا کرده و شبکه را دوباره می‌سنجد.",
        "Items with a button apply the fix and re-run diagnostics.");
    public string AdminHelpText => Strings.T("به دسترسی مدیر نیاز دارد", "Requires administrator privileges");
    public string AdminToolTip => Strings.T(
        "اجرای این اقدام نیاز به تأیید دسترسی مدیر سیستم دارد",
        "Applying this fix requires UAC administrator approval");

    public string TechEmptyTitle => Strings.T("داده‌های فنی هنوز آماده نیستند", "Technical data is not ready yet");
    public string CtxAdapters => Strings.T("رابط‌ها:", "Adapters:");
    public string CtxProxy => Strings.T("پراکسی دستی:", "Manual proxy:");
    public string CtxVpn => Strings.T("تونل VPN (تخمینی):", "VPN tunnel (est.):");
    public string CtxFirewall => Strings.T("دیوار آتش:", "Firewall:");
    public string HideSensitiveCheck => Strings.T("پنهان‌کردن جزئیات حساس", "Hide sensitive details");
    public string CopyTechName => Strings.T("کپی گزارش فنی", "Copy technical report");
    public string SaveLogButton => Strings.T("ذخیرهٔ فایل", "Save Report");
    public string SaveLogName => Strings.T("ذخیرهٔ گزارش فنی", "Save technical report");
    public string SearchPlaceholder => Strings.T("جستجو در آزمون‌ها...", "Search checks...");
    public string SearchName => Strings.T("جستجو در آزمون‌ها", "Search diagnostic checks");
    public string FilterAll => Strings.T("همه", "All");
    public string FilterSuccess => Strings.T("موفق", "Passed");
    public string FilterWarning => Strings.T("هشدار", "Warning");
    public string FilterError => Strings.T("ناموفق", "Failed");
    public string GridName => Strings.T("نتیجهٔ آزمون‌های شبکه", "Network diagnostic check results");
    public string CopySelectedSummaryMenu => Strings.T("کپی خلاصهٔ سطر انتخاب‌شده", "Copy selected summary");
    public string CopySelectedTechMenu => Strings.T("کپی جزئیات فنی سطر", "Copy selected details");
    public string ColTest => Strings.T("آزمون", "Check");
    public string ColCategory => Strings.T("دسته", "Category");
    public string ColStatus => Strings.T("وضعیت", "Status");
    public string ColLatency => Strings.T("تأخیر (ms)", "Latency (ms)");
    public string ColJitter => Strings.T("نوسان (ms)", "Jitter (ms)");
    public string ColLoss => Strings.T("افت", "Loss");
    public string ColSummary => Strings.T("جزئیات", "Details");
    public string EmptyFilterTitle => Strings.T("هیچ آزمونی با فیلتر یا جستجوی فعلی مطابقت ندارد.", "No checks match the current filter.");
    public string EmptyFilterSubtitle => Strings.T("عبارت جستجو را تغییر دهید یا فیلتر وضعیت را به حالت همه برگردانید.", "Adjust your search query or reset the filter to All.");
    public string ClearFilterButton => Strings.T("پاک‌کردن فیلتر", "Clear Filter");
    public string InspectorTitle => Strings.T("جزئیات سطر انتخاب‌شده", "Selected Check Inspector");
    public string InspectorHint => Strings.T(
        "برای مشاهدهٔ جزئیات فنی هر آزمون، یک سطر را از جدول بالا انتخاب کنید.",
        "Select a row from the table above to inspect its technical details.");
    public string InspectorBoxName => Strings.T("جزئیات فنی سطر انتخاب‌شده", "Selected check technical details");
    public string RawReportTitle => Strings.T("متن گزارش فنی", "Technical Report");

    public string SettingsHeading => Strings.T("مقصدها و مهلت آزمون‌ها", "Targets & Probe Timeouts");
    public string SettingsHint => Strings.T(
        "مقادیر شبکه به‌صورت چپ‌به‌راست وارد می‌شوند. تغییرات پس از ذخیره در اجرای بعدی عیب‌یابی اعمال خواهند شد.",
        "Network values use left-to-right input. Saved changes apply on the next diagnostic run.");
    public string SaveButton => Strings.T("ذخیره", "Save");
    public string SaveSettingsName => Strings.T("ذخیره تنظیمات", "Save settings");
    public string ValidateButton => Strings.T("اعتبارسنجی", "Validate");
    public string ResetButton => Strings.T("بازنشانی به پیش‌فرض", "Reset to Defaults");

    public void Refresh() => Notify("");
}
