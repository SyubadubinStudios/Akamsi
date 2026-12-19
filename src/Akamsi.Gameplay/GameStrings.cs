using Akamsi.Core;

namespace Akamsi.Gameplay;

/// <summary>Shared gameplay strings (barks, dialogue UI, quests). Variants use suffixes .2, .3…</summary>
public static class GameStrings
{
    private static bool s_done;

    public static void Register()
    {
        if (s_done) return;
        s_done = true;
        void R(string k, string id, string en) => Loc.Register(k, id, en);
        // platform (discovery and publishing)
        R("platform.badlogin", "Nama atau kata sandi salah.", "Wrong name or password.");
        R("platform.signinfirst", "Masuk ke akun kreator dulu.", "Sign in to your creator account first.");
        R("platform.submitted", "Terkirim! Dunia ini menunggu moderasi sebelum tampil di Jelajah.", "Submitted! This world waits for moderation before it appears in Discover.");
        R("platform.unreachable", "Layanan Akamsi tidak terjangkau. Game offline tetap bisa dimainkan.", "Akamsi services are unreachable. Offline games still work.");
        R("bark.scared", "Eh... apaan tuh?!", "Uh... what was that?!");
        R("bark.scared.2", "Kok merinding ya...", "Why do I have goosebumps...");
        R("bark.scared.3", "Jangan-jangan...", "Don't tell me...");
        R("bark.scared.big", "HIIII! KABURRR!", "AAAH! RUN!");
        R("bark.scared.big.2", "Emaaaak! Tolong!", "Mooom! Help!");
        R("bark.found", "Nemu nih!", "Found one!");
        R("bark.found.2", "Wah, rezeki anak soleh.", "Lucky me!");
        R("bark.brave", "Sini kalau berani!", "Come at me!");
        R("bark.brave.2", "Tenang, aku di depan.", "Relax, I'll lead.");
        R("bark.joke", "Kalau nyasar, bilang aja lagi survei.", "If we get lost, say we're doing a survey.");
        R("bark.joke.2", "Aku bukan malas, cuma hemat tenaga.", "I'm not lazy, I'm saving energy.");
        R("bark.joke.3", "Kerja bakti? Aku bakti, kamu kerja ya.", "Community work? I'll do the community, you do the work.");
        R("bark.gossip", "Eh, denger-denger Pak RT beli motor baru...", "Psst, I heard Pak RT bought a new motorbike...");
        R("bark.gossip.2", "Katanya rumah kosong itu ada penunggunya.", "They say the empty house is haunted.");
        R("bark.greet", "Mari, mampir dulu!", "Hello, stop by for a bit!");
        R("bark.greet.2", "Sehat, Mas? Sehat, Mbak?", "Doing well?");
        R("bark.chat", "Cuaca panas banget ya hari ini.", "Hot today, isn't it.");
        R("bark.chat.2", "Nanti malam ronda giliran siapa?", "Whose turn is night watch tonight?");
        R("bark.follow", "Siap, ikut!", "On it, following!");
        R("bark.wait", "Oke, aku tunggu sini.", "Okay, I'll wait here.");
        R("bark.fetch", "Aku cariin ya!", "I'll go look!");
        R("bark.retreat", "Mundur dulu, mundur!", "Fall back, fall back!");
        R("dlg.next", "Lanjut", "Next");
        R("dlg.close", "Tutup", "Close");
        R("dlg.generated", "dialog AI", "AI dialogue");
        R("quest.done", "Selesai!", "Done!");
        R("quest.new", "Misi baru: {0}", "New quest: {0}");
        R("quest.complete", "Misi selesai: {0}", "Quest complete: {0}");
        R("quest.reward", "+{0} koin kampung", "+{0} kampung coins");
        R("hud.coins", "Koin Kampung", "Kampung Coins");
        R("hud.talk", "[E] Ngobrol dengan {0}", "[E] Talk to {0}");
        R("hud.pickup", "[E] Ambil {0}", "[E] Pick up {0}");
        R("hud.use", "[E] Pakai {0}", "[E] Use {0}");
        R("hud.inventory", "Bawaan", "Inventory");
        R("hud.commands", "Perintah AI: 1 Ikuti · 2 Tunggu · 3 Bantu · 4 Cari · 5 Mundur", "AI orders: 1 Follow · 2 Wait · 3 Help · 4 Find · 5 Retreat");
        R("hud.emotes", "Emote: Z Lambai · X Ketawa · C Sorak · V Mikir", "Emotes: Z Wave · X Laugh · C Cheer · V Think");
        R("hud.paused", "Jeda", "Paused");
        R("hud.online", "Online · {0} pemain · {1} ms", "Online · {0} players · {1} ms");
        R("hud.offline", "Offline · AI aktif", "Offline · AI active");
        R("script.faulted", "Skrip {0} dimatikan: {1}", "Script {0} disabled: {1}");
    }

    /// <summary>Picks a random variant of a loc key (key, key.2, key.3...).</summary>
    public static string Variant(string key, FastRandom rng)
    {
        int n = 1;
        while (Loc.Has($"{key}.{n + 1}")) n++;
        int pick = rng.Range(1, n + 1);
        return pick == 1 ? Loc.T(key) : Loc.T($"{key}.{pick}");
    }
}
