using FastNetDiag.Models;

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
            return new(VerdictStatus.Unknown, "خواندن وضعیت رابط‌های شبکه ممکن نبود.",
                [new("تنظیمات شبکه را باز کنید.", "network"), new("عیب‌یابی را دوباره اجرا کنید.", "run")]);

        if (!anyPhysical && !alternativeRoute)
            return Critical("هیچ رابط فعالی برای اتصال به شبکه پیدا نشد.",
                new("وای‌فای را روشن کنید یا کابل شبکه را وصل کنید.", "network"),
                new("کابل یا داک را بررسی کنید."), new("با نقطهٔ اتصال گوشی امتحان کنید."));

        if (adapter is not null && (!adapter.HasRoutableAddress || adapter.Gateways.Length == 0) && !alternativeRoute)
            return Critical("رابط فعال نشانی یا دروازهٔ قابل‌استفاده ندارد. دریافت تنظیمات DHCP احتمالاً ناموفق بوده است.",
                new("وای‌فای را قطع و دوباره وصل کنید.", "network"),
                new("اجارهٔ نشانی IP را تمدید کنید.", "renew"), new("با نقطهٔ اتصال گوشی امتحان کنید."));

        if (Probe("gateway") is { Status: DiagnosticStatus.Error, PacketLossPercent: null or 100 } && !alternativeRoute)
            return Critical("دروازه به پینگ پاسخ نمی‌دهد. روتر یا نقطهٔ دسترسی را بررسی کنید.",
                new("وای‌فای را قطع و دوباره وصل کنید.", "network"),
                new("به نقطهٔ دسترسی نزدیک‌تر شوید."), new("با نقطهٔ اتصال گوشی امتحان کنید."));

        if (Failed("internet") && Responded("gateway") && !Responded("http") && !Responded("ncsi") &&
            !snapshot.Vpn.HasDefaultGateway && !ProxyProblem())
        {
            if (snapshot.Results.Any(result => result.Category == "سرویس دمو" && result.Status == DiagnosticStatus.Success))
                return Warning("آزمون‌های دسترسی عمومی موفق نبودند، اما دست‌کم یک مقصد دمو در دسترس است.",
                    new("دمو را روی همین اتصال امتحان کنید."), new("جزئیات آزمون‌ها را ببینید.", "technical"));

            return Critical("دروازه پاسخ می‌دهد، اما مقصدهای آزمون اینترنت در دسترس نیستند.",
                new("با نقطهٔ اتصال گوشی امتحان کنید."), new("اتصال اینترنت روتر یا محل ارائه را بررسی کنید."),
                new("در صورت استفاده، اتصال VPN را دوباره برقرار کنید."));
        }

        if (Responded("internet") && Failed("dns"))
            return Critical("اتصال با IP برقرار است، اما سامانهٔ DNS نتوانست نام دامنه را پیدا کند.",
                new("حافظهٔ نهان DNS را پاک کنید.", "flush-dns"), new("به یک شبکهٔ دیگر وصل شوید.", "network"),
                new("در صورت نیاز به DNS سازمانی، دوباره به VPN وصل شوید."));

        if (Probe("ncsi")?.RecommendedActionIds?.Contains("portal") == true)
            return Warning("این شبکه احتمالاً برای دسترسی به اینترنت به ورود نیاز دارد.",
                new("صفحهٔ ورود شبکه را در مرورگر باز کنید.", "portal"), new("با نقطهٔ اتصال گوشی امتحان کنید."));

        if (ProxyProblem())
        {
            FixSuggestion fix = snapshot.Proxy.WindowsEnabled
                ? new("پراکسی دستی کاربر فعلی را غیرفعال کنید.", "proxy-off")
                : new("مقدار متغیرهای محیطی پراکسی را بررسی کنید.");
            return Warning("تنظیمات پراکسی یا دسترسی به مقصد آن مشکل دارد.", fix,
                new("مرورگر را ببندید و دوباره باز کنید."), new("اگر پراکسی سازمانی است، اتصال VPN را بررسی کنید."));
        }

        if (snapshot.Vpn is { Active: true, HasDefaultGateway: true } && Failed("internet") && !Responded("http"))
            return Warning("ترافیک احتمالاً از مسیر VPN می‌گذرد و آزمون‌های اینترنت پاسخ نداده‌اند.",
                new("اتصال VPN را قطع و دوباره برقرار کنید.", "network"),
                new("اگر دمو عمومی است، آن را بدون VPN امتحان کنید."));

        if ((Responded("internet") || Responded("http")) && Responded("dns") &&
            snapshot.Results.Any(result => result.Category == "سرویس دمو" &&
                result.Status is DiagnosticStatus.Error or DiagnosticStatus.Warning))
            return Warning("اینترنت برقرار است، اما یک پورت یا نشانی وب سرویس دمو پاسخ مورد انتظار را نداد.",
                new("اگر سرویس داخلی است، اتصال VPN سازمانی را بررسی کنید.", "network"),
                new("وضعیت سرور و پورت سرویس را بررسی کنید."), new("با یک شبکهٔ دیگر دوباره آزمون بگیرید."));

        if (Probe("gateway")?.Status == DiagnosticStatus.Warning || Probe("internet")?.Status == DiagnosticStatus.Warning)
            return Warning("تأخیر، نوسان تأخیر یا افت بسته در اتصال دیده شد.",
                new("به نقطهٔ دسترسی نزدیک‌تر شوید."), new("با نقطهٔ اتصال گوشی امتحان کنید."),
                new("برنامه‌های پرمصرف را موقتاً متوقف کنید."));

        if (Failed("http") || Probe("http")?.Status == DiagnosticStatus.Warning)
            return Warning("آزمون وب عمومی با مشکل روبه‌رو شد.",
                new("جزئیات آزمون وب را ببینید.", "technical"), new("اتصال را در مرورگر بررسی کنید."));

        if ((!Responded("internet") && !Responded("http")) || !Responded("dns"))
            return new(VerdictStatus.Unknown, "نتیجهٔ آزمون‌ها برای تشخیص وضعیت اینترنت کافی نیست.",
                [new("عیب‌یابی را دوباره اجرا کنید.", "run"), new("نتیجهٔ آزمون‌ها را ببینید.", "technical")]);

        if (snapshot.Results.Any(result => result.Category == "سرویس دمو" && result.Status == DiagnosticStatus.Cancelled))
            return Warning("مهلت عیب‌یابی پیش از پایان برخی آزمون‌های سرویس دمو تمام شد.",
                new("عیب‌یابی را دوباره اجرا کنید.", "run"), new("آزمون‌های ناتمام را ببینید.", "technical"));

        return new(VerdictStatus.Healthy, "آزمون‌ها نشانه‌ای از اختلال اصلی اتصال پیدا نکردند.",
            [new("دمو را دوباره اجرا کنید."), new("گزارش برنامه یا سرور را بررسی کنید.")]);
    }

    private static RootCauseResult Critical(string title, params FixSuggestion[] fixes) => new(VerdictStatus.Critical, title, fixes);
    private static RootCauseResult Warning(string title, params FixSuggestion[] fixes) => new(VerdictStatus.Warning, title, fixes);
}
