using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

public interface IDiagnosticCheck
{
    Task<DiagnosticResult> RunAsync(int timeoutMs, CancellationToken token);
}

internal abstract class DiagnosticCheck(string id, string category, string name, bool sensitive = false) : IDiagnosticCheck
{
    public async Task<DiagnosticResult> RunAsync(int timeoutMs, CancellationToken token)
    {
        var started = DateTimeOffset.Now;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(timeoutMs);
        DiagnosticResult result;
        try
        {
            timeout.Token.ThrowIfCancellationRequested();
            result = await ObserveAsync(timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = Result(DiagnosticStatus.Cancelled, Strings.T("آزمون با پایان مهلت کل یا درخواست کاربر متوقف شد.", "The check was stopped by user cancellation or total timeout."));
        }
        if (result.Status == DiagnosticStatus.Cancelled && !token.IsCancellationRequested)
        {
            result = Result(DiagnosticStatus.Error, Strings.T("پاسخی در مهلت آزمون دریافت نشد.", "No response received before the check timeout."), exceptionType: nameof(TimeoutException));
        }

        return result with { StartedAt = started, CompletedAt = DateTimeOffset.Now };
    }

    private async Task<DiagnosticResult> ObserveAsync(CancellationToken token)
    {
        try
        {
            return await ProbeAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Result(DiagnosticStatus.Cancelled, Strings.T("آزمون متوقف شد.", "Check cancelled."));
        }
        catch (HttpRequestException exception)
        {
            var summary = exception.HttpRequestError == HttpRequestError.SecureConnectionError
                ? Strings.T("برقراری اتصال امن TLS ممکن نبود.", "Could not establish a secure TLS connection.")
                : Strings.T("اتصال وب برقرار نشد.", "Could not establish web connection.");
            return Result(DiagnosticStatus.Error, summary, exception.ToString(), exceptionType: exception.GetType().Name);
        }
        catch (Exception exception)
        {
            return Result(DiagnosticStatus.Error, Strings.T("آزمون با خطا پایان یافت.", "Check completed with an error."), exception.ToString(),
                exceptionType: exception.GetType().Name);
        }
    }

    protected abstract Task<DiagnosticResult> ProbeAsync(CancellationToken token);

    protected DiagnosticResult Result(DiagnosticStatus status, string summary, string details = "",
        double? latency = null, double? jitter = null, double? loss = null, string? exceptionType = null,
        IReadOnlyList<string>? actions = null) =>
        new(id, category, name, status, summary, details, latency, jitter, loss,
            ExceptionType: exceptionType, IsPrivacySensitive: sensitive, RecommendedActionIds: actions);

    protected static async Task<double> ConnectAsync(string host, int port, CancellationToken token)
    {
        using var client = new TcpClient();
        var timer = Stopwatch.StartNew();
        await client.ConnectAsync(host.Trim('[', ']'), port, token).ConfigureAwait(false);
        return timer.Elapsed.TotalMilliseconds;
    }
}
