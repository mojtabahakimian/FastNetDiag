using System.Net.Sockets;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Checks;

internal sealed class TargetPortCheck(string host, int port)
    : DiagnosticCheck($"port-{port}", Strings.CategoryDemo, Strings.T($"پورت TCP {Strings.Number(port)}", $"TCP Port {port}"), true)
{
    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        try
        {
            var latency = await ConnectAsync(host, port, token).ConfigureAwait(false);
            return Result(DiagnosticStatus.Success, Strings.T("اتصال TCP برقرار شد.", "TCP connection succeeded."), $"{host} / TCP {port}", latency);
        }
        catch (SocketException exception)
        {
            return Result(DiagnosticStatus.Error, Strings.T("اتصال به پورت مقصد برقرار نشد.", "Could not connect to target port."),
                $"{host} / TCP {port}: {exception.Message}", exceptionType: exception.GetType().Name);
        }
    }
}
