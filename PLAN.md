# Akamsi: Development Plan / Rencana Pengembangan

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

The detailed design is in [`solution-design.md`](solution-design.md). This file is the roadmap; [`Progress.md`](Progress.md) tracks what is done.
Desain lengkap ada di [`solution-design.md`](solution-design.md). File ini adalah peta jalan; [`Progress.md`](Progress.md) mencatat yang sudah selesai.

## Milestones / Tahapan

| # | Milestone (EN) | Tahapan (ID) | Status |
|---|---|---|---|
| M0 | Engine core: ECS, math, native Rust kernels with managed fallback, localization, logging | Inti engine: ECS, matematika, kernel Rust native dengan cadangan managed, lokalisasi, log | Done / Selesai |
| M1 | Stylized renderer on raylib: shaders, instancing, procedural characters, sky, post-processing | Renderer bergaya di raylib: shader, instancing, karakter prosedural, langit, post-processing | Done / Selesai |
| M2 | Gameplay framework: sessions, quests, dialogue, inventory, saves, game modes | Kerangka gameplay: sesi, quest, dialog, inventaris, simpanan, mode game | Done / Selesai |
| M3 | Offline AI: behavior trees, utility AI, NavGrid, companions, AI players (always labeled "AI"), NPC schedules, optional LLM dialogue | AI offline: behavior tree, utility AI, NavGrid, teman AI, pemain AI (selalu berlabel "AI"), jadwal NPC, dialog LLM opsional | Done / Selesai |
| M4 | Safe scripting: Roslyn + sandbox analyzer, capability APIs, step/time quotas | Skrip aman: Roslyn + penganalisis sandbox, API berbasis kapabilitas, kuota langkah/waktu | Done / Selesai |
| M5 | Vertical slices: **Kampung Chaos** and **Malam Jumat** | Vertical slice: **Kampung Chaos** dan **Malam Jumat** | Done / Selesai |
| M6 | Player app (launcher, setup, play, pause, settings, credits) | Aplikasi Player (peluncur, atur tim, main, jeda, pengaturan, kredit) | Done / Selesai |
| M7 | Studio: world builder, inspector, scripts, playtest, **Build with Prompt** (multi-model LLM, image/document attachments) | Studio: pembangun dunia, inspektur, skrip, coba main, **Bangun dengan Prompt** (LLM multi-model, lampiran gambar/dokumen) | Done / Selesai |
| M5b | **Manasik** hajj and umrah simulation from real geo data (OSM, SRTM, Google Maps live) | Simulasi haji dan umrah **Manasik** dari data geo asli (OSM, SRTM, Google Maps langsung) | Done / Selesai |
| M8 | Audio: raylib audio layer, ambience, procedural NPC "blabber" voices (optional ElevenLabs clips later) | Audio: lapisan audio raylib, suasana, suara NPC "blabber" prosedural (klip ElevenLabs opsional nanti) | Done / Selesai |
| M9 | Dedicated server (LiteNetLib, server-authoritative), `AkamsiServer` | Server khusus (LiteNetLib, server-authoritative), `AkamsiServer` | Done / Selesai |
| M10 | Platform API: accounts, experiences, marketplace, social hub (ASP.NET Core 10, SignalR) | API Platform: akun, pengalaman, marketplace, hub sosial (ASP.NET Core 10, SignalR) | Done / Selesai |
| M11 | Tests and benchmarks (xUnit, BenchmarkDotNet) | Tes dan benchmark (xUnit, BenchmarkDotNet) | Done / Selesai |
| M12 | Bilingual docs with screenshots (README, docs/en, docs/id) | Dokumentasi dwibahasa dengan tangkapan layar (README, docs/en, docs/id) | Done / Selesai |
| M13 | Remaining six built-in games: Legenda Nusantara, Angkot Racing, Warung Tycoon, Pendekar Jalanan, Penjaga Rimba, Kerajaan Langit | Enam game bawaan lainnya: Legenda Nusantara, Angkot Racing, Warung Tycoon, Pendekar Jalanan, Penjaga Rimba, Kerajaan Langit | Done / Selesai |
| M14 | Discovery, publishing, moderation pipeline (Studio Publish tab, Player Discover online, moderator API) | Penemuan, publikasi, alur moderasi (tab Terbit di Studio, Jelajahi online di Player, API moderator) | Done / Selesai |
| M15 | AAA launcher and pause menu redesign (key art, motion, transitions, micro-interactions) | Desain ulang peluncur dan menu jeda bergaya AAA (key art, gerak, transisi, interaksi mikro) | Done / Selesai |
| M16 | Installers: Windows setup + portable zip, Linux tar.gz/AppImage, macOS .app/.dmg, Docker images | Installer: setup Windows + zip portable, Linux tar.gz/AppImage, macOS .app/.dmg, image Docker | Done / Selesai |
| M17 | Next: moderator web console, PostgreSQL + Redis deployment, code signing and notarization, Linux/macOS hardware QA, more prefabs (fairground) and recorded voices | Berikutnya: konsol web moderator, deployment PostgreSQL + Redis, tanda tangan kode dan notarisasi, QA di perangkat Linux/macOS, prefab tambahan (pasar malam), dan rekaman suara | Planned / Direncanakan |

## Principles / Prinsip

- Server-authoritative economy; offline saves never mint premium currency or ranked results. / Ekonomi server-authoritative; simpanan offline tidak pernah mencetak mata uang premium atau hasil peringkat.
- AI players are always labeled "AI". / Pemain AI selalu berlabel "AI".
- Child-safe, fictional parodies only, no pay-to-win. / Ramah anak, hanya parodi fiktif, tanpa pay-to-win.
- Profile before optimizing; Rust only where measured. / Ukur dulu sebelum optimasi; Rust hanya bila terbukti perlu.
