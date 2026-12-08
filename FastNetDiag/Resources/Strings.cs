using System.Globalization;
using FastNetDiag.Models;

namespace FastNetDiag.Resources;

public static class Strings
{
    private static volatile bool _isEnglish;

    public static bool IsEnglish
    {
        get => _isEnglish;
        set => _isEnglish = value;
    }

    public static string T(string fa, string en) => IsEnglish ? en : fa;

    public static string Unknown => T("نامشخص", "Unknown");
    public static string CategoryDemo => T("سرویس دمو", "Demo Service");
    public static string CategoryLocal => T("شبکهٔ محلی", "Local Network");
    public static string CategoryInternet => T("اینترنت", "Internet");

    public static string Status(DiagnosticStatus status) => status switch
    {
        DiagnosticStatus.Running => T("در حال بررسی", "Running"),
        DiagnosticStatus.Success => T("موفق", "Passed"),
        DiagnosticStatus.Warning => T("هشدار", "Warning"),
        DiagnosticStatus.Error => T("ناموفق", "Failed"),
        DiagnosticStatus.Skipped => T("انجام نشد", "Skipped"),
        DiagnosticStatus.Cancelled => T("لغو شد", "Cancelled"),
        _ => Unknown
    };

    public static string Verdict(VerdictStatus status) => status switch
    {
        VerdictStatus.Healthy => T("سالم", "Healthy"),
        VerdictStatus.Warning => T("هشدار", "Warning"),
        VerdictStatus.Critical => T("بحرانی", "Critical"),
        _ => Unknown
    };

    public static string Privilege(PrivilegeState privilege) =>
        privilege == PrivilegeState.Administrator
            ? T("مدیر سیستم", "Administrator")
            : T("کاربر عادی", "Standard User");

    public static string Number(double value, string format = "0.#")
    {
        var text = value.ToString(format, CultureInfo.InvariantCulture);
        return IsEnglish
            ? text
            : string.Concat(text.Select(c => c is >= '0' and <= '9' ? (char)('۰' + c - '0') : c is '.' ? '٫' : c));
    }

    public static string OnOff(bool value) => value ? T("فعال", "Enabled") : T("غیرفعال", "Disabled");
}
