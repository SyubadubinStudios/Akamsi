using System.Net.Http.Json;
using Akamsi.Client.Platform;
using Akamsi.Engine.Scene;
using Xunit;

namespace Akamsi.Tests;

/// <summary>The Player/Studio client against the real platform API, hosted in-process.</summary>
public class PlatformClientTests(PlatformFactory f) : IClassFixture<PlatformFactory>
{
    private PlatformClient Client() => new("http://localhost", f.Server.CreateHandler());

    [Fact]
    public async Task StudioPublishesAndPlayerDiscoversAfterModeration()
    {
        using (var raw = f.CreateClient())
        {
            await raw.PostAsJsonAsync("/api/auth/register", new { name = "StudioKreator", password = "rahasia-123", birthYear = 1990 });
            await raw.PostAsJsonAsync("/api/auth/register", new { name = "Moderator1", password = "rahasia-123", birthYear = 1985 });
        }
        using var studio = Client();
        Assert.NotNull(await studio.SignInAsync("StudioKreator", "salah-sandi"));
        Assert.Null(await studio.SignInAsync("StudioKreator", "rahasia-123"));

        var scene = new SceneDocument { Name = "Lomba Agustusan", Description = "Panjat pinang dan balap karung" };
        scene.Objects.Add(new SceneObject { Id = 1, Prefab = "spawn_player" });
        scene.Objects.Add(new SceneObject { Id = 2, Prefab = "tiang_pinang", Name = "Tiang Pinang" });
        var result = await studio.PublishAsync("Lomba Agustusan", "Panjat pinang!", scene);
        Assert.True(result.Accepted, result.Message);

        using var player = Client();
        Assert.DoesNotContain(await player.DiscoverAsync(), x => x.Id == result.Id);

        using (var mod = f.CreateClient())
        {
            var login = await mod.PostAsJsonAsync("/api/auth/login", new { name = "Moderator1", password = "rahasia-123" });
            var token = (await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("token").GetString();
            mod.DefaultRequestHeaders.Authorization = new("Bearer", token);
            (await mod.PostAsJsonAsync($"/api/moderation/{result.Id}/approve", new { note = "Seru" })).EnsureSuccessStatusCode();
        }

        var listed = await player.DiscoverAsync("agustus");
        var entry = Assert.Single(listed, x => x.Id == result.Id);
        Assert.Equal("StudioKreator", entry.Owner);
        var doc = await player.DownloadAsync(entry.Id);
        Assert.NotNull(doc);
        Assert.Contains(doc!.Objects, o => o.Prefab == "tiang_pinang");
        Assert.Equal(1, (await player.DiscoverAsync("agustus")).Single(x => x.Id == entry.Id).Plays);
    }

    [Fact]
    public async Task UnsafeScriptIsRefusedWithDiagnosticsAndOfflineFailsSoft()
    {
        using (var raw = f.CreateClient())
            await raw.PostAsJsonAsync("/api/auth/register", new { name = "Kreator2", password = "rahasia-123", birthYear = 1992 });
        using var studio = Client();
        Assert.Null(await studio.SignInAsync("Kreator2", "rahasia-123"));
        var scene = new SceneDocument { Name = "Jahat" };
        scene.Scripts.Add(new SceneScript { Name = "Jahat.cs", Source = "using Akamsi.Scripting;\npublic class Jahat : GameBehaviour { public override void OnStart() { System.IO.File.Delete(\"x\"); } }" });
        var result = await studio.PublishAsync("Jahat", "", scene);
        Assert.False(result.Accepted);
        Assert.NotEmpty(result.Diagnostics);

        using var offline = new PlatformClient("http://127.0.0.1:9");
        Assert.Empty(await offline.DiscoverAsync());
        Assert.False(await offline.IsHealthyAsync());
        Assert.NotNull(await offline.SignInAsync("x", "y"));
    }
}
