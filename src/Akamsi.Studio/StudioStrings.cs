using Akamsi.Core;

namespace Akamsi.Studio;

internal static class StudioStrings
{
    private static bool s_done;

    public static void Register()
    {
        if (s_done) return;
        s_done = true;
        void R(string k, string id, string en) => Loc.Register(k, id, en);
        R("studio.new", "Baru", "New");
        R("studio.template", "Templat", "Template");
        R("studio.undo", "Urungkan", "Undo");
        R("studio.redo", "Ulangi", "Redo");
        R("studio.tool.select", "Pilih", "Select");
        R("studio.tool.move", "Geser", "Move");
        R("studio.tool.rotate", "Putar", "Rotate");
        R("studio.tool.path", "Jalan", "Path");
        R("studio.playtest", "Coba Main", "Playtest");
        R("studio.stop", "Berhenti", "Stop");
        R("studio.objects", "objek", "objects");
        R("studio.scripts", "skrip", "scripts");
        R("studio.created", "Dunia baru: {0}", "New world: {0}");
        R("studio.saved", "Tersimpan: {0}", "Saved: {0}");
        R("studio.opened", "Dibuka: {0}", "Opened: {0}");
        R("studio.scripterrors", "{0} error skrip. Coba main tetap jalan tanpa skrip itu.", "{0} script errors. Playtest runs without those scripts.");
        R("studio.hint.select", "Klik objek untuk memilih · Klik kanan + seret untuk memutar kamera", "Click an object to select it · Right-drag to orbit");
        R("studio.hint.move", "Seret objek di tanah · Ctrl = snap 1 m", "Drag an object along the ground · Ctrl snaps to 1 m");
        R("studio.hint.rotate", "Seret ke kiri/kanan untuk memutar · Ctrl = 22,5°", "Drag left/right to rotate · Ctrl snaps to 22.5°");
        R("studio.hint.place", "Klik tanah untuk menaruh · Shift = taruh lagi · Esc = batal", "Click the ground to place · Shift places again · Esc cancels");
        R("studio.hint.path", "Seret untuk menggambar jalan · Shift = jalan tanah", "Drag to draw a road · Shift for a dirt path");
        R("studio.prompt.thinking", "{0} sedang membangun…", "{0} is building…");
        R("studio.hierarchy", "Isi Dunia", "Hierarchy");
        R("studio.prefabs", "Barang", "Prefabs");
        R("studio.search", "Cari…", "Search…");
        R("studio.emptyhier", "Belum ada objek. Ambil dari tab Barang, atau minta di Bangun dengan Prompt.", "No objects yet. Pick some from Prefabs, or ask Build with Prompt.");
        R("studio.cat.building", "Bangunan", "Buildings");
        R("studio.cat.nature", "Alam", "Nature");
        R("studio.cat.prop", "Perabot", "Props");
        R("studio.cat.vehicle", "Kendaraan", "Vehicles");
        R("studio.cat.light", "Lampu", "Lights");
        R("studio.cat.gameplay", "Gameplay", "Gameplay");
        R("studio.cat.character", "Karakter", "Characters");
        R("studio.cat.marker", "Penanda", "Markers");
        R("studio.cat.horror", "Horor", "Horror");
        R("studio.light", "cahaya", "light");
        R("studio.inspector", "Inspektur", "Inspector");
        R("studio.prompt", "Bangun dengan Prompt", "Build with Prompt");
        R("studio.script", "Skrip", "Scripts");
        R("studio.world", "Dunia", "World");
        R("studio.publish", "Terbit", "Publish");
        R("studio.tab.prompt", "Prompt AI", "AI Prompt");
        R("studio.pub.title", "Terbitkan dunia ini", "Publish this world");
        R("studio.pub.hint", "Kirim dunia ke platform Akamsi. Skrip diperiksa sandbox lagi, lalu moderator meninjau sebelum tampil di Jelajah. Akun di bawah 13 tahun tidak bisa menerbitkan.", "Send this world to the Akamsi platform. Scripts are sandbox-checked again, then a moderator reviews it before it appears in Discover. Accounts under 13 can't publish.");
        R("studio.pub.server", "Server platform", "Platform server");
        R("studio.pub.account", "Akun kreator", "Creator account");
        R("studio.pub.name", "Nama akun", "Account name");
        R("studio.pub.password", "Kata sandi", "Password");
        R("studio.pub.signin", "Masuk", "Sign in");
        R("studio.pub.signout", "Keluar", "Sign out");
        R("studio.pub.signedin", "Masuk sebagai {0}", "Signed in as {0}");
        R("studio.pub.as", "Masuk sebagai {0}", "Signed in as {0}");
        R("studio.pub.working", "Sebentar…", "Working…");
        R("studio.pub.worldtitle", "Judul dunia", "World title");
        R("studio.pub.description", "Deskripsi singkat", "Short description");
        R("studio.pub.summary", "{0} objek · {1} skrip akan dikirim", "{0} objects · {1} scripts will be sent");
        R("studio.pub.send", "Kirim untuk moderasi", "Submit for moderation");
        R("studio.name", "Nama", "Name");
        R("studio.noselection", "Pilih objek di viewport atau di daftar Isi Dunia untuk mengubah posisi, warna, dialog, skrip dan propertinya.", "Select an object in the viewport or the Hierarchy to edit its position, color, dialogue, script and properties.");
        R("studio.height", "Tinggi", "Height");
        R("studio.scale", "Ukuran", "Scale");
        R("studio.tint", "Warna cat", "Paint color");
        R("studio.dialogue", "Dialog (satu baris per ucapan)", "Dialogue (one line per message)");
        R("studio.dialoguehint", "Mampir dulu, Mas!", "Stop by for a bit!");
        R("studio.behaviour", "Perilaku (kelas GameBehaviour)", "Behaviour (GameBehaviour class)");
        R("studio.behaviourhint", "PapanSkor", "Scoreboard");
        R("studio.properties", "Properti", "Properties");
        R("studio.value", "nilai", "value");
        R("studio.add", "Tambah", "Add");
        R("studio.focus", "Fokus", "Focus");
        R("studio.duplicate", "Gandakan", "Duplicate");
        R("studio.delete", "Hapus", "Delete");
        R("studio.shortcuts", "Pintasan", "Shortcuts");
        R("studio.sc.orbit", "Putar kamera", "Orbit camera");
        R("studio.sc.fly", "Terbang", "Fly");
        R("studio.sc.pan", "Geser kamera", "Pan camera");
        R("studio.sc.tools", "Pilih · Geser · Putar · Jalan", "Select · Move · Rotate · Path");
        R("studio.sc.snap", "Snap saat geser/putar", "Snap while moving/rotating");
        R("studio.sc.dupdel", "Gandakan / hapus", "Duplicate / delete");
        R("studio.worldname", "Nama dunia", "World name");
        R("studio.description", "Deskripsi", "Description");
        R("studio.environment", "Suasana", "Environment");
        R("studio.timeofday", "Jam", "Time of day");
        R("studio.fog", "Kabut", "Fog");
        R("studio.rain", "Hujan", "Rain");
        R("studio.daylength", "Panjang hari (menit)", "Day length (min)");
        R("studio.timeflows", "Waktu berjalan", "Time flows");
        R("studio.terrain", "Tanah", "Terrain");
        R("studio.hills", "Bukit", "Hills");
        R("studio.flat", "Area datar", "Flat area");
        R("studio.water", "Air", "Water");
        R("studio.reroll", "Acak bukit ({0})", "Reroll hills ({0})");
        R("studio.paths", "{0} jalan digambar", "{0} paths painted");
        R("studio.clearpaths", "Hapus semua jalan", "Clear all paths");
        R("studio.story", "Catatan cerita", "Story notes");
        R("studio.attachments", "lampiran", "attachments");
        R("studio.attach.missing", "File tidak ditemukan.", "File not found.");
        R("studio.attach.unsupported", "Jenis file {0} belum didukung. Pakai gambar, PDF, atau teks.", "{0} files aren't supported. Use images, PDFs or text.");
        R("studio.attach.limit", "Maksimal 8 lampiran per prompt.", "Up to 8 attachments per prompt.");
        R("studio.attach.novision", "{0} tidak bisa melihat gambar. Pilih model Claude atau Azure untuk referensi visual.", "{0} can't see images. Pick a Claude or Azure model for visual references.");
        R("studio.attach.added", "Terlampir: {0}", "Attached: {0}");
        R("studio.prompt.nokey", "Model ini belum punya API key. Isi key di atas, atau pilih Ollama (lokal).", "This model has no API key. Add one above, or pick Ollama (local).");
        R("studio.prompt.nokey.short", "perlu key", "needs key");
        R("studio.prompt.cancelled", "Dibatalkan.", "Cancelled.");
        R("studio.prompt.badjson", "Model membalas dengan format yang tidak bisa dibaca ({0}). Coba lagi atau pilih model lain.", "The model replied in a format Studio can't read ({0}). Try again or pick another model.");
        R("studio.prompt.ready", "Rencana siap: {0} perubahan ({1} token)", "Plan ready: {0} changes ({1} tokens)");
        R("studio.prompt.applied", "{0} perubahan diterapkan · Ctrl+Z untuk mengurungkan", "{0} changes applied · Ctrl+Z to undo");
        R("studio.prompt.model", "MODEL", "MODEL");
        R("studio.prompt.local", "lokal", "local");
        R("studio.prompt.ready.key", "siap", "ready");
        R("studio.prompt.vision", "teks+gambar", "text+image");
        R("studio.prompt.keyhint", "Tempel API key {0}. Key disimpan hanya di folder data perangkat ini, tidak pernah ikut di dunia yang kamu terbitkan.", "Paste your {0} API key. It's stored only in this device's data folder and never in worlds you publish.");
        R("studio.prompt.keysaved", "API key tersimpan di perangkat ini.", "API key saved on this device.");
        R("studio.prompt.effort", "Ketelitian", "Effort");
        R("studio.effort.low", "Cepat", "Fast");
        R("studio.effort.medium", "Seimbang", "Balanced");
        R("studio.effort.high", "Teliti", "Thorough");
        R("studio.prompt.placeholder", "Ceritakan dunia yang mau dibangun… (Ctrl+Enter untuk kirim)", "Describe what to build… (Ctrl+Enter to send)");
        R("studio.prompt.pathhint", "Path gambar, PDF, cerita, atau skrip", "Path to an image, PDF, story or script");
        R("studio.prompt.attach", "Lampirkan", "Attach");
        R("studio.prompt.drop", "atau seret file ke jendela Studio", "or drop files onto the Studio window");
        R("studio.prompt.send", "Bangun", "Build");
        R("studio.prompt.cancel", "Batalkan", "Cancel");
        R("studio.prompt.intro", "Ceritakan apa yang mau dibangun. Lampirkan contoh art atau suasana, cerita, atau skrip sebagai referensi. Studio menampilkan rencana perubahannya dulu; kamu pilih mana yang diterapkan, dan semuanya bisa diurungkan.", "Describe what to build. Attach concept art or a mood shot, a story, or a script as reference. Studio shows the planned changes first; you choose what to apply, and it can all be undone.");
        R("studio.prompt.examples", "Contoh", "Examples");
        R("studio.prompt.ex1", "Bikin pasar malam di lapangan: 6 lapak, lampu gantung, komidi putar kecil, dan 3 pedagang yang menawarkan dagangan dengan lucu.", "Build a night market on the field: 6 stalls, string lights, a small carousel, and 3 vendors who pitch their goods in funny ways.");
        R("studio.prompt.ex2", "Ubah jadi senja hujan, tambah genangan di jalan, dan buat Pak Hansip berkeliling menyuruh warga berteduh.", "Make it a rainy dusk, add puddles on the road, and have Pak Hansip patrol telling villagers to take cover.");
        R("studio.prompt.ex3", "Dari cerita yang kulampirkan, buat quest mencari 3 benda pusaka yang disembunyikan di sekitar pohon beringin.", "From the story I attached, make a quest to find 3 heirlooms hidden around the banyan tree.");
        R("studio.prompt.you", "KAMU", "YOU");
        R("studio.prompt.plan", "Rencana · {0}/{1} dipilih", "Plan · {0}/{1} selected");
        R("studio.prompt.apply", "Terapkan {0} perubahan", "Apply {0} changes");
        R("studio.prompt.discard", "Buang", "Discard");
        R("studio.newscript", "Skrip baru", "New script");
        R("studio.noscripts", "Belum ada skrip. Buat skrip baru, seret file .cs ke sini, atau minta di Bangun dengan Prompt.", "No scripts yet. Create one, drop a .cs file here, or ask Build with Prompt.");
        R("studio.script.ok", "Lolos sandbox dan kompilasi.", "Passes the sandbox and compiles.");
        R("studio.attachto.none", "Pilih objek untuk memasang skrip", "Select an object to attach this script");
        R("studio.attachto", "Pasang ke {0}", "Attach to {0}");
        R("studio.attached", "{0} terpasang di {1}", "{0} attached to {1}");
    }

    public static string ScriptTemplate(string cls) => $$"""
        using Akamsi.Scripting;

        // Skrip berjalan di sandbox: tanpa file, jaringan, thread, atau refleksi.
        // Scripts run sandboxed: no files, network, threads or reflection.
        public class {{cls}} : GameBehaviour
        {
            private int _kunjungan;

            public override void OnStart()
            {
                Self.Say("Halo, Akamsi!", 3);
            }

            public override void OnInteract(IPlayer player)
            {
                _kunjungan++;
                Dialogue.Say(_kunjungan == 1
                    ? $"Wah, {player.Name}! Baru pertama mampir, ya?"
                    : $"Mampir lagi? Sudah {_kunjungan} kali, lho.");
            }

            public override void OnTimeChanged(int hour)
            {
                if (hour == 18) Self.Say("Sudah magrib, pulang dulu!", 4);
            }
        }
        """;
}
