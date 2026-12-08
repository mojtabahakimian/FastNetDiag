using System.Text;
using System.Text.Json;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Services;

public sealed class ReportService
{
    public string Create(DiagnosticSnapshot snapshot, bool technical, bool redact)
    {
        var builder = new StringBuilder();
        builder.AppendLine(technical
            ? Strings.T("گزارش فنی FastNetDiag", "FastNetDiag Technical Report")
            : Strings.T("گزارش عیب‌یابی FastNetDiag", "FastNetDiag Diagnostic Report"));
        builder.AppendLine($"{Strings.T("وضعیت", "Status")}: {Strings.Verdict(snapshot.RootCause?.Status ?? VerdictStatus.Unknown)}");
        builder.AppendLine(snapshot.RootCause?.Title);
        builder.AppendLine($"{Strings.T("زمان عیب‌یابی", "Duration")}: {Strings.Number(snapshot.TotalElapsedMs)} {Strings.T("میلی‌ثانیه", "ms")}");
        builder.AppendLine();
        foreach (var fix in snapshot.RootCause?.Fixes ?? [])
            builder.AppendLine($"• {fix.Text}");

        if (!technical && redact)
            return builder.ToString();

        builder.AppendLine().AppendLine($"{Strings.T("زمان ثبت", "Timestamp")}: {snapshot.Timestamp:O}");
        builder.AppendLine($"{Strings.T("سطح دسترسی", "Privilege")}: {Strings.Privilege(snapshot.Privilege)}");
        builder.AppendLine($"{Strings.T("وضعیت دیوار آتش", "Windows Firewall")}: {snapshot.Firewall}");
        builder.AppendLine($"{Strings.T("تونل VPN (تخمینی)", "VPN tunnel (est.)")}: {Strings.OnOff(snapshot.Vpn.Active)}");
        builder.AppendLine($"{Strings.T("پراکسی دستی ویندوز", "Windows manual proxy")}: {Strings.OnOff(snapshot.Proxy.WindowsEnabled)}");
        builder.AppendLine($"{Strings.T("پیکربندی خودکار پراکسی", "Proxy auto-config")}: {Strings.OnOff(snapshot.Proxy.HasScript || snapshot.Proxy.AutoDetect)}");
        builder.AppendLine($"{Strings.T("رابط‌ها", "Adapters")}: {Strings.Number(snapshot.Adapters.Count)}");
        builder.AppendLine($"{Strings.T("خواندن وضعیت محلی", "Local inspect")}: {Strings.Number(snapshot.Stage1ElapsedMs)} {Strings.T("میلی‌ثانیه", "ms")}");
        builder.AppendLine($"{Strings.T("آزمون‌های موازی", "Parallel probes")}: {Strings.Number(snapshot.Stage2ElapsedMs)} {Strings.T("میلی‌ثانیه", "ms")}");

        if (!redact)
        {
            foreach (var adapter in snapshot.Adapters)
            {
                builder.AppendLine($"{adapter.Name} | {adapter.Description} | {Strings.OnOff(adapter.IsUp)} | {adapter.Type}");
                builder.AppendLine($"  IP: {string.Join(", ", adapter.Addresses.AsEnumerable())}");
                builder.AppendLine($"  {Strings.T("دروازه", "Gateway")}: {string.Join(", ", adapter.Gateways.AsEnumerable())}");
                builder.AppendLine($"  DNS: {string.Join(", ", adapter.DnsServers.AsEnumerable())}");
            }
            builder.AppendLine($"{Strings.T("متغیرهای محیطی پراکسی", "Proxy env vars")}: {string.Join(", ", snapshot.Proxy.EnvironmentSources)}");
        }

        foreach (var result in snapshot.Results)
        {
            builder.AppendLine().AppendLine($"{result.Category} / {result.Name}: {Strings.Status(result.Status)}");
            builder.AppendLine(result.SimpleSummary);
            if (result.LatencyMs is { } latency)
                builder.AppendLine($"{Strings.T("تأخیر", "Latency")}: {Strings.Number(latency)} {Strings.T("میلی‌ثانیه", "ms")}");
            if (result.JitterMs is { } jitter)
                builder.AppendLine($"{Strings.T("نوسان", "Jitter")}: {Strings.Number(jitter)} {Strings.T("میلی‌ثانیه", "ms")}");
            if (result.PacketLossPercent is { } loss)
                builder.AppendLine($"{Strings.T("افت بسته", "Packet loss")}: {Strings.Number(loss)}{Strings.T("٪", "%")}");
            if (!redact)
            {
                builder.AppendLine($"{result.StartedAt:O} / {result.CompletedAt:O}");
                if (result.ExceptionType is not null)
                    builder.AppendLine(result.ExceptionType);
                if (result.TechnicalDetails.Length > 0)
                    builder.AppendLine(result.TechnicalDetails);
            }
        }

        if (!redact)
        {
            builder.AppendLine().AppendLine(Strings.T("تنظیمات آزمون", "Probe Configuration"));
            builder.AppendLine(JsonSerializer.Serialize(snapshot.Config, new JsonSerializerOptions { WriteIndented = true }));
        }

        return builder.ToString();
    }
}
