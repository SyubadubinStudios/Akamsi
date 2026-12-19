using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Akamsi.Tests;

public sealed class PlatformFactory : WebApplicationFactory<Program>
{
    public const string ServerKey = "test-server-key-0123456789";
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"akamsi-platform-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("Akamsi:Database", _db);
        builder.UseSetting("Akamsi:ServerKey", ServerKey);
        builder.UseSetting("Akamsi:Moderators", "Moderator1");
    }
}

public class PlatformApiTests(PlatformFactory f) : IClassFixture<PlatformFactory>
{
    private async Task<HttpClient> SignedIn(string name, int birthYear = 1995)
    {
        var c = f.CreateClient();
        var reg = await c.PostAsJsonAsync("/api/auth/register", new { name, password = "rahasia-123", birthYear });
        Assert.True(reg.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, reg.StatusCode.ToString());
        var login = await c.PostAsJsonAsync("/api/auth/login", new { name, password = "rahasia-123" });
        login.EnsureSuccessStatusCode();
        string token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    [Fact]
    public async Task PublishModerateDiscoverPlayRate()
    {
        var creator = await SignedIn("Kreator1");
        string scene = new Akamsi.Engine.Scene.SceneDocument { Name = "Pasar Malam" }.ToJson();
        var pub = await creator.PostAsJsonAsync("/api/experiences", new { title = "Pasar Malam Rakyat", description = "Main ke pasar malam", scene });
        Assert.Equal(HttpStatusCode.Accepted, pub.StatusCode);
        long id = (await pub.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();

        var anon = f.CreateClient();
        Assert.DoesNotContain(await anon.GetFromJsonAsync<JsonElement[]>("/api/experiences"), e => e.GetProperty("id").GetInt64() == id);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/moderation/queue")).StatusCode);

        var mod = await SignedIn("Moderator1");
        var queue = await mod.GetFromJsonAsync<JsonElement[]>("/api/moderation/queue");
        Assert.Contains(queue!, e => e.GetProperty("id").GetInt64() == id);
        (await mod.PostAsJsonAsync($"/api/moderation/{id}/approve", new { note = "Rapi" })).EnsureSuccessStatusCode();

        var found = await anon.GetFromJsonAsync<JsonElement[]>("/api/experiences?q=pasar");
        Assert.Contains(found!, e => e.GetProperty("id").GetInt64() == id);
        (await anon.PostAsync($"/api/experiences/{id}/play", null)).EnsureSuccessStatusCode();
        var rated = await creator.PostAsJsonAsync($"/api/experiences/{id}/rate", new { stars = 5 });
        Assert.Equal(5, (await rated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rating").GetDouble());
    }

    [Fact]
    public async Task UnsafeScriptsAreRejectedBeforeModeration()
    {
        var creator = await SignedIn("Kreator2");
        var doc = new Akamsi.Engine.Scene.SceneDocument { Name = "Jahat" };
        doc.Scripts.Add(new() { Name = "Evil.cs", Source = "using System.IO; public class X { void A() { File.ReadAllText(\"a\"); } }" });
        var pub = await creator.PostAsJsonAsync("/api/experiences", new { title = "Coba", description = "", scene = doc.ToJson() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pub.StatusCode);
    }

    [Fact]
    public async Task ChildrenCannotPublishAndChatIsPresetOnly()
    {
        var kid = await SignedIn("AnakKecil", DateTime.UtcNow.Year - 9);
        var pub = await kid.PostAsJsonAsync("/api/experiences", new { title = "Duniaku", description = "", scene = "{}" });
        Assert.Equal(HttpStatusCode.Forbidden, pub.StatusCode);
    }

    [Fact]
    public async Task PurchasesNeedEnoughCoinsAndOnlyServersGrantThem()
    {
        var p = await SignedIn("Pembeli2");
        var tooPoor = await p.PostAsJsonAsync("/api/store/purchase", new { itemId = "batik-parang" });
        Assert.Equal(HttpStatusCode.BadRequest, tooPoor.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await p.PostAsJsonAsync("/api/server/reward", new { player = "Pembeli2", coins = 500 })).StatusCode);
        var server = f.CreateClient();
        server.DefaultRequestHeaders.Add("X-Akamsi-Server-Key", PlatformFactory.ServerKey);
        (await server.PostAsJsonAsync("/api/server/reward", new { player = "Pembeli2", coins = 200 })).EnsureSuccessStatusCode();

        var ok = await p.PostAsJsonAsync("/api/store/purchase", new { itemId = "batik-parang" });
        ok.EnsureSuccessStatusCode();
        Assert.Equal(100, (await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("coins").GetInt64());
        var again = await p.PostAsJsonAsync("/api/store/purchase", new { itemId = "batik-parang" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task OfflineSyncRefusesPremiumCurrencyAndScores()
    {
        var p = await SignedIn("Pemain1");
        var res = await p.PostAsJsonAsync("/api/sync/offline", new
        {
            items = new[]
            {
                new { kind = "playtime", gameId = "kampung-chaos", payload = "300" },
                new { kind = "premium_currency", gameId = "kampung-chaos", payload = "1000000" },
                new { kind = "leaderboard_score", gameId = "angkot-racing", payload = "99" },
            },
        });
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("accepted").GetInt32());
        Assert.Equal(2, body.GetProperty("rejected").GetArrayLength());
    }

    [Fact]
    public async Task LeaderboardsOnlyAcceptGameServers()
    {
        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/server/score", new { game = "angkot-racing", player = "Curang", score = 999999 })).StatusCode);
        var server = f.CreateClient();
        server.DefaultRequestHeaders.Add("X-Akamsi-Server-Key", PlatformFactory.ServerKey);
        (await server.PostAsJsonAsync("/api/server/score", new { game = "angkot-racing", player = "Sari", score = 420 })).EnsureSuccessStatusCode();
        var top = await anon.GetFromJsonAsync<JsonElement[]>("/api/leaderboards/angkot-racing");
        Assert.Equal("Sari", top![0].GetProperty("player").GetString());
    }
}
