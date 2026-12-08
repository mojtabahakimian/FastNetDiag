namespace FastNetDiag.Models;

public sealed record FixSuggestion(string Text, string? ActionId = null);
public sealed record RootCauseResult(VerdictStatus Status, string Title, IReadOnlyList<FixSuggestion> Fixes);
