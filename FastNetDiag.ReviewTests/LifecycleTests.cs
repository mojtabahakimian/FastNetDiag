using System.IO;
using System.Net.Http;
using FastNetDiag.Checks;
using FastNetDiag.Models;
using FastNetDiag.Services;

internal static class LifecycleTests
{
    public static async Task<int> RunAsync()
    {
        var failed = await CheckConfigurationAsync();
        failed += await CheckHttpCancellationAsync();
        return failed;
    }

    private static async Task<int> CheckConfigurationAsync()
    {
        var root = Directory.CreateTempSubdirectory("FastNetDiag-tests-");
        try
        {
            var portable = Path.Combine(root.FullName, "portable.json");
            var fallback = Path.Combine(root.FullName, "user.json");
            var missing = await new ConfigService(portable, fallback).LoadAsync(CancellationToken.None);
            if (missing.Notice is not null || !File.Exists(portable))
                return Fail("missing configuration was not created");

            const string malformed = "{not valid JSON";
            await File.WriteAllTextAsync(portable, malformed);
            var invalid = await new ConfigService(portable, fallback).LoadAsync(CancellationToken.None);
            if (invalid.Notice is null || invalid.Config.TargetHost != new AppConfig().TargetHost ||
                await File.ReadAllTextAsync(portable) != malformed)
                return Fail("malformed configuration did not preserve the original and report fallback");

            var blocked = Directory.CreateDirectory(Path.Combine(root.FullName, "blocked.json")).FullName;
            var custom = new AppConfig { TargetHost = "localhost" };
            var saved = await new ConfigService(blocked, fallback).SaveAsync(custom, CancellationToken.None);
            var reloaded = await new ConfigService(blocked, fallback).LoadAsync(CancellationToken.None);
            if (saved != fallback || reloaded.Notice is not null || reloaded.Config.TargetHost != custom.TargetHost)
                return Fail("failed portable write did not persist and reload from the fallback path");

            Console.WriteLine("PASS lifecycle: missing, malformed, and unwritable portable settings.");
            return 0;
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static async Task<int> CheckHttpCancellationAsync()
    {
        using var handler = new WaitingHandler();
        using var client = new HttpClient(handler);
        using var cancellation = new CancellationTokenSource();
        var check = new HttpReachabilityCheck("http", "test", "http://localhost/", client);
        var pending = check.RunAsync(5000, cancellation.Token);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cancellation.Cancel();
        var result = await pending.WaitAsync(TimeSpan.FromSeconds(2));
        await handler.Stopped.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var alreadyCancelled = await check.RunAsync(5000, cancellation.Token);
        if (result.Status != DiagnosticStatus.Cancelled || alreadyCancelled.Status != DiagnosticStatus.Cancelled ||
            handler.RequestCount != 1)
            return Fail("cancellation failed to end or suppress the HTTP request");

        Console.WriteLine("PASS lifecycle: HTTP cancellation reaches the handler and suppresses new work.");
        return 0;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine($"FAIL lifecycle: {message}.");
        return 1;
    }

    private sealed class WaitingHandler : HttpMessageHandler
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Stopped { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            Started.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                throw new InvalidOperationException("The blocking test request completed without cancellation.");
            }
            finally
            {
                Stopped.TrySetResult();
            }
        }
    }
}
