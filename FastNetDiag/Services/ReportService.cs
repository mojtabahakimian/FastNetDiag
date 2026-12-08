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
        builder.AppendLine(technical ? "گزارش فنی FastNetDiag" : "گزارش عیب‌یابی FastNetDiag");
        builder.AppendLine($"وضعیت: {Strings.Verdict(snapshot.RootCause?.Status ?? VerdictStatus.Unknown)}");
        builder.AppendLine(snapshot.RootCause?.Title);
        builder.AppendLine($"زمان عیب‌یابی: {Strings.Number(snapshot.TotalElapsedMs)} میلی‌ثانیه");
        builder.AppendLine();
        foreach (var fix in snapshot.RootCause?.Fixes ?? [])
            builder.AppendLine($"• {fix.Text}");

        if (!technical && redact)
            return builder.ToString();

        builder.AppendLine().AppendLine($"زمان ثبت: {snapshot.Timestamp:O}");
        builder.AppendLine($"سطح دسترسی: {Strings.Privilege(snapshot.Privilege)}");
        builder.AppendLine($"وضعیت دیوار آتش: {snapshot.Firewall}");
        builder.AppendLine($"تونل VPN (تخمینی): {Strings.OnOff(snapshot.Vpn.Active)}");
        builder.AppendLine($"پراکسی دستی ویندوز: {Strings.OnOff(snapshot.Proxy.WindowsEnabled)}");
        builder.AppendLine($"پیکربندی خودکار پراکسی: {Strings.OnOff(snapshot.Proxy.HasScript || snapshot.Proxy.AutoDetect)}");
        builder.AppendLine($"رابط‌ها: {Strings.Number(snapshot.Adapters.Count)}");
        builder.AppendLine($"خواندن وضعیت محلی: {Strings.Number(snapshot.Stage1ElapsedMs)} میلی‌ثانیه");
        builder.AppendLine($"آزمون‌های موازی: {Strings.Number(snapshot.Stage2ElapsedMs)} میلی‌ثانیه");

        if (!redact)
        {
            foreach (var adapter in snapshot.Adapters)
            {
                builder.AppendLine($"{adapter.Name} | {adapter.Description} | {Strings.OnOff(adapter.IsUp)} | {adapter.Type}");
                builder.AppendLine($"  IP: {string.Join(", ", adapter.Addresses.AsEnumerable())}");
                builder.AppendLine($"  دروازه: {string.Join(", ", adapter.Gateways.AsEnumerable())}");
                builder.AppendLine($"  DNS: {string.Join(", ", adapter.DnsServers.AsEnumerable())}");
            }
            builder.AppendLine($"متغیرهای محیطی پراکسی: {string.Join(", ", snapshot.Proxy.EnvironmentSources)}");
        }

        foreach (var result in snapshot.Results)
        {
            builder.AppendLine().AppendLine($"{result.Category} / {result.Name}: {Strings.Status(result.Status)}");
            builder.AppendLine(result.SimpleSummary);
            if (result.LatencyMs is { } latency)
                builder.AppendLine($"تأخیر: {Strings.Number(latency)} میلی‌ثانیه");
            if (result.JitterMs is { } jitter)
                builder.AppendLine($"نوسان: {Strings.Number(jitter)} میلی‌ثانیه");
            if (result.PacketLossPercent is { } loss)
                builder.AppendLine($"افت بسته: {Strings.Number(loss)}٪");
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
            builder.AppendLine().AppendLine("تنظیمات آزمون");
            builder.AppendLine(JsonSerializer.Serialize(snapshot.Config, new JsonSerializerOptions { WriteIndented = true }));
        }

        return builder.ToString();
    }
}
