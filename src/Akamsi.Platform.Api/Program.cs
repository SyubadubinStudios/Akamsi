using System.Text.Json;
using Akamsi.Core;
using Akamsi.Offline;
using Akamsi.Platform.Api;
using Akamsi.Scripting.Compilation;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
string dbPath = builder.Configuration["Akamsi:Database"] ?? Path.Combine(AppContext.BaseDirectory, "akamsi-platform.db");
// Game servers present this key to report results; players never see it. Load from configuration or the environment.
string? serverKey = builder.Configuration["Akamsi:ServerKey"] ?? Environment.GetEnvironmentVariable("AKAMSI_SERVER_KEY");
var moderators = (builder.Configuration["Akamsi:Moderators"] ?? Environment.GetEnvironmentVariable("AKAMSI_MODERATORS") ?? "")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);

builder.Services.AddSingleton(_ => new PlatformStore(dbPath));
builder.Services.AddSignalR(o => o.MaximumReceiveMessageSize = 8 * 1024);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
var app = builder.Build();

// Bearer token -> account, stored in HttpContext.Items
app.Use(async (ctx, next) =>
{
    string? auth = ctx.Request.Headers.Authorization;
    string? token = auth is not null && auth.StartsWith("Bearer ", StringComparison.Ordinal) ? auth[7..] : ctx.Request.Query["access_token"];
    if (!string.IsNullOrEmpty(token) && ctx.RequestServices.GetRequiredService<PlatformStore>().FromToken(token) is { } acc) ctx.Items["account"] = acc;
    await next();
});

static Account? Me(HttpContext c) => c.Items["account"] as Account;
bool IsServer(HttpContext c) => serverKey is { Length: >= 16 } && c.Request.Headers["X-Akamsi-Server-Key"] == serverKey;

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", product = AkamsiInfo.ProductLongName, version = AkamsiInfo.Version, credits = AkamsiInfo.CreatedBy }));

// ------------------------------------------------------------------ accounts
app.MapPost("/api/auth/register", (RegisterRequest req, PlatformStore db) =>
{
    string name = (req.Name ?? "").Trim();
    if (name.Length is < 3 or > 20 || !name.All(ch => char.IsLetterOrDigit(ch) || ch is '_' or '.')) return Results.BadRequest(new { error = "Name must be 3–20 letters, digits, '_' or '.'." });
    if (!ChatFilter.IsClean(name)) return Results.BadRequest(new { error = "Choose a different name." });
    if ((req.Password ?? "").Length < 8) return Results.BadRequest(new { error = "Password must be at least 8 characters." });
    int age = DateTime.UtcNow.Year - req.BirthYear;
    if (req.BirthYear < 1900 || age < 0) return Results.BadRequest(new { error = "Enter a valid birth year." });
    var acc = db.Register(name, req.Password!, child: age < 13, moderator: moderators.Contains(name));
    return acc is null ? Results.Conflict(new { error = "That name is taken." }) : Results.Created($"/api/accounts/{acc.Id}", acc);
});

app.MapPost("/api/auth/login", (LoginRequest req, PlatformStore db) =>
    db.Login(req.Name ?? "", req.Password ?? "") is { } token ? Results.Ok(new { token }) : Results.Unauthorized());

app.MapGet("/api/me", (HttpContext c, PlatformStore db) => Me(c) is { } a ? Results.Ok(new { account = db.Get(a.Id), inventory = db.Inventory(a.Id) }) : Results.Unauthorized());

// ------------------------------------------------------------------ publishing & discovery
app.MapPost("/api/experiences", (HttpContext c, PublishRequest req, PlatformStore db) =>
{
    if (Me(c) is not { } a) return Results.Unauthorized();
    if (a.Child) return Results.Json(new { error = "Publishing needs a parent-approved account (13+)." }, statusCode: 403);
    if (string.IsNullOrWhiteSpace(req.Title) || req.Title.Length > 60 || !ChatFilter.IsClean(req.Title)) return Results.BadRequest(new { error = "Give the experience a clean title up to 60 characters." });
    if (req.Scene is null || req.Scene.Length > 2 * 1024 * 1024) return Results.BadRequest(new { error = "Scene is missing or larger than 2 MB." });
    Akamsi.Engine.Scene.SceneDocument doc;
    try { doc = Akamsi.Engine.Scene.SceneDocument.FromJson(req.Scene); }
    catch (Exception) { return Results.BadRequest(new { error = "Scene is not a valid Akamsi scene file." }); }
    // Static sandbox check of creator scripts before a human ever sees them. Scripts never run on this service.
    var diags = doc.Scripts.Count == 0 ? [] : ScriptCompiler.Check(doc.Scripts.Select(s => (s.Name, s.Source)));
    var errors = diags.Where(d => d.IsError).Select(d => d.ToString()).ToList();
    if (errors.Count > 0) return Results.UnprocessableEntity(new { error = "Scripts failed the sandbox check.", diagnostics = errors });
    long id = db.Publish(a.Id, req.Title.Trim(), ChatFilter.Clean(req.Description, 500), req.Scene);
    return Results.Accepted($"/api/experiences/{id}", new { id, status = "pending", message = "Submitted for moderation." });
});

app.MapGet("/api/experiences", (string? q, string? sort, int? limit, PlatformStore db) => db.Discover(q, sort ?? "popular", limit ?? 30));

app.MapGet("/api/experiences/{id:long}", (long id, HttpContext c, PlatformStore db) =>
{
    var e = db.GetExperience(id);
    if (e is null || (e.Status != "approved" && Me(c)?.Id != e.OwnerId && Me(c)?.Moderator != true)) return Results.NotFound();
    return Results.Ok(e);
});

app.MapGet("/api/experiences/{id:long}/scene", (long id, HttpContext c, PlatformStore db) =>
{
    var e = db.GetExperience(id);
    if (e is null || (e.Status != "approved" && Me(c)?.Id != e.OwnerId && Me(c)?.Moderator != true)) return Results.NotFound();
    return Results.Text(db.Scene(id) ?? "", "application/json");
});

app.MapPost("/api/experiences/{id:long}/play", (long id, PlatformStore db) => { db.CountPlay(id); return Results.NoContent(); });

app.MapPost("/api/experiences/{id:long}/rate", (long id, RateRequest req, HttpContext c, PlatformStore db) =>
{
    if (Me(c) is not { } a) return Results.Unauthorized();
    if (req.Stars is < 1 or > 5 || db.GetExperience(id) is not { Status: "approved" }) return Results.BadRequest();
    db.Rate(id, a.Id, req.Stars);
    return Results.Ok(db.GetExperience(id));
});

app.MapPost("/api/experiences/{id:long}/report", (long id, ReportRequest req, HttpContext c, PlatformStore db) =>
{
    if (Me(c) is not { } a) return Results.Unauthorized();
    if (db.GetExperience(id) is null) return Results.NotFound();
    int reports = db.Report(id, a.Id, ChatFilter.Clean(req.Reason, 300));
    return Results.Ok(new { reports });
});

// ------------------------------------------------------------------ moderation
app.MapGet("/api/moderation/queue", (HttpContext c, PlatformStore db) => Me(c) is { Moderator: true } ? Results.Ok(db.ByStatus("pending")) : Results.Json(new { error = "Moderators only." }, statusCode: 403));

app.MapPost("/api/moderation/{id:long}/{decision}", (long id, string decision, ModerationRequest req, HttpContext c, PlatformStore db) =>
{
    if (Me(c) is not { Moderator: true }) return Results.Json(new { error = "Moderators only." }, statusCode: 403);
    if (db.GetExperience(id) is null) return Results.NotFound();
    string status = decision switch { "approve" => "approved", "reject" => "rejected", _ => "" };
    if (status == "") return Results.BadRequest(new { error = "Use approve or reject." });
    db.SetStatus(id, status, ChatFilter.Clean(req.Note, 300));
    return Results.Ok(db.GetExperience(id));
});

// ------------------------------------------------------------------ economy: the server decides
app.MapGet("/api/store", () => PlatformStore.Catalog);

app.MapPost("/api/store/purchase", (PurchaseRequest req, HttpContext c, PlatformStore db) =>
{
    if (Me(c) is not { } a) return Results.Unauthorized();
    var (ok, msg, coins) = db.Purchase(a.Id, req.ItemId ?? "");
    return ok ? Results.Ok(new { message = msg, coins }) : Results.BadRequest(new { error = msg, coins });
});

app.MapPost("/api/server/reward", (RewardRequest req, HttpContext c, PlatformStore db) =>
    IsServer(c) ? Results.Ok(new { coins = db.GrantCoins(req.Player ?? "", req.Coins) }) : Results.Unauthorized());

app.MapPost("/api/server/score", (ScoreRequest req, HttpContext c, PlatformStore db) =>
{
    if (!IsServer(c)) return Results.Unauthorized();
    db.Score(req.Game ?? "", req.Player ?? "", req.Score);
    return Results.NoContent();
});

app.MapGet("/api/leaderboards/{game}", (string game, int? limit, PlatformStore db) => db.Top(game, limit ?? 20).Select(t => new { player = t.Player, score = t.Score }));

// Offline progress: only personal, non-economic data is accepted (premium currency, items, scores are refused).
app.MapPost("/api/sync/offline", (SyncRequest req, HttpContext c, PlatformStore db) =>
{
    if (Me(c) is not { } a) return Results.Unauthorized();
    var (up, rejected) = SyncPolicy.Filter((req.Items ?? []).Select(i => new SyncItem(i.Kind ?? "", i.GameId ?? "", i.Payload ?? "")));
    foreach (var i in up) db.StoreSync(a.Id, i.Kind, i.GameId, i.Payload);
    return Results.Ok(new { accepted = up.Count, rejected = rejected.Select(r => new { kind = r.Item.Kind, reason = r.Reason }) });
});

app.MapHub<SocialHub>("/hub/social");
app.Run();

// ------------------------------------------------------------------ contracts
public sealed record RegisterRequest(string? Name, string? Password, int BirthYear);
public sealed record LoginRequest(string? Name, string? Password);
public sealed record PublishRequest(string Title, string? Description, string? Scene);
public sealed record RateRequest(int Stars);
public sealed record ReportRequest(string? Reason);
public sealed record ModerationRequest(string? Note);
public sealed record PurchaseRequest(string? ItemId);
public sealed record RewardRequest(string? Player, long Coins);
public sealed record ScoreRequest(string? Game, string? Player, long Score);
public sealed record SyncItemDto(string? Kind, string? GameId, string? Payload);
public sealed record SyncRequest(List<SyncItemDto>? Items);

/// <summary>Presence and lobby chat. Child accounts get the preset-phrase channel only.</summary>
public sealed class SocialHub(PlatformStore db) : Hub
{
    public static readonly string[] PresetPhrases = ["Halo!", "Ayo main bareng!", "Mantap!", "Makasih!", "Tunggu sebentar", "Sampai jumpa!"];

    private Account? Me => Context.GetHttpContext()?.Items["account"] as Account;

    public async Task JoinLobby(string lobby)
    {
        lobby = ChatFilter.Clean(lobby, 32);
        await Groups.AddToGroupAsync(Context.ConnectionId, lobby);
        await Clients.Group(lobby).SendAsync("presence", Me?.Name ?? "Tamu", "join");
    }

    public async Task Say(string lobby, string text)
    {
        if (Me is not { } a) throw new HubException("Sign in to chat.");
        if (a.Child && !PresetPhrases.Contains(text)) throw new HubException("Choose one of the preset phrases.");
        await Clients.Group(ChatFilter.Clean(lobby, 32)).SendAsync("chat", a.Name, ChatFilter.Clean(text));
    }
}

public partial class Program;
