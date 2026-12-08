using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Analysis;

public sealed class RootCauseAnalyzer
{
    public RootCauseResult Analyze(DiagnosticSnapshot snapshot)
    {
        DiagnosticResult? Probe(string id) => snapshot.Results.FirstOrDefault(result => result.Id == id);
        bool Failed(string id) => Probe(id)?.Status == DiagnosticStatus.Error;
        bool Responded(string id) => Probe(id)?.Status is DiagnosticStatus.Success or DiagnosticStatus.Warning;
        bool ProxyProblem() => Probe("proxy")?.Status is DiagnosticStatus.Error or DiagnosticStatus.Warning ||
            snapshot.Proxy.InvalidSources.Count > 0;

        var adapter = snapshot.PrimaryPhysicalAdapter;
        var anyPhysical = snapshot.Adapters.Any(a => a.IsUp && !a.IsTunnel);
        var alternativeRoute = snapshot.Vpn.HasDefaultGateway || Responded("internet") ||
            Responded("http") || Responded("ncsi");
        if (Probe("adapters")?.Status != DiagnosticStatus.Success && !Responded("internet"))
            return new(VerdictStatus.Unknown,
                Strings.T("خواندن وضعیت رابط‌های شبکه ممکن نبود.", "Unable to read network adapter state."),
                [
                    new(Strings.T("تنظیمات شبکه را باز کنید.", "Open Windows network settings."), "network"),
                    new(Strings.T("عیب‌یابی را دوباره اجرا کنید.", "Run diagnostics again."), "run")
                ]);

        if (!anyPhysical && !alternativeRoute)
            return Critical(Strings.T("هیچ رابط فعالی برای اتصال به شبکه پیدا نشد.", "No active network adapter was found."),
                new(Strings.T("وای‌فای را روشن کنید یا کابل شبکه را وصل کنید.", "Turn on Wi-Fi or connect an Ethernet cable."), "network"),
                new(Strings.T("کابل یا داک را بررسی کنید.", "Check your Ethernet cable or dock.")),
                new(Strings.T("با نقطهٔ اتصال گوشی امتحان کنید.", "Test with a mobile hotspot.")));

        if (adapter is not null && (!adapter.HasRoutableAddress || adapter.Gateways.Length == 0) && !alternativeRoute)
            return Critical(
                Strings.T("رابط فعال نشانی یا دروازهٔ قابل‌استفاده ندارد. دریافت تنظیمات DHCP احتمالاً ناموفق بوده است.",
                    "Active adapter lacks a usable IP or gateway; DHCP likely failed."),
                new(Strings.T("وای‌فای را قطع و دوباره وصل کنید.", "Disconnect and reconnect Wi-Fi."), "network"),
                new(Strings.T("اجارهٔ نشانی IP را تمدید کنید.", "Renew your IP lease."), "renew"),
                new(Strings.T("با نقطهٔ اتصال گوشی امتحان کنید.", "Test with a mobile hotspot.")));

        if (Probe("gateway") is { Status: DiagnosticStatus.Error, PacketLossPercent: null or 100 } && !alternativeRoute)
            return Critical(
                Strings.T("دروازه به پینگ پاسخ نمی‌دهد. روتر یا نقطهٔ دسترسی را بررسی کنید.",
                    "Default gateway is unreachable. Check your router or access point."),
                new(Strings.T("وای‌فای را قطع و دوباره وصل کنید.", "Disconnect and reconnect Wi-Fi."), "network"),
                new(Strings.T("به نقطهٔ دسترسی نزدیک‌تر شوید.", "Move closer to the access point.")),
                new(Strings.T("با نقطهٔ اتصال گوشی امتحان کنید.", "Test with a mobile hotspot.")));

        if (Failed("internet") && Responded("gateway") && !Responded("http") && !Responded("ncsi") &&
            !snapshot.Vpn.HasDefaultGateway && !ProxyProblem())
        {
            if (snapshot.Results.Any(result => IsDemo(result) && result.Status == DiagnosticStatus.Success))
                return Warning(
                    Strings.T("آزمون‌های دسترسی عمومی موفق نبودند، اما دست‌کم یک مقصد دمو در دسترس است.",
                        "Public internet checks failed, but at least one demo endpoint is reachable."),
                    new(Strings.T("دمو را روی همین اتصال امتحان کنید.", "Test the demo service on this connection.")),
                    new(Strings.T("جزئیات آزمون‌ها را ببینید.", "Inspect check details."), "technical"));

            return Critical(
                Strings.T("دروازه پاسخ می‌دهد، اما مقصدهای آزمون اینترنت در دسترس نیستند.",
                    "Gateway responds, but internet test endpoints are unreachable."),
                new(Strings.T("با نقطهٔ اتصال گوشی امتحان کنید.", "Test with a mobile hotspot.")),
                new(Strings.T("اتصال اینترنت روتر یا محل ارائه را بررسی کنید.", "Check your router or ISP uplink.")),
                new(Strings.T("در صورت استفاده، اتصال VPN را دوباره برقرار کنید.", "Reconnect your VPN if applicable.")));
        }

        if (Responded("internet") && Failed("dns"))
            return Critical(
                Strings.T("اتصال با IP برقرار است، اما سامانهٔ DNS نتوانست نام دامنه را پیدا کند.",
                    "Direct IP reachability works, but DNS failed to resolve the domain."),
                new(Strings.T("حافظهٔ نهان DNS را پاک کنید.", "Flush DNS cache."), "flush-dns"),
                new(Strings.T("به یک شبکهٔ دیگر وصل شوید.", "Switch to another network."), "network"),
                new(Strings.T("در صورت نیاز به DNS سازمانی، دوباره به VPN وصل شوید.", "Reconnect corporate VPN if private DNS is required.")));

        if (Probe("ncsi")?.RecommendedActionIds?.Contains("portal") == true)
            return Warning(
                Strings.T("این شبکه احتمالاً برای دسترسی به اینترنت به ورود نیاز دارد.",
                    "This network appears to require captive portal sign-in."),
                new(Strings.T("صفحهٔ ورود شبکه را در مرورگر باز کنید.", "Open network sign-in page in browser."), "portal"),
                new(Strings.T("با نقطهٔ اتصال گوشی امتحان کنید.", "Test with a mobile hotspot.")));

        if (ProxyProblem())
        {
            FixSuggestion fix = snapshot.Proxy.WindowsEnabled
                ? new(Strings.T("پراکسی دستی کاربر فعلی را غیرفعال کنید.", "Disable current-user manual proxy."), "proxy-off")
                : new(Strings.T("مقدار متغیرهای محیطی پراکسی را بررسی کنید.", "Inspect proxy environment variables."));
            return Warning(
                Strings.T("تنظیمات پراکسی یا دسترسی به مقصد آن مشکل دارد.", "Proxy settings or endpoints appear misconfigured or unreachable."),
                fix,
                new(Strings.T("مرورگر را ببندید و دوباره باز کنید.", "Close and reopen your browser.")),
                new(Strings.T("اگر پراکسی سازمانی است، اتصال VPN را بررسی کنید.", "Check your VPN if this proxy is corporate.")));
        }

        if (snapshot.Vpn is { Active: true, HasDefaultGateway: true } && Failed("internet") && !Responded("http"))
            return Warning(
                Strings.T("ترافیک احتمالاً از مسیر VPN می‌گذرد و آزمون‌های اینترنت پاسخ نداده‌اند.",
                    "Traffic may be routed through a VPN while internet probes failed."),
                new(Strings.T("اتصال VPN را قطع و دوباره برقرار کنید.", "Disconnect and reconnect your VPN."), "network"),
                new(Strings.T("اگر دمو عمومی است، آن را بدون VPN امتحان کنید.", "If the demo service is public, test with VPN off.")));

        if ((Responded("internet") || Responded("http")) && Responded("dns") &&
            snapshot.Results.Any(result => IsDemo(result) &&
                result.Status is DiagnosticStatus.Error or DiagnosticStatus.Warning))
            return Warning(
                Strings.T("اینترنت برقرار است، اما یک پورت یا نشانی وب سرویس دمو پاسخ مورد انتظار را نداد.",
                    "Internet is reachable, but a demo service port or URL did not respond as expected."),
                new(Strings.T("اگر سرویس داخلی است، اتصال VPN سازمانی را بررسی کنید.", "Check corporate VPN if the service is internal."), "network"),
                new(Strings.T("وضعیت سرور و پورت سرویس را بررسی کنید.", "Verify the target host and port status.")),
                new(Strings.T("با یک شبکهٔ دیگر دوباره آزمون بگیرید.", "Re-test on an alternate network.")));

        if (Probe("gateway")?.Status == DiagnosticStatus.Warning || Probe("internet")?.Status == DiagnosticStatus.Warning)
            return Warning(
                Strings.T("تأخیر، نوسان تأخیر یا افت بسته در اتصال دیده شد.",
                    "High latency, jitter, or packet loss was observed on this connection."),
                new(Strings.T("به نقطهٔ دسترسی نزدیک‌تر شوید.", "Move closer to the access point.")),
                new(Strings.T("با نقطهٔ اتصال گوشی امتحان کنید.", "Test with a mobile hotspot.")),
                new(Strings.T("برنامه‌های پرمصرف را موقتاً متوقف کنید.", "Pause bandwidth-heavy applications.")));

        if (Failed("http") || Probe("http")?.Status == DiagnosticStatus.Warning)
            return Warning(
                Strings.T("آزمون وب عمومی با مشکل روبه‌رو شد.", "Public web reachability check failed or returned a warning."),
                new(Strings.T("جزئیات آزمون وب را ببینید.", "Inspect web check details."), "technical"),
                new(Strings.T("اتصال را در مرورگر بررسی کنید.", "Verify connectivity in your browser.")));

        if ((!Responded("internet") && !Responded("http")) || !Responded("dns"))
            return new(VerdictStatus.Unknown,
                Strings.T("نتیجهٔ آزمون‌ها برای تشخیص وضعیت اینترنت کافی نیست.",
                    "Probe results are insufficient to determine internet health."),
                [
                    new(Strings.T("عیب‌یابی را دوباره اجرا کنید.", "Run diagnostics again."), "run"),
                    new(Strings.T("نتیجهٔ آزمون‌ها را ببینید.", "Inspect check results."), "technical")
                ]);

        if (snapshot.Results.Any(result => IsDemo(result) && result.Status == DiagnosticStatus.Cancelled))
            return Warning(
                Strings.T("مهلت عیب‌یابی پیش از پایان برخی آزمون‌های سرویس دمو تمام شد.",
                    "The scan budget elapsed before all demo service checks finished."),
                new(Strings.T("عیب‌یابی را دوباره اجرا کنید.", "Run diagnostics again."), "run"),
                new(Strings.T("آزمون‌های ناتمام را ببینید.", "View incomplete checks."), "technical"));

        return new(VerdictStatus.Healthy,
            Strings.T("آزمون‌ها نشانه‌ای از اختلال اصلی اتصال پیدا نکردند.", "Diagnostics found no major connectivity issues."),
            [
                new(Strings.T("دمو را دوباره اجرا کنید.", "Retry the demo application.")),
                new(Strings.T("گزارش برنامه یا سرور را بررسی کنید.", "Inspect client or server logs."))
            ]);
    }

    private static bool IsDemo(DiagnosticResult result) => result.Category is "سرویس دمو" or "Demo Service";
    private static RootCauseResult Critical(string title, params FixSuggestion[] fixes) => new(VerdictStatus.Critical, title, fixes);
    private static RootCauseResult Warning(string title, params FixSuggestion[] fixes) => new(VerdictStatus.Warning, title, fixes);
}
