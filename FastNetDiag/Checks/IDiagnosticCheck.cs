using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using FastNetDiag.Models;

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
            result = Result(DiagnosticStatus.Cancelled, "آزمون با پایان مهلت کل یا درخواست کاربر متوقف شد.");
        }
        if (result.Status == DiagnosticStatus.Cancelled && !token.IsCancellationRequested)
        {
            result = Result(DiagnosticStatus.Error, "پاسخی در مهلت آزمون دریافت نشد.", exceptionType: nameof(TimeoutException));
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
            return Result(DiagnosticStatus.Cancelled, "آزمون متوقف شد.");
        }
        catch (HttpRequestException exception)
        {
            var summary = exception.HttpRequestError == HttpRequestError.SecureConnectionError
                ? "برقراری اتصال امن TLS ممکن نبود."
                : "اتصال وب برقرار نشد.";
            return Result(DiagnosticStatus.Error, summary, exception.ToString(), exceptionType: exception.GetType().Name);
        }
        catch (Exception exception)
        {
            return Result(DiagnosticStatus.Error, "آزمون با خطا پایان یافت.", exception.ToString(),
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
