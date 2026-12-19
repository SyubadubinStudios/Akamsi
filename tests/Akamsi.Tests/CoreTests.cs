using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine.World;
using Akamsi.Gameplay;
using Akamsi.Geo;
using Akamsi.Networking;
using Akamsi.Offline;
using Akamsi.Scripting.Compilation;
using Xunit;

namespace Akamsi.Tests;

public class EcsTests
{
    private struct Hp { public int Value; }
    private struct Tag;

    [Fact]
    public void CreateQueryDestroy()
    {
        var w = new World();
        var a = w.Create(new Hp { Value = 3 });
        var b = w.Create(new Hp { Value = 5 });
        w.Add(b, new Tag());
        int sum = 0;
        w.Query<Hp>((Entity e, ref Hp h) => sum += h.Value);
        Assert.Equal(8, sum);
        w.Get<Hp>(a).Value = 10;
        Assert.Equal(10, w.Get<Hp>(a).Value);
        w.Destroy(a);
        Assert.False(w.IsAlive(a));
        Assert.True(w.IsAlive(b));
        Assert.Equal(5, w.Get<Hp>(b).Value); // survives the archetype move caused by Add<Tag>
        Assert.Equal(1, w.EntityCount);
    }
}

public class ProtocolTests
{
    [Theory]
    [InlineData(0f)]
    [InlineData(1.5f)]
    [InlineData(-2.2f)]
    [InlineData(6.2f)]
    public void YawRoundTripsWithinAPrecisionStep(float yaw)
    {
        float back = Protocol.UnpackYaw(Protocol.PackYaw(yaw));
        float diff = MathF.Abs(MathF.IEEERemainder(back - yaw, MathF.Tau));
        Assert.True(diff < 0.001f, $"{yaw} -> {back}");
    }

    [Fact]
    public void AxisIsClamped()
    {
        Assert.Equal(127, Protocol.PackAxis(5f));
        Assert.Equal(-127, Protocol.PackAxis(-5f));
        Assert.Equal(0.5f, Protocol.UnpackAxis(Protocol.PackAxis(0.5f)), 2);
    }

    [Fact]
    public void NamesAreSanitized()
    {
        string n = Protocol.SanitizeName("  <script>Budi\n  ");
        Assert.DoesNotContain("<", n);
        Assert.DoesNotContain("\n", n);
        Assert.False(string.IsNullOrWhiteSpace(Protocol.SanitizeName("")));
    }
}

public class SafetyTests
{
    [Fact]
    public void ChatFilterMasksWordsLinksAndPhones()
    {
        Assert.Equal("dasar ******!", ChatFilter.Clean("dasar goblok!"));
        Assert.Contains("[tautan]", ChatFilter.Clean("main di https://contoh.example/x yuk"));
        Assert.Contains("[nomor]", ChatFilter.Clean("wa aku 0812 3456 7890"));
        Assert.True(ChatFilter.Clean(new string('a', 500)).Length <= 140);
        Assert.True(ChatFilter.IsClean("Halo semua"));
    }

    [Fact]
    public void OfflineSyncNeverMintsEconomyValue()
    {
        var items = new[]
        {
            new SyncItem(SyncKinds.Playtime, "kampung-chaos", "120"),
            new SyncItem(SyncKinds.PremiumCurrency, "kampung-chaos", "99999"),
            new SyncItem(SyncKinds.Leaderboard, "angkot-racing", "1"),
            new SyncItem("made-up", "x", ""),
        };
        var (up, rejected) = SyncPolicy.Filter(items);
        Assert.Single(up);
        Assert.Equal(3, rejected.Count);
    }

    [Fact]
    public void SandboxRejectsFileSystemAccess()
    {
        const string evil = "using System.IO; public class X { public void Run() { File.Delete(\"C:/x\"); } }";
        var diags = ScriptCompiler.Check([("Evil.cs", evil)]);
        Assert.Contains(diags, d => d.IsError);
    }
}

public class WorldGeometryTests
{
    private static readonly float[] Square = [-10, -10, 10, -10, 10, 10, -10, 10];
    private static readonly float[] Hole = [-4, -4, 4, -4, 4, 4, -4, 4];

    [Fact]
    public void PointInRing()
    {
        Assert.True(Terrain.PointInRing(Square, 0, 0));
        Assert.False(Terrain.PointInRing(Square, 11, 0));
    }

    [Fact]
    public void PolygonWithHoleKeepsTheCourtyardWalkable()
    {
        var cw = new CollisionWorld();
        cw.AddPolygon(Square, 0, 10, holes: [Hole]);
        var inHole = new Vector3(0, 0, 0);
        Assert.False(cw.Resolve(ref inHole, 0.4f, 0, 1.8f));
        var inWall = new Vector3(7, 0, 0);
        Assert.True(cw.Resolve(ref inWall, 0.4f, 0, 1.8f));
        Assert.False(Terrain.PointInRing(Square, inWall.X, inWall.Z) && !Terrain.PointInRing(Hole, inWall.X, inWall.Z));
    }
}

public class GameplayTests
{
    [Fact]
    public void QuestAdvancesThroughObjectives()
    {
        var q = new QuestBook();
        q.Define(new QuestDef { Id = "q", Title = new Line("Uji", "Test"), Objectives = [new QuestObjective(new Line("a", "a"), 2), new QuestObjective(new Line("b", "b"))] });
        Assert.True(q.Start("q"));
        q.Advance("q");
        Assert.Equal(0, q.Stage("q"));
        q.Advance("q");
        Assert.Equal(1, q.Stage("q"));
        q.Advance("q");
        Assert.True(q.IsComplete("q"));
    }

    [Fact]
    public void MakkahPrayerTimesArePlausible()
    {
        var t = PrayerTimes.Compute(new DateOnly(2026, 5, 26), 21.4225, 39.8262, 3);
        Assert.InRange(t[0], 3.8, 4.6);   // Fajr
        Assert.InRange(t[2], 12.0, 12.6); // Dhuhr
        Assert.InRange(t[4], 18.7, 19.3); // Maghrib
        Assert.True(t[5] > t[4]);         // Isha after Maghrib (Umm al-Qura: +90 min)
    }

    [Fact]
    public void ManasikProgramsHaveAllRites()
    {
        Assert.Equal(8, Games.Manasik.ManasikProgress.Umrah.Length);
        Assert.Equal(15, Games.Manasik.ManasikProgress.Haji.Length);
        var p = new Games.Manasik.ManasikProgress { Scenario = Games.Manasik.ManasikScenario.Haji, Step = 6, Female = true, Score = 120 };
        var st = new Dictionary<string, string>();
        p.Save(st);
        var q = new Games.Manasik.ManasikProgress();
        q.Load(st);
        Assert.Equal(6, q.Step);
        Assert.True(q.Female);
        Assert.Equal(120, q.Score);
        Assert.Equal(Games.Manasik.ManasikScenario.Haji, q.Scenario);
    }

    [Fact]
    public void EveryCatalogGameHasMetadataAndKeyArt()
    {
        foreach (var g in Games.GameCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(g.Info.Title.Id));
            Assert.Equal(2, g.Info.RouteCode.Length);
            Assert.True(File.Exists(AkamsiPaths.Asset("art", "keyart", g.Info.Id + ".jpg")), g.Info.Id);
        }
    }

    [Fact]
    public void AllNineBuiltInGamesArePlayableWithSpawnAndQuest()
    {
        Assert.Equal(9, Games.GameCatalog.All.Count);
        foreach (var g in Games.GameCatalog.All)
        {
            Assert.True(g.Playable, g.Info.Id);
            var mode = g.Create!();
            Assert.Equal(g.Info.Id, mode.Info.Id);
            if (g.Info.Id == "manasik") continue; // builds its scenes from baked geodata per station
            var scene = mode.CreateScene();
            Assert.Contains(scene.Objects, o => o.Prefab == "spawn_player");
            Assert.All(scene.Objects, o => Assert.NotNull(Akamsi.Engine.Scene.PrefabCatalog.Get(o.Prefab)));
        }
    }

    [Fact]
    public void AllSixNewGamesHaveClearRoadsAndRivers()
    {
        string[] ids = ["legenda-nusantara", "angkot-racing", "warung-tycoon", "pendekar-jalanan", "penjaga-rimba", "kerajaan-langit"];
        var violations = new List<string>();
        foreach (string id in ids)
        {
            var scene = Games.GameCatalog.Find(id)!.Create!().CreateScene();
            foreach (var o in scene.Objects)
            {
                if (o.Prefab is "spawn_player" or "npc" or "ai_bot" or "sampah" or "kolam" or "dermaga_kayu") continue;
                if (o.Properties.ContainsKey("noSnap")) continue;

                // For spanning archways/banners, verify each support pole rather than the open center span!
                IEnumerable<(float X, float Z, string Tag)> points = o.Prefab switch
                {
                    "lampu_pasar_malam" => PolePair(o, 4.5f),
                    "gerbang_balap"     => PolePair(o, 5.8f),
                    "candi_tua"         => PolePair(o, 4.2f),
                    "gerbang_angin"     => PolePair(o, 4.0f),
                    "spanduk"           => PolePair(o, 1.55f).Append((o.Position.X, o.Position.Z, "[C]")),
                    _                   => [(o.Position.X, o.Position.Z, "")],
                };

                foreach (var (px, pz, tag) in points)
                {
                    foreach (var p in scene.Terrain.Paths)
                    {
                        float abx = p.To.X - p.From.X, abz = p.To.Z - p.From.Z;
                        float lenSq = MathF.Max(abx * abx + abz * abz, 1e-5f);
                        float t = Math.Clamp(((px - p.From.X) * abx + (pz - p.From.Z) * abz) / lenSq, 0f, 1f);
                        float d = MathF.Sqrt(MathF.Pow(px - (p.From.X + abx * t), 2) + MathF.Pow(pz - (p.From.Z + abz * t), 2));
                        float halfW = p.Width * 0.5f + (p.Kind == "race_road" && o.Prefab != "gerbang_balap" ? 0.8f : 0f);
                        if (d < halfW)
                            violations.Add($"{id}: {o.Prefab}{tag} at ({px:F1},{pz:F1}) sits on {p.Kind} road/river (dist {d:F2} < halfW {halfW:F2})");
                    }
                }
            }
        }
        Assert.True(violations.Count == 0, "Stray objects blocking roads/rivers:\n" + string.Join("\n", violations));

        static IEnumerable<(float X, float Z, string Tag)> PolePair(Akamsi.Engine.Scene.SceneObject o, float halfSpan)
        {
            float s = halfSpan * o.Scale;
            float c = MathF.Cos(o.Yaw), sn = MathF.Sin(o.Yaw);
            yield return (o.Position.X - c * s, o.Position.Z + sn * s, "[L]");
            yield return (o.Position.X + c * s, o.Position.Z - sn * s, "[R]");
        }
    }
}
