using System.Collections.Frozen;

namespace Akamsi.Core;

public enum Language : byte { Indonesian, English }

/// <summary>
/// Tiny two-language string table (Bahasa Indonesia default, English secondary).
/// Modules register extra entries at startup with <see cref="Register"/>. Lookups are dictionary reads;
/// the table is frozen after <see cref="Freeze"/> for faster reads on the hot path.
/// </summary>
public static class Loc
{
    private static readonly Dictionary<string, (string Id, string En)> s_builder = new(StringComparer.Ordinal);
    private static FrozenDictionary<string, (string Id, string En)>? s_frozen;
    private static readonly Lock s_gate = new();

    public static Language Current { get; set; } = Language.Indonesian;

    public static event Action? LanguageChanged;

    static Loc() => CoreStrings.RegisterAll();

    public static void Register(string key, string indonesian, string english)
    {
        lock (s_gate)
        {
            s_builder[key] = (indonesian, english);
            s_frozen = null;
        }
    }

    public static void Freeze()
    {
        lock (s_gate) s_frozen = s_builder.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public static void Toggle()
    {
        Current = Current == Language.Indonesian ? Language.English : Language.Indonesian;
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        var table = s_frozen;
        (string Id, string En) entry;
        bool found;
        if (table is not null) found = table.TryGetValue(key, out entry);
        else lock (s_gate) found = s_builder.TryGetValue(key, out entry);
        if (!found) return key;
        return Current == Language.Indonesian ? entry.Id : entry.En;
    }

    public static string T(string key, params object[] args) => string.Format(T(key), args);

    public static bool Has(string key)
    {
        lock (s_gate) return s_builder.ContainsKey(key);
    }

    /// <summary>All registered keys (used by tests to make sure both languages are filled).</summary>
    public static IReadOnlyCollection<KeyValuePair<string, (string Id, string En)>> Entries()
    {
        lock (s_gate) return s_builder.ToArray();
    }
}

internal static class CoreStrings
{
    public static void RegisterAll()
    {
        void R(string k, string id, string en) => Loc.Register(k, id, en);
        R("app.tagline", "Anak Kampung Sini. Jelajahi Nusantara, Ciptakan Duniamu.", "Locals of the Kampung. Explore the Archipelago, Create Your World.");
        R("menu.play", "Main", "Play");
        R("menu.discover", "Jelajahi", "Discover");
        R("menu.library", "Koleksi", "Library");
        R("menu.studio", "Studio", "Studio");
        R("menu.settings", "Pengaturan", "Settings");
        R("menu.credits", "Kredit", "Credits");
        R("menu.quit", "Keluar", "Quit");
        R("menu.back", "Kembali", "Back");
        R("menu.resume", "Lanjutkan", "Resume");
        R("menu.save", "Simpan", "Save");
        R("menu.load", "Muat", "Load");
        R("menu.mainmenu", "Menu Utama", "Main Menu");
        R("menu.start", "Mulai", "Start");
        R("menu.language", "Bahasa: Indonesia", "Language: English");
        R("mode.offline", "Offline", "Offline");
        R("mode.online", "Online", "Online");
        R("mode.offline.desc", "Main tanpa internet bersama AI companion, AI player, dan NPC.", "Play without internet alongside AI companions, AI players and NPCs.");
        R("mode.online.desc", "Gabung server dedicated dan main bareng manusia.", "Join a dedicated server and play with humans.");
        R("ai.label", "AI", "AI");
        R("ai.cmd.follow", "Ikuti", "Follow");
        R("ai.cmd.wait", "Tunggu", "Wait");
        R("ai.cmd.attack", "Serang", "Attack");
        R("ai.cmd.help", "Bantu", "Help");
        R("ai.cmd.fetch", "Cari Item", "Find Items");
        R("ai.cmd.build", "Bangun", "Build");
        R("ai.cmd.retreat", "Mundur", "Retreat");
        R("ai.role.tank", "Tank", "Tank");
        R("ai.role.healer", "Penyembuh", "Healer");
        R("ai.role.scout", "Pengintai", "Scout");
        R("ai.role.driver", "Sopir", "Driver");
        R("ai.role.builder", "Tukang", "Builder");
        R("ai.role.comic", "Pelawak", "Comic Relief");
        R("ai.p.santai", "Santai", "Laid-back");
        R("ai.p.kompetitif", "Kompetitif", "Competitive");
        R("ai.p.penolong", "Penolong", "Helpful");
        R("ai.p.iseng", "Tukang Iseng", "Prankster");
        R("ai.p.penakut", "Penakut", "Scaredy-cat");
        R("ai.p.nekat", "Nekat", "Reckless");
        R("ai.p.hemat", "Hemat", "Thrifty");
        R("ai.p.gosip", "Tukang Gosip", "Gossip");
        R("ai.d.pemula", "Pemula", "Beginner");
        R("ai.d.normal", "Normal", "Normal");
        R("ai.d.jago", "Jago", "Skilled");
        R("ai.d.legenda", "Legenda", "Legend");
        R("hud.interact", "[E] Bicara / Ambil", "[E] Talk / Pick up");
        R("hud.quest", "Misi", "Quest");
        R("hud.saved", "Permainan tersimpan", "Game saved");
        R("hud.loaded", "Permainan dimuat", "Game loaded");
        R("hud.time", "Jam", "Time");
        R("hud.companions", "Teman AI", "AI Companions");
        R("settings.quality", "Kualitas Grafis", "Graphics Quality");
        R("settings.quality.low", "Rendah", "Low");
        R("settings.quality.medium", "Sedang", "Medium");
        R("settings.quality.high", "Tinggi", "High");
        R("settings.volume", "Volume", "Volume");
        R("settings.subtitles", "Subtitle", "Subtitles");
        R("settings.reducemotion", "Kurangi Gerakan Kamera", "Reduce Camera Motion");
        R("settings.uiscale", "Skala UI", "UI Scale");
        R("settings.llm", "Dialog AI Generatif (online, opsional)", "Generative AI Dialogue (online, optional)");
        R("common.on", "Aktif", "On");
        R("common.off", "Mati", "Off");
        R("common.comingsoon", "Segera Hadir", "Coming Soon");
        R("common.offlineready", "Siap Offline", "Offline Ready");
    }
}
