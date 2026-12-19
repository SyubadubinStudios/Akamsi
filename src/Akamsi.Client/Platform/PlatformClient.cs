using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Akamsi.Core;
using Akamsi.Engine.Scene;

namespace Akamsi.Client.Platform;

/// <summary>An approved creator experience as listed by the platform's discovery endpoint.</summary>
public sealed record OnlineExperience(long Id, string Owner, string Title, string Description, long Plays, double Rating, int Ratings);

/// <summary>The outcome of a publish request: accepted for moderation, or refused with a reason and diagnostics.</summary>
public sealed record PublishResult(bool Accepted, long Id, string Message, IReadOnlyList<string> Diagnostics);

/// <summary>
/// Thin HTTP client for <c>Akamsi.Platform.Api</c>: sign-in, discovery, scene download and publishing. The bearer
/// token lives in memory only and is never written to disk. Every call fails soft (returns an error message or an
/// empty result) so the offline game keeps working when the platform is unreachable.
/// </summary>
public sealed class PlatformClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;

    public PlatformClient(string baseUrl, HttpMessageHandler? handler = null)
    {
        BaseUrl = baseUrl.TrimEnd('/');
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.BaseAddress = new Uri(BaseUrl + "/");
        _http.Timeout = TimeSpan.FromSeconds(10);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"Akamsi/{AkamsiInfo.Version}");
    }

    /// <summary>The platform URL from <c>AKAMSI_PLATFORM_URL</c>, or null when online services are not configured.</summary>
    public static string? ConfiguredUrl
    {
        get
        {
            string? url = Environment.GetEnvironmentVariable("AKAMSI_PLATFORM_URL");
            return Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) ? url : null;
        }
    }

    public string BaseUrl { get; }
    public string? SignedInAs { get; private set; }
    public bool SignedIn => _http.DefaultRequestHeaders.Authorization is not null;

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try { using var r = await _http.GetAsync("healthz", ct); return r.IsSuccessStatusCode; }
        catch (Exception) { return false; }
    }

    /// <summary>Creates an account (the platform marks under-13 accounts as child accounts). Null on success.</summary>
    public async Task<string?> RegisterAsync(string name, string password, int birthYear, CancellationToken ct = default)
    {
        try
        {
            using var r = await _http.PostAsJsonAsync("api/auth/register", new { name, password, birthYear }, Json, ct);
            return r.IsSuccessStatusCode ? null : await ErrorOf(r, ct);
        }
        catch (Exception ex) { return Unreachable(ex); }
    }

    /// <summary>Signs in. Returns null on success, otherwise a short message for the UI.</summary>
    public async Task<string?> SignInAsync(string name, string password, CancellationToken ct = default)
    {
        try
        {
            using var r = await _http.PostAsJsonAsync("api/auth/login", new { name, password }, Json, ct);
            if (r.StatusCode == HttpStatusCode.Unauthorized) return Loc.T("platform.badlogin");
            if (!r.IsSuccessStatusCode) return await ErrorOf(r, ct);
            var body = await r.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
            string token = body.GetProperty("token").GetString() ?? "";
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            SignedInAs = name;
            return null;
        }
        catch (Exception ex) { return Unreachable(ex); }
    }

    public void SignOut() { _http.DefaultRequestHeaders.Authorization = null; SignedInAs = null; }

    public async Task<IReadOnlyList<OnlineExperience>> DiscoverAsync(string? query = null, string sort = "popular", int limit = 30, CancellationToken ct = default)
    {
        try
        {
            string url = $"api/experiences?sort={Uri.EscapeDataString(sort)}&limit={limit}" + (string.IsNullOrWhiteSpace(query) ? "" : "&q=" + Uri.EscapeDataString(query));
            return await _http.GetFromJsonAsync<List<OnlineExperience>>(url, Json, ct) ?? [];
        }
        catch (Exception) { return []; }
    }

    /// <summary>Downloads an approved experience's scene and counts the play. Null when unavailable.</summary>
    public async Task<SceneDocument?> DownloadAsync(long id, CancellationToken ct = default)
    {
        try
        {
            string json = await _http.GetStringAsync($"api/experiences/{id}/scene", ct);
            var doc = SceneDocument.FromJson(json);
            try { using var _ = await _http.PostAsync($"api/experiences/{id}/play", null, ct); } catch (Exception) { /* play counts are best-effort */ }
            return doc;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Submits a scene for moderation. The platform re-checks scripts with the sandbox analyzer.</summary>
    public async Task<PublishResult> PublishAsync(string title, string description, SceneDocument scene, CancellationToken ct = default)
    {
        if (!SignedIn) return new(false, 0, Loc.T("platform.signinfirst"), []);
        try
        {
            using var r = await _http.PostAsJsonAsync("api/experiences", new { title, description, scene = scene.ToJson() }, Json, ct);
            var body = await SafeJson(r, ct);
            if (r.StatusCode == HttpStatusCode.Accepted)
                return new(true, body.TryGetProperty("id", out var id) ? id.GetInt64() : 0, Loc.T("platform.submitted"), []);
            var diags = body.TryGetProperty("diagnostics", out var d) && d.ValueKind == JsonValueKind.Array ? d.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : [];
            string msg = body.TryGetProperty("error", out var e) ? e.GetString() ?? "" : $"HTTP {(int)r.StatusCode}";
            if (r.StatusCode == HttpStatusCode.Unauthorized) { SignOut(); msg = Loc.T("platform.signinfirst"); }
            return new(false, 0, msg, diags);
        }
        catch (Exception ex) { return new(false, 0, Unreachable(ex), []); }
    }

    private static async Task<JsonElement> SafeJson(HttpResponseMessage r, CancellationToken ct)
    {
        try { return await r.Content.ReadFromJsonAsync<JsonElement>(Json, ct); }
        catch (Exception) { return default; }
    }

    private static async Task<string> ErrorOf(HttpResponseMessage r, CancellationToken ct)
    {
        var body = await SafeJson(r, ct);
        return body.ValueKind == JsonValueKind.Object && body.TryGetProperty("error", out var e) ? e.GetString() ?? "" : $"HTTP {(int)r.StatusCode}";
    }

    private static string Unreachable(Exception ex) => Loc.T("platform.unreachable") + (ex is TaskCanceledException ? " (timeout)" : "");

    public void Dispose() => _http.Dispose();
}
