using System.Text;
using CounterStrikeSharp.API;

namespace CS2PlayBots;

public sealed class Reporter : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private int _disposed;

    public void Post(string url, string serverId, int count, Action<bool> done)
    {
        if (Volatile.Read(ref _disposed) == 1)
        {
            done(false);
            return;
        }

        _ = SendAsync(url, serverId, count, done);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;
        _http.Dispose();
    }

    private async Task SendAsync(string url, string serverId, int count, Action<bool> done)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.TryAddWithoutValidation("X-Server-Id", serverId);
            request.Content = new StringContent($"{{\"count\":{count}}}", Encoding.UTF8, "application/json");
            using var response = await _http.SendAsync(request).ConfigureAwait(false);
            var ok = response.IsSuccessStatusCode;
            Server.NextWorldUpdate(() => done(ok));
        }
        catch
        {
            try { Server.NextWorldUpdate(() => done(false)); }
            catch { /* server is shutting down */ }
        }
    }
}
