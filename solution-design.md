# AKAMSI
## Game Design Document (GDD) dan Arsitektur Platform UGC Multiplayer/Offline

**Tagline:** *Anak Kampung Sini. Jelajahi Nusantara, Ciptakan Duniamu.*

**Status:** Konsep desain produk dan arsitektur awal. **Target:** .NET 10, C#, raylib-cs, Avalonia UI, desktop dan mobile melalui host spesifik platform.

## 1. Visi

**Akamsi** adalah platform kreasi game 3D dan komunitas ala Roblox dengan karakter, cerita, humor, lingkungan, budaya, legenda, dan makhluk mitologi Indonesia. Pemain dapat bermain online bersama manusia maupun **offline bersama AI companion, AI player, dan NPC**. Kreator dapat membangun game, menulis C# Script, mempublikasikan pengalaman, dan menjual aset. Visual bergaya **stylized semi-realistis**, halus dan ekspresif, bukan kotak-kotak, tetapi tetap ringan.

Prinsip: Indonesia-first dan global-ready; multiplayer-first tetapi offline-capable; creator-friendly; aman bagi anak; progresi seru tanpa dark patterns/pay-to-win; konten komedi berupa parodi fiktif, bukan tuduhan kepada orang nyata.

## 2. Pilar Gameplay

1. **Jelajah:** dunia terbuka, area rahasia, legenda lokal, aktivitas kampung, kejadian dinamis.
2. **Main bareng:** co-op, PvP, party, matchmaking, AI pengganti pemain, bot dan NPC yang hidup.
3. **Kreasi:** Studio builder visual, scripting C#, template, marketplace, publishing.
4. **Humor Indonesia:** percakapan absurd, NPC reaktif, aktivitas keseharian, mini-game kocak.
5. **Progress:** skill mastery, kosmetik, quest bercabang, komunitas, tantangan harian/mingguan yang tidak memaksa login.

## 3. Teknologi

| Komponen | Pilihan | Catatan |
|---|---|---|
| Runtime | .NET 10 | Shared libraries dan server |
| Bahasa | C# | Engine, aplikasi, API, gameplay |
| Rendering/game runtime | raylib-cs | Abstraksi renderer sendiri untuk efek dan optimasi |
| Launcher/Studio | Avalonia UI | Desktop UI; viewport raylib perlu interop native |
| Scripting | Roslyn C# scripting/compilation | Hanya untuk kode tepercaya dalam editor; UGC perlu isolasi kuat |
| Physics | BepuPhysics2 | Collision, constraints, character physics |
| ECS | Custom archetype ECS | Profiling sebelum optimasi |
| Networking | LiteNetLib | UDP untuk simulasi; SignalR untuk layanan sosial |
| Backend | ASP.NET Core 10 | API, auth, discovery, commerce |
| Data | PostgreSQL + cache Redis-compatible | Data utama dan cache |
| Assets | S3-compatible object storage + CDN | Paket aset versi dan hash |
| Search | Meilisearch/OpenSearch | Katalog dan discovery |
| Telemetry | OpenTelemetry, Prometheus, Grafana | Monitoring |
| Offline data | SQLite | Savegame, cache aset, world state lokal |
| AI runtime | C# behavior trees/utility AI/GOAP | Deterministik dan ringan; LLM lokal opsional |

**Peringatan keamanan:** Roslyn tidak otomatis menjadi sandbox. Jangan mengeksekusi assembly kreator yang tidak tepercaya di proses game/server dengan izin penuh. Desain runtime UGC perlu interpreter/bytecode terbatas atau isolasi proses/OS, capability-based APIs, kuota CPU/memori, dan validasi server.

## 4. Mode Bermain

### 4.1 Online
- Public/private servers, party, friends, cross-server travel, matchmaking, leaderboards, chat, voice chat dengan batas usia dan moderasi.
- Dedicated server authoritative, client prediction, reconciliation, snapshot interpolation, interest management, delta compression.
- Player persistence, economy, achievements, creator marketplace dan event live.

### 4.2 Offline Solo + AI Players
- Semua game bawaan yang mendukung offline dapat dimainkan **tanpa internet**, termasuk saat pertama kali dijalankan jika paket game dan model AI sudah terpasang.
- Pemain dapat mengisi slot tim/lawan dengan **AI player** yang mengikuti aturan sama seperti pemain: bergerak, mencari loot, bertarung, balapan, membangun, berdagang, mengobrol melalui dialog lokal.
- **AI companions:** pilih role (tank, healer, scout, driver, builder, comic relief), kepribadian, kesulitan, gaya kerja sama, dan tingkat inisiatif.
- **NPC cerdas:** jadwal harian, kebutuhan, reputasi, relasi, ingatan terbatas, respons terhadap kejadian dan quest; navigasi pathfinding dan behavior trees/utility AI.
- **Offline matchmaking simulation:** bot menempati lobby dan mengisi tim secara otomatis; tidak berpura-pura sebagai pemain manusia.
- **Offline world simulation:** cuaca, ekonomi sederhana, jadwal pasar, event kampung, siklus siang/malam.
- **Local save:** SQLite + snapshot world state, autosave, slot save, backup, mod dan paket konten terpasang.
- **Sync saat online kembali:** hanya untuk data yang diizinkan, dengan resolusi konflik; uang premium, leaderboard kompetitif, dan item bernilai ekonomi tidak dapat dicetak dari save offline.
- **AI dialogue:** default dialog authored + template dan state machine (hemat RAM, tanpa GPU); model bahasa lokal opsional jika perangkat cukup kuat. Filter keamanan dan fallback selalu tersedia.
- Offline **tidak** mencakup chat manusia, pembayaran, discovery cloud, marketplace, atau pengalaman kreator yang tidak menyediakan paket offline.

### 4.3 LAN / Local Co-op (fase lanjutan)
- Host lokal dan join LAN, server discovery, AI bot mengisi slot kosong, tanpa akun cloud untuk sesi lokal sesuai kebijakan keamanan.

## 5. Game Engine dan Grafik

- Forward rendering stylized, mesh organik, skeletal animation, animation blending, facial expressions, material PBR sederhana, ambient/fog, sky, air, vegetasi, particles, bloom ringan, color grading, FXAA.
- LOD, frustum/occlusion culling bila layak, batching, instancing bila didukung, mipmaps, compressed textures, asynchronous asset loading, dynamic resolution, quality presets.
- Kontrol keyboard/mouse/gamepad/touch, third-person/first-person/custom camera, UI responsive.
- Target desain (perlu benchmark): low-end PC 30–60 FPS, mid-range 60 FPS, mobile 30–60 FPS tergantung perangkat dan kompleksitas dunia.
- Tidak mengasumsikan raylib-cs memiliki seluruh fitur renderer modern secara bawaan; implementasi shader, pipeline dan animasi lanjut adalah pekerjaan engine.

## 6. Akamsi Studio Builder

### Editor
- World/terrain editor, sculpt/paint, vegetation, road/river builder, prefab, transform gizmo, snap, hierarchy, inspector, undo/redo, import model, material, audio, scene.
- Character creator: tubuh/wajah, pakaian, aksesori, rig, animasi, ekspresi, emotes.
- UI builder: HUD, menu, inventory, quest, dialog, shop, responsive layouts.
- Quest/dialog editor, behavior-tree editor, visual scripting nodes, animation editor, timeline/cutscenes.
- C# editor: IntelliSense, syntax highlight, diagnostics, debugging di lingkungan tepercaya, hot reload dev, API docs, templates.
- Multiplayer test (beberapa klien simulasi), **offline bot test**, AI NPC inspector, navmesh preview, profiling.
- Project versioning, Team Create, role permissions, asset packages, publishing, thumbnail, content rating, monetization, analytics.

### Contoh API C# konseptual

```csharp
using Akamsi.Scripting;

public sealed class TukangParkirNpc : GameBehaviour
{
    public override void OnStart() => Npc.SetSchedule("parkir-pagi");

    public override void OnInteract(Player player)
    {
        Dialogue.Say("Mundur... terus... terus... yak, pas! Dua ribu, Bos!");
        Quest.TryAdvance(player, "ParkirPasar");
    }
}
```

API di atas adalah **desain Akamsi**, bukan API resmi raylib-cs. Semua aksi berdampak pada ekonomi atau multiplayer divalidasi server.

## 7. Karakter Indonesia: Komedi, Profesi, dan NPC

**Catatan IP:** Nama/perwajahan/seragam/merek dagang nyata perlu izin atau diganti parodi generik. Contoh **“Mbak Indomaret”** digunakan sebagai inspirasi arketipe; versi produksi sebaiknya **“Mbak Minimarket”** dengan merek fiktif, tanpa logo resmi.

| Karakter | Peran | Perilaku lucu / mekanik |
|---|---|---|
| Mbak Minimarket (inspirasi Mbak Indomaret) | Merchant/support | Sapaan superramah, promo misterius, quest stok barang, combo scan barang |
| Tukang Parkir Gaib | NPC/mini-boss | Tiba-tiba muncul saat kendaraan berhenti, puzzle parkir, duel peluit |
| Emak-Emak Jalanan | Racer/chaos NPC | Belok mendadak, tawar-menawar ekstrem, skill “Sen Kanan Belok Kiri” |
| Pejabat Partai Fiktif | NPC satir | Janji membangun jembatan, quest mengumpulkan spanduk; hasil dipengaruhi pilihan pemain |
| Pak RT | Quest giver | Misi kerja bakti, rapat warga, lomba 17-an |
| Bu RT | Community manager | Informasi gosip quest, festival makanan, reputasi tetangga |
| Abang Bakso | Merchant | Gerobak mobile, buff kenyang, mini-game racik bakso |
| Kang Seblak | Merchant | Tantangan level pedas, efek visual komedi |
| Tukang Cilok | Vendor | Mini-game lempar cilok dan racik saus |
| Abang Ojol | Companion/driver | Antar paket dengan rute absurd, navigasi dan delivery challenge |
| Sopir Angkot | Racer/NPC | Ngetem strategis, jalur pintas, penumpang acak |
| Satpam Kompleks | Guard | Pemeriksaan tamu, stealth lucu, patroli malam |
| Anak STM Fiktif | Fighter/quest NPC | Duel tongkat busa, lomba rakit mesin, solidaritas tim |
| Penjual Jamu | Healer | Ramuan buff, resep tradisional, quest bahan herbal |
| Pedagang Pasar | Economy NPC | Harga dinamis, tawar-menawar, stok musiman |
| Tukang Tambal Ban | Mechanic | Reparasi kendaraan, mini-game pompa ban |
| Penjaga Warung Kopi | Social hub | Turnamen gaple/catur, rumor dan petunjuk |
| Petugas Kebersihan | Community NPC | Event bersih kampung dan hadiah kosmetik |
| Konten Kreator Fiktif | Event NPC | Tantangan viral kocak, foto spot, lomba aksi |
| Dukun Gadungan | Comic NPC | Ramalan ngawur, quest memecahkan trik sulap |
| Nenek Sakti | Mentor | Jurus sandal terbang sebagai efek komedi fantasi |

**Humor:** situasional dan absurd, bukan penghinaan terhadap kelompok rentan atau individu nyata. Beri variasi karakter agar tidak seluruh profesi digambarkan negatif.

## 8. Mitologi, Hantu, dan Makhluk Nusantara

- Pocong, kuntilanak, genderuwo, tuyul, wewe gombel, sundel bolong, banaspati, kuyang, leak, buto ijo, siluman harimau, naga, garuda, barong, penjaga hutan dan gunung.
- Setiap makhluk memiliki AI behavior, kemampuan, kelemahan, animasi, suara, bioma dan quest lore yang berbeda.
- Representasi budaya dibuat dengan riset dan konsultasi lokal; pisahkan folklor, sejarah, dan fantasi fiktif. Sediakan content rating untuk horor.

## 9. Game Built-in

### 9.1 Legenda Nusantara — Open-world Action RPG
Wilayah terinspirasi Majapahit, Sriwijaya, Mataram, Pajajaran, Kutai, Bali, Minang, Aceh, Kalimantan, Sulawesi, Maluku, Papua. Pendekar keris, jawara silat, monster legenda, dungeon, boss, skill tree, mount, co-op. **Offline:** AI party 1–3 karakter, NPC kota, world events lokal.

### 9.2 Kampung Chaos — Social Sandbox / Life Simulator
Gang, warteg, pasar becek, pasar malam, empang, pos ronda, sawah, terminal angkot, bengkel. Panjat pinang, balap karung, memancing, kerja bakti, jualan, angkot, sepak bola kampung. **Offline:** AI warga punya jadwal, AI tetangga ikut lomba, AI pedagang tawar-menawar; karakter komedi seperti tukang parkir dan emak-emak jalanan.

### 9.3 Malam Jumat — Co-op Survival Horror
Rumah kosong, sekolah tua, hutan bambu, pabrik, rumah sakit lama. Investigasi, puzzle, stealth, ritual fiktif, procedural objectives, Fear Director, banyak ending. **Offline:** 3–5 AI investigator yang dapat mencari petunjuk, menyelamatkan rekan, dan panik secara wajar.

### 9.4 Angkot Racing Indonesia — Arcade Racing
Lintasan Jakarta, Bandung, Bogor, Yogyakarta, Surabaya, Medan, Makassar, Bali, IKN. Angkot, bajaj, becak, motor bebek, kendaraan fiktif. Drift, upgrade, time trial, tournament. **Offline:** AI racers dengan gaya sopir angkot, emak-emak, ojol dan tukang parkir sebagai marshal komedi.

### 9.5 Warung Tycoon — Business Simulation
Warteg, bakso, mie ayam, martabak, sate, nasi goreng, restoran Padang. Memasak, melayani, stok, harga, karyawan, ekspansi. **Offline:** AI pelanggan dan staf, simulasi pasar dan festival kuliner.

### 9.6 Pendekar Jalanan — Beat 'em Up
Jawara Betawi, pesilat Minang, Cimande, Tarung Derajat dan karakter orisinal. Combo, parry, dodge, boss, co-op, arena. **Offline:** AI rekan dan lawan adaptif.

### 9.7 Penjaga Rimba — Survival Crafting
Hutan Sumatra, Kalimantan, Sulawesi, Papua. Exploration, base building, crafting, satwa, conservation missions. **Offline:** AI scout/builder, satwa dan NPC penjaga hutan.

### 9.8 Kerajaan Langit — Fantasy Strategy
Pulau terapung, kerajaan fiktif terinspirasi arsitektur Nusantara, pasukan dan makhluk mitologis. City-building, resource management, diplomacy, tactical combat. **Offline:** AI kerajaan rival/sekutu dan NPC penasihat.

## 10. Sistem AI Pemain dan NPC

### Arsitektur AI
- **Perception:** vision cone, hearing, proximity, event bus.
- **Memory:** short-term facts, relationship/reputation, quest state; batas ukuran dan waktu hidup.
- **Decision:** utility scoring + behavior trees/GOAP; personality profiles.
- **Action:** pathfinding/navmesh, steering, combat, interaction, crafting, driving.
- **Dialogue:** authored branching dialogue, template + contextual state; LLM lokal opsional untuk percakapan bebas.
- **Director:** mengatur encounter, kepadatan NPC, kejadian lucu, kesulitan adaptif tanpa cheating tersembunyi.

### Preset bot
- Santai, Kompetitif, Penolong, Tukang Iseng, Penakut, Nekat, Hemat, Tukang Gosip.
- Kesulitan: Pemula, Normal, Jago, Legenda; bedakan pengambilan keputusan dan koordinasi, bukan hanya bonus damage.
- Bot diberi label **AI** di UI; dapat diperintah: Ikuti, Tunggu, Serang, Bantu, Cari Item, Bangun, Mundur.

### Budget performa
- AI sederhana berjalan dengan tick interval bertingkat menurut jarak/kepentingan.
- NPC jauh menggunakan simulasi abstrak, bukan pathfinding penuh.
- Batas jumlah NPC aktif per perangkat dan adaptive crowd density.
- LLM lokal opsional, bukan prasyarat bermain offline.

## 11. Platform Features: Cakupan Roblox

| Kategori | Fitur Akamsi |
|---|---|
| Akun | Registrasi, login, profil, autentikasi dua faktor, privasi, verifikasi sesuai kebutuhan |
| Avatar | Kustomisasi tubuh, wajah, rambut, pakaian, aksesori, animasi, emote, outfit |
| Discovery | Search, kategori, trending, rekomendasi, favorit, recently played, rating konten |
| Social | Friends, presence, party, communities, invitation, chat, block/report |
| Gameplay | Movement, camera, inventory, quests, skills, combat, crafting, economy, achievements |
| Multiplayer | Dedicated servers, matchmaking, private server, replication, cross-server travel |
| Offline | Local save, AI players, AI NPC, solo campaign, optional LAN, offline content packages |
| Studio | World editor, terrain, animation, UI builder, visual scripting, C# editor, testing |
| Engine | Rendering, physics, animation, audio, ECS, asset streaming, input, AI |
| Scripting | C# lifecycle, safe gameplay API, event system, modules, diagnostics |
| Data | Player saves, inventory, progress, leaderboards, cloud/local persistence |
| Economy | Koin Nusa, game passes, cosmetics, creator sales, subscription jika memenuhi syarat |
| Marketplace | Asset store, avatar items, templates, plugins, licensing, creator payout |
| Collaboration | Team Create, permissions, versioning, shared packages, project history |
| Analytics | DAU, retention, playtime, sessions, funnel, monetization, performance |
| LiveOps | Events, seasonal content, updates, experiments, notifications, publishing |
| Safety | Moderation, age rating, parental control, chat filtering, anti-cheat, audit logs |
| Cloud | Hosting, APIs, object storage, CDN, caching, monitoring, scaling |
| AI Creator | Assistant, script suggestions, material/asset assistance, automation (fase lanjut) |
| Accessibility | Remappable controls, subtitles, contrast, UI scaling, motion reduction |

**Penting:** Tabel adalah target cakupan produk bertahap, bukan klaim seluruh fitur sudah diimplementasikan.

## 12. Creator Economy dan Monetisasi

- **Koin Nusa** untuk kosmetik, aksesori, game passes, private server dan item yang diizinkan.
- Creator Store: mesh, animasi, suara, template, script package, plugin.
- Pembagian pendapatan transparan, audit transaksi, moderasi aset, payout kreator yang memenuhi syarat.
- Tidak ada pay-to-win agresif, gacha berbayar eksploitatif, atau monetisasi yang mendorong anak belanja impulsif.
- Save offline tidak bisa menghasilkan saldo premium yang dapat disinkronkan ke ekonomi online.

## 13. Security dan Moderasi

- Account security, 2FA, privacy, age rating, parental controls, screen-time controls, spending limits, chat filtering, report/block.
- Server authoritative untuk item, damage, currency, rewards dan leaderboard.
- UGC scripts menggunakan restricted capabilities, code scanning, isolation, quotas, timeouts, asset validation.
- Offline mod/scripting harus dipisahkan dari multiplayer kompetitif dan ekonomi online.
- Review kepatuhan hukum Indonesia terkait data pribadi, anak, transaksi dan penyelenggaraan sistem elektronik sebelum rilis.

## 14. Struktur .NET Solution

```text
Akamsi.sln
src/
  Akamsi.Core/
  Akamsi.ECS/
  Akamsi.Engine/
  Akamsi.Rendering.Raylib/
  Akamsi.Physics/
  Akamsi.Animation/
  Akamsi.Audio/
  Akamsi.Input/
  Akamsi.UI/
  Akamsi.Scripting.Abstractions/
  Akamsi.Scripting.Roslyn/
  Akamsi.Scripting.Sandbox/
  Akamsi.Networking/
  Akamsi.Assets/
  Akamsi.AI.Core/
  Akamsi.AI.Companions/
  Akamsi.AI.NPC/
  Akamsi.Offline/
  Akamsi.Player/
  Akamsi.Launcher.Avalonia/
  Akamsi.Studio.Avalonia/
  Akamsi.Studio.Editor/
  Akamsi.Studio.Build/
  Akamsi.Server/
  Akamsi.Platform.Api/
  Akamsi.Platform.Identity/
  Akamsi.Platform.Social/
  Akamsi.Platform.Economy/
  Akamsi.Platform.Marketplace/
  Akamsi.Platform.Discovery/
  Akamsi.Platform.Moderation/
  Akamsi.Platform.Analytics/
games/
  LegendaNusantara/
  KampungChaos/
  MalamJumat/
  AngkotRacing/
  WarungTycoon/
  PendekarJalanan/
  PenjagaRimba/
  KerajaanLangit/
templates/
  RPG/ Racing/ Horror/ Tycoon/ Fighting/ Platformer/ SocialWorld/
tests/
benchmarks/
tools/
deployment/
docs/
```

## 15. Roadmap

| Fase | Estimasi | Hasil |
|---|---|---|
| 1. Engine Foundation | 3–4 bulan | Rendering, ECS, physics, assets, basic animation |
| 2. Studio MVP | 3–4 bulan | World editor, C# scripting dev, local publishing |
| 3. Offline + AI | 3–5 bulan | SQLite saves, AI players, NPC schedules, 2 game vertical slices |
| 4. Multiplayer | 3–4 bulan | Dedicated server, replication, matchmaking |
| 5. Platform Backend | 3–4 bulan | Accounts, discovery, persistence, social |
| 6. Creator Ecosystem | 4–6 bulan | Marketplace, monetization, analytics |
| 7. Games & Cross-platform | Paralel 6–12+ bulan | Game bawaan, mobile hosts, optimization |
| 8. Safety & Launch | 3–6 bulan | Moderation, security review, load test, beta |

Fase dapat paralel; keseluruhan cakupan merupakan proyek multi-tahun. **MVP disarankan:** Windows Player, desktop Studio, stylized renderer, local world builder, safe scripting prototype, offline AI bots/NPC, Kampung Chaos dan Malam Jumat, lalu dedicated multiplayer dan discovery.

## 16. Risiko dan Mitigasi

| Risiko | Mitigasi |
|---|---|
| raylib-cs bukan engine UGC lengkap | Bangun layer engine, renderer, animation, editor dan asset pipeline |
| Roslyn bukan sandbox | Restricted runtime + isolasi proses/OS + capability API |
| Avalonia + raylib interop berbeda tiap OS | Abstraksi viewport, uji native child window dan fallback separate window |
| Mobile .NET/raylib berbeda desktop | Host Android/iOS spesifik, audit AOT/native libraries |
| AI offline berat | Behavior trees default, LLM opsional, AI LOD |
| Offline save disalahgunakan | Pisahkan ekonomi offline dan online; validasi server |
| Dunia terlalu berat | LOD, instancing, dynamic quality, content budgets |
| Konten satir menyangkut merek/orang nyata | Karakter fiktif, izin IP bila perlu, moderasi |
| UGC berbahaya | Moderasi aset, script restrictions, laporan dan rating |

## 17. Kesimpulan

**Akamsi** adalah platform game dan creator ecosystem dengan identitas Indonesia, grafik stylized non-blocky, engine .NET 10 + raylib-cs, Studio Avalonia, scripting C#, multiplayer online dan **offline ditemani AI player/NPC**. Karakter lucu sehari-hari seperti Mbak Minimarket, tukang parkir, pejabat partai fiktif, dan emak-emak jalanan menjadi daya tarik, sementara creator tools dan layanan platform memungkinkan ekspansi konten jangka panjang.

**Langkah engineering berikutnya:** spesifikasi format scene/prefab, kontrak scripting aman, protokol replication, API AI, asset budgets, dan dua vertical slice game offline yang dapat dimainkan.
