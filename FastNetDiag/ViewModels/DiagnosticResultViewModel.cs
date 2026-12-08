using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.ViewModels;

public sealed class DiagnosticResultViewModel(DiagnosticResult result, bool redact)
{
    public string Category => result.Category;
    public string Name => result.Name;
    public DiagnosticStatus StatusValue => result.Status;
    public string Status => Strings.Status(result.Status);
    public string Latency => Metric(result.LatencyMs);
    public string Jitter => Metric(result.JitterMs);
    public string Loss => Metric(result.PacketLossPercent, Strings.T("٪", "%"));
    public string Summary => result.SimpleSummary;
    public string TechnicalDetails => redact ? "" : result.TechnicalDetails;
    public bool HasTechnicalDetails => !string.IsNullOrWhiteSpace(TechnicalDetails);

    public bool Matches(string query, string filter)
    {
        var statusOk = filter switch
        {
            "Success" => result.Status == DiagnosticStatus.Success,
            "Warning" => result.Status == DiagnosticStatus.Warning,
            "Error" => result.Status == DiagnosticStatus.Error,
            _ => true
        };
        if (!statusOk)
            return false;

        if (string.IsNullOrWhiteSpace(query))
            return true;

        return Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            Category.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            Status.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            Summary.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            (!redact && TechnicalDetails.Contains(query, StringComparison.CurrentCultureIgnoreCase));
    }

    private static string Metric(double? value, string unit = "") =>
        value.HasValue ? Strings.Number(value.Value) + unit : "–";
}
