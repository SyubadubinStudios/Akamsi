using Akamsi.Core;

namespace Akamsi.Player;

internal static class PlayerStrings
{
    private static bool s_done;

    public static void Register()
    {
        if (s_done) return;
        s_done = true;
        void R(string k, string id, string en) => Loc.Register(k, id, en);
        R("player.hero", "Mau main ke mana hari ini?", "Where are we playing today?");
        R("player.players", "pemain", "players");
        R("player.playoffline", "Main Offline bareng AI", "Play Offline with AI");
        R("player.playonline", "Gabung Online", "Join Online");
        R("player.planned", "Masih dibangun di Studio. Pantau terus trayeknya!", "Still being built in Studio. Watch this route!");
        R("player.discoverhint.online", "Game bawaan, dunia di perangkat ini, dan {0} dunia online dari {1}.", "Built-in games, worlds on this device and {0} online worlds from {1}.");
        R("player.downloading", "Mengunduh \"{0}\"…", "Downloading \"{0}\"…");
        R("player.onlineby", "oleh {0} · {1} · {2}× main", "by {0} · {1} · {2} plays");
        R("player.rated", "nilai {0}", "rated {0}");
        R("player.newworld", "baru", "new");
        R("player.onlineworld", "Dunia online", "Online world");
        R("player.discoverhint", "Game bawaan dan dunia buatan kreator yang tersimpan di perangkat ini.", "Built-in games and creator worlds saved on this device.");
        R("player.creatorworld", "Dunia Kreator", "Creator World");
        R("player.setup", "Atur Tim AI", "Set Up Your AI Team");
        R("player.setuphint", "Siapa yang ikut ke {0}? Klik kepribadian, peran, dan tingkat untuk menggantinya.", "Who's coming to {0}? Click personality, role and level to change them.");
        R("player.name", "Nama", "Name");
        R("player.personality", "Kepribadian: menentukan cara AI bereaksi", "Personality: how the AI reacts");
        R("player.role", "Peran dalam tim", "Role in the team");
        R("player.difficulty", "Tingkat", "Level");
        R("player.remove", "Hapus", "Remove");
        R("player.addcompanion", "Tambah teman AI", "Add AI companion");
        R("player.aiplayers", "Pemain AI", "AI Players");
        R("player.aiplayerscount", "Jumlah pemain AI yang mengisi slot kosong", "AI players filling empty slots");
        R("player.aialways", "Semua pemain AI selalu diberi label AI. Mereka tidak menyamar jadi manusia.", "Every AI player is always labeled AI. They never pose as humans.");
        R("player.llmready", "Penyedia LLM siap. Dialog tetap jalan offline tanpa LLM.", "LLM provider ready. Dialogue still works offline without it.");
        R("player.llmmissing", "Belum ada kunci LLM. NPC pakai dialog tulisan tangan.", "No LLM key yet. NPCs use authored dialogue.");
        R("player.llmexplain", "Opsional dan butuh internet. NPC tetap memakai dialog yang ditulis kreator sebagai cadangan. Jawaban disaring dan tidak memengaruhi ekonomi.", "Optional and needs internet. NPCs keep the creator's authored lines as fallback. Replies are filtered and never affect the economy.");
        R("player.server", "Alamat server", "Server address");
        R("player.serverhint", "Jalankan server sendiri: dotnet run --project src/Akamsi.Server", "Host your own: dotnet run --project src/Akamsi.Server");
        R("player.join", "Gabung", "Join");
        R("player.display", "Tampilan & Kontrol", "Display & Controls");
        R("player.mouse", "Sensitivitas Mouse", "Mouse Sensitivity");
        R("player.ai", "AI", "AI");
        R("player.offlinehint", "Semua game bawaan bisa dimainkan tanpa internet.", "Every built-in game plays without internet.");
        R("player.nosave", "Belum ada simpanan untuk game ini.", "No save for this game yet.");
        R("player.screenshot", "Tangkapan layar disimpan", "Screenshot saved");
        R("player.nostudio", "Studio belum di-build. Jalankan: dotnet build src/Akamsi.Studio", "Studio isn't built yet. Run: dotnet build src/Akamsi.Studio");
        R("player.studioopen", "Membuka Akamsi Studio…", "Opening Akamsi Studio…");
    }
}
