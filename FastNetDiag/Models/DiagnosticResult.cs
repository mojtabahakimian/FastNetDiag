namespace FastNetDiag.Models;

public sealed record DiagnosticResult(
    string Id,
    string Category,
    string Name,
    DiagnosticStatus Status,
    string SimpleSummary,
    string TechnicalDetails = "",
    double? LatencyMs = null,
    double? JitterMs = null,
    double? PacketLossPercent = null,
    DateTimeOffset StartedAt = default,
    DateTimeOffset CompletedAt = default,
    string? ExceptionType = null,
    bool IsPrivacySensitive = false,
    IReadOnlyList<string>? RecommendedActionIds = null);
