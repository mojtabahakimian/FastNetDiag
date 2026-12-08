using System.Net.Sockets;
using FastNetDiag.Models;

namespace FastNetDiag.Checks;

internal sealed class TargetPortCheck(string host, int port)
    : DiagnosticCheck($"port-{port}", "سرویس دمو", $"پورت TCP {Resources.Strings.Number(port)}", true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        try
        {
            var latency = await ConnectAsync(host, port, token).ConfigureAwait(false);
            return Result(DiagnosticStatus.Success, "اتصال TCP برقرار شد.", $"{host} / TCP {port}", latency);
        }
        catch (SocketException exception)
        {
            return Result(DiagnosticStatus.Error, "اتصال به پورت مقصد برقرار نشد.",
                $"{host} / TCP {port}: {exception.Message}", exceptionType: exception.GetType().Name);
        }
    }
}
