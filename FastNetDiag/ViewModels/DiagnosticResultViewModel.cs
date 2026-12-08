using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.ViewModels;

public sealed class DiagnosticResultViewModel(DiagnosticResult result, bool redact)
{
    public string Category => result.Category;
    public string Name => result.Name;
    public string Status => Strings.Status(result.Status);
    public string Latency => Metric(result.LatencyMs);
    public string Jitter => Metric(result.JitterMs);
    public string Loss => Metric(result.PacketLossPercent, "٪");
    public string Summary => result.SimpleSummary;
    public string TechnicalDetails => redact ? "" : result.TechnicalDetails;

    private static string Metric(double? value, string unit = "") =>
        value.HasValue ? Strings.Number(value.Value) + unit : "–";
}
