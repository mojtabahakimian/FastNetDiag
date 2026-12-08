using System.Globalization;
using FastNetDiag.Models;

namespace FastNetDiag.Resources;

public static class Strings
{
    public static string Status(DiagnosticStatus status) => status switch
    {
        DiagnosticStatus.Running => "در حال بررسی",
        DiagnosticStatus.Success => "موفق",
        DiagnosticStatus.Warning => "هشدار",
        DiagnosticStatus.Error => "ناموفق",
        DiagnosticStatus.Skipped => "انجام نشد",
        DiagnosticStatus.Cancelled => "لغو شد",
        _ => "نامشخص"
    };

    public static string Verdict(VerdictStatus status) => status switch
    {
        VerdictStatus.Healthy => "سالم",
        VerdictStatus.Warning => "هشدار",
        VerdictStatus.Critical => "بحرانی",
        _ => "نامشخص"
    };

    public static string Privilege(PrivilegeState privilege) =>
        privilege == PrivilegeState.Administrator ? "مدیر سیستم" : "کاربر عادی";

    public static string Number(double value, string format = "0.#") =>
        string.Concat(value.ToString(format, CultureInfo.InvariantCulture).Select(c =>
            c is >= '0' and <= '9' ? (char)('۰' + c - '0') : c is '.' ? '٫' : c));

    public static string OnOff(bool value) => value ? "فعال" : "غیرفعال";
}
