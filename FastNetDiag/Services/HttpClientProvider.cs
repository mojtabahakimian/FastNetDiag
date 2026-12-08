using System.Net.Http;

namespace FastNetDiag.Services;

public sealed class HttpClientProvider : IDisposable
{
    public HttpClient System { get; } = Create(useProxy: true);
    public HttpClient Direct { get; } = Create(useProxy: false);

    private static HttpClient Create(bool useProxy) => new(new SocketsHttpHandler
    {
        UseProxy = useProxy,
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromSeconds(5),
        PooledConnectionIdleTimeout = TimeSpan.FromSeconds(2)
    })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    public void Dispose()
    {
        System.Dispose();
        Direct.Dispose();
    }
}
