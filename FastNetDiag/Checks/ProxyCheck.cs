using System.Net.Sockets;
using FastNetDiag.Models;
using FastNetDiag.Resources;
using Microsoft.Win32;

namespace FastNetDiag.Checks;

internal sealed class ProxyCheck(ProxyState proxy, int timeoutMs)
    : DiagnosticCheck("proxy", Strings.CategoryLocal, Strings.T("دسترسی به پراکسی", "Proxy Reachability"), true)
{
    internal const string SettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

    public static ProxyState Read()
    {
        using var settings = Registry.CurrentUser.OpenSubKey(SettingsKey);
        var enabled = settings?.GetValue("ProxyEnable") is int and 1;
        var script = settings?.GetValue("AutoConfigURL") is string value && !string.IsNullOrWhiteSpace(value);
        var automatic = settings?.GetValue("AutoDetect") is int and 1 ||
            IsAutoDetectSet(settings?.OpenSubKey("Connections"));
        var endpoints = new List<ProxyEndpoint>();
        var invalid = new List<string>();
        var environment = new List<string>();

        if (enabled)
        {
            var manual = settings?.GetValue("ProxyServer") as string ?? "";
            var values = manual.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (values.Length == 0 || values.Length > 12)
                invalid.Add("WinINET");
            else
                foreach (var entry in values)
                {
                    var pair = entry.Split('=', 2, StringSplitOptions.TrimEntries);
                    var scheme = pair.Length == 2 ? pair[0] : "http";
                    var source = pair.Length == 2 ? $"WinINET ({scheme})" : "WinINET";
                    AddEndpoint(source, pair[^1], scheme, endpoints, invalid);
                }
        }

        foreach (var name in new[] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY" })
        {
            var variable = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrWhiteSpace(variable))
                continue;
            environment.Add(name);
            if (name != "NO_PROXY")
                AddEndpoint(name, variable, "http", endpoints, invalid);
        }

        return new(enabled, automatic, script, endpoints.Distinct().ToArray(), invalid.Distinct().ToArray(), environment);
    }

    private static bool IsAutoDetectSet(RegistryKey? connections)
    {
        using (connections)
            return connections?.GetValue("DefaultConnectionSettings") is byte[] { Length: >= 9 } data &&
                (data[8] & 8) != 0;
    }

    private static void AddEndpoint(string source, string value, string fallbackScheme,
        List<ProxyEndpoint> endpoints, List<string> invalid)
    {
        var candidate = value.Contains("://", StringComparison.Ordinal)
            ? value : $"{fallbackScheme}://{value}";
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) || uri.Host.Length == 0 || uri.Port == 0 ||
            uri.Scheme is not ("http" or "https" or "socks" or "socks4" or "socks4a" or "socks5"))
        {
            invalid.Add(source);
            return;
        }
        endpoints.Add(new(source, uri.IdnHost.Trim('[', ']'), uri.Port > 0 ? uri.Port : 1080));
    }

    protected override async Task<DiagnosticResult> ProbeAsync(CancellationToken token)
    {
        if (proxy.Endpoints.Count == 0)
        {
            if (proxy.InvalidSources.Count > 0)
                return Result(DiagnosticStatus.Warning, Strings.T("نشانی پراکسی معتبر نیست.", "Proxy address is invalid."), string.Join(", ", proxy.InvalidSources));
            return Result(DiagnosticStatus.Skipped, proxy.HasScript || proxy.AutoDetect
                ? Strings.T("تنظیم خودکار پراکسی شناسایی شد و نشانی ثابتی برای آزمون وجود ندارد.", "Automatic proxy configuration detected with no static endpoint to test.")
                : Strings.T("پراکسی ثابتی تنظیم نشده است.", "No static proxy is configured."));
        }

        using var probeTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        probeTimeout.CancelAfter(Math.Max(50, timeoutMs * 4 / 5));
        var results = await Task.WhenAll(proxy.Endpoints.Select(endpoint => TestAsync(endpoint, probeTimeout.Token, token)))
            .ConfigureAwait(false);
        var details = string.Join(Environment.NewLine, results.Select(result => result.Detail)
            .Concat(proxy.InvalidSources));
        var available = results.Count(result => result.Reachable);
        return available == 0
            ? Result(DiagnosticStatus.Error, Strings.T("هیچ مقصد پراکسی تنظیم‌شده‌ای پاسخ نداد.", "No configured proxy endpoint responded."), details,
                actions: proxy.WindowsEnabled ? ["proxy-off"] : null)
            : available < results.Length || proxy.InvalidSources.Count > 0
                ? Result(DiagnosticStatus.Warning, Strings.T("بخشی از تنظیمات یا مقصدهای پراکسی مشکل دارد.", "Some proxy settings or endpoints have issues."), details)
                : Result(DiagnosticStatus.Success, Strings.T("اتصال TCP به مقصدهای پراکسی برقرار شد.", "TCP connection to proxy endpoints succeeded."), details);
    }

    private async Task<(bool Reachable, string Detail)> TestAsync(ProxyEndpoint endpoint,
        CancellationToken probeToken, CancellationToken outerToken)
    {
        var identity = $"{endpoint.Source} / {endpoint.Host}:{endpoint.Port}";
        try
        {
            var latency = await ConnectAsync(endpoint.Host, endpoint.Port, probeToken).ConfigureAwait(false);
            return (true, $"{identity} / {latency:0.#} ms");
        }
        catch (SocketException exception)
        {
            return (false, $"{identity} / {exception.SocketErrorCode}");
        }
        catch (OperationCanceledException) when (!outerToken.IsCancellationRequested)
        {
            return (false, $"{identity} / TimedOut");
        }
    }
}
