using System.Net;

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
            errors.Add("نام یا IP میزبان دمو را بدون طرح نشانی یا شمارهٔ پورت وارد کنید.");
        if (TcpPorts is not { Length: >= 1 and <= 32 } || TcpPorts.Any(port => port is < 1 or > 65535))
            errors.Add("۱ تا ۳۲ پورت TCP با شمارهٔ ۱ تا ۶۵۵۳۵ وارد کنید.");
        if (!IsWebUrl(HttpUrl))
            errors.Add("نشانی وب عمومی باید یک نشانی کامل HTTP یا HTTPS باشد.");
        if (!string.IsNullOrWhiteSpace(InternalApiUrl) && !IsWebUrl(InternalApiUrl))
            errors.Add("نشانی وب داخلی را خالی بگذارید یا یک نشانی کامل HTTP یا HTTPS وارد کنید.");
        if (string.IsNullOrWhiteSpace(DnsTestDomain) || Uri.CheckHostName(DnsTestDomain) != UriHostNameType.Dns)
            errors.Add("برای آزمون DNS یک نام دامنه وارد کنید.");
        if (ExternalPingIps is not { Length: >= 1 and <= 8 } || ExternalPingIps.Any(value => !IPAddress.TryParse(value, out _)))
            errors.Add("برای آزمون اینترنت ۱ تا ۸ نشانی IP معتبر وارد کنید.");
        if (!IsWebUrl(NcsiUrl))
            errors.Add("نشانی آزمون ورود به شبکه باید یک نشانی کامل HTTP یا HTTPS باشد.");
        if (string.IsNullOrWhiteSpace(ExpectedNcsiBody) || ExpectedNcsiBody.Length > 2048)
            errors.Add("متن مورد انتظار آزمون ورود به شبکه باید ۱ تا ۲۰۴۸ نویسه داشته باشد.");
        if (TimeoutMs is < 100 or > 15000)
            errors.Add("مهلت هر آزمون باید بین ۱۰۰ و ۱۵۰۰۰ میلی‌ثانیه باشد.");
        if (TotalProbeBudgetMs is < 250 or > 20000)
            errors.Add("مهلت کل آزمون‌ها باید بین ۲۵۰ و ۲۰۰۰۰ میلی‌ثانیه باشد.");
        return errors;
    }

    private static bool IsWebUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https" && uri.Host.Length > 0 && uri.Port > 0 && uri.UserInfo.Length == 0;
}
