using System.Net;
using FastNetDiag.Resources;

namespace FastNetDiag.Models;

public sealed record AppConfig
{
    public string TargetHost { get; init; } = "192.168.1.10";
    public int[] TcpPorts { get; init; } = [80, 443, 1433, 3389];
    public string HttpUrl { get; init; } = "https://www.microsoft.com";
    public string? InternalApiUrl { get; init; } = "http://192.168.1.10:80";
    public string DnsTestDomain { get; init; } = "microsoft.com";
    public string[] ExternalPingIps { get; init; } = ["1.1.1.1", "8.8.8.8"];
    public string NcsiUrl { get; init; } = "http://www.msftconnecttest.com/connecttest.txt";
    public string ExpectedNcsiBody { get; init; } = "Microsoft Connect Test";
    public int TimeoutMs { get; init; } = 1500;
    public int TotalProbeBudgetMs { get; init; } = 2000;
    public bool ScanSubnet { get; init; }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(TargetHost) || Uri.CheckHostName(TargetHost) == UriHostNameType.Unknown)
            errors.Add(Strings.T(
                "نام یا IP میزبان دمو را بدون طرح نشانی یا شمارهٔ پورت وارد کنید.",
                "Enter the demo host name or IP without URL scheme or port number."));
        if (TcpPorts is not { Length: >= 1 and <= 32 } || TcpPorts.Any(port => port is < 1 or > 65535))
            errors.Add(Strings.T(
                "۱ تا ۳۲ پورت TCP با شمارهٔ ۱ تا ۶۵۵۳۵ وارد کنید.",
                "Enter 1 to 32 TCP ports between 1 and 65535."));
        if (!IsWebUrl(HttpUrl))
            errors.Add(Strings.T(
                "نشانی وب عمومی باید یک نشانی کامل HTTP یا HTTPS باشد.",
                "Public Web URL must be a full HTTP or HTTPS URL."));
        if (!string.IsNullOrWhiteSpace(InternalApiUrl) && !IsWebUrl(InternalApiUrl))
            errors.Add(Strings.T(
                "نشانی وب داخلی را خالی بگذارید یا یک نشانی کامل HTTP یا HTTPS وارد کنید.",
                "Leave Internal Web URL empty or enter a full HTTP or HTTPS URL."));
        if (string.IsNullOrWhiteSpace(DnsTestDomain) || Uri.CheckHostName(DnsTestDomain) != UriHostNameType.Dns)
            errors.Add(Strings.T(
                "برای آزمون DNS یک نام دامنه وارد کنید.",
                "Enter a valid domain name for the DNS check."));
        if (ExternalPingIps is not { Length: >= 1 and <= 8 } || ExternalPingIps.Any(value => !IPAddress.TryParse(value, out _)))
            errors.Add(Strings.T(
                "برای آزمون اینترنت ۱ تا ۸ نشانی IP معتبر وارد کنید.",
                "Enter 1 to 8 valid IP addresses for internet reachability probes."));
        if (!IsWebUrl(NcsiUrl))
            errors.Add(Strings.T(
                "نشانی آزمون ورود به شبکه باید یک نشانی کامل HTTP یا HTTPS باشد.",
                "Captive portal probe URL must be a full HTTP or HTTPS URL."));
        if (string.IsNullOrWhiteSpace(ExpectedNcsiBody) || ExpectedNcsiBody.Length > 2048)
            errors.Add(Strings.T(
                "متن مورد انتظار آزمون ورود به شبکه باید ۱ تا ۲۰۴۸ نویسه داشته باشد.",
                "Expected captive portal body must be 1 to 2048 characters."));
        if (TimeoutMs is < 100 or > 15000)
            errors.Add(Strings.T(
                "مهلت هر آزمون باید بین ۱۰۰ و ۱۵۰۰۰ میلی‌ثانیه باشد.",
                "Per-probe timeout must be between 100 and 15000 ms."));
        if (TotalProbeBudgetMs is < 250 or > 20000)
            errors.Add(Strings.T(
                "مهلت کل آزمون‌ها باید بین ۲۵۰ و ۲۰۰۰۰ میلی‌ثانیه باشد.",
                "Total probe budget must be between 250 and 20000 ms."));
        return errors;
    }

    private static bool IsWebUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https" && uri.Host.Length > 0 && uri.Port > 0 && uri.UserInfo.Length == 0;
}
