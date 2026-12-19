using System.Net;
using System.Net.Http.Headers;
using Akamsi.Core;

namespace Akamsi.Geo;

/// <summary>One shared HttpClient with a generic product User-Agent (no user details) and polite retry/backoff.</summary>
public static class GeoHttp
{
    public static readonly HttpClient Client = Create();

    private static HttpClient Create()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Akamsi", AkamsiInfo.Version));
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("(educational-game)"));
        return c;
    }

    /// <summary>Sends with exponential backoff on 429/5xx/timeouts. The request factory is called per attempt.</summary>
    public static async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, int attempts = 4, CancellationToken ct = default)
    {
        TimeSpan delay = TimeSpan.FromSeconds(3);
        for (int i = 1; ; i++)
        {
            try
            {
                var resp = await Client.SendAsync(make(), ct).ConfigureAwait(false);
                bool retry = resp.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.GatewayTimeout or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable;
                if (!retry || i >= attempts) return resp;
                resp.Dispose();
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested && i < attempts) { }
            catch (HttpRequestException) when (i < attempts) { }
            await Task.Delay(delay, ct).ConfigureAwait(false);
            delay *= 2;
        }
    }
}
