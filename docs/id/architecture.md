# Arsitektur

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

Akamsi adalah solusi .NET 10 (`Akamsi.sln`). Dokumen desainnya ada di [`solution-design.md`](../../solution-design.md).

## Lapisan

```
Aplikasi    Akamsi.Player   Akamsi.Studio   Akamsi.Server   Akamsi.Platform.Api
               │               │               │                 │
Klien       Akamsi.Client (GameView: input, kamera, HUD, dialog, sinkron online, audio, PlatformClient)
               │
Game        Akamsi.Games (9 mode + GameKit + GameCatalog)
               │
Gameplay    Akamsi.Gameplay (GameSession, quest, dialog, inventaris, host skrip, simpanan)
               │
Sistem      Akamsi.AI  Akamsi.AI.Llm  Akamsi.Scripting(+Abstractions)  Akamsi.Networking  Akamsi.Offline  Akamsi.Geo
               │
Engine      Akamsi.Engine (format scene/prefab, medan, tabrakan, motor karakter, kamera)  Akamsi.Physics
               │
Inti        Akamsi.ECS  Akamsi.Core  Akamsi.Native (kernel Rust + cadangan C#)
Render      Akamsi.Rendering.Raylib  Akamsi.UI   (hanya dipakai aplikasi klien)
```

| Proyek | Peran |
|---|---|
| Akamsi.Core | info produk dan kredit, lokalisasi EN/ID, log, matematika, path |
| Akamsi.ECS | ECS archetype: penyimpanan kolom, query tanpa alokasi, command buffer |
| Akamsi.Native | kernel Rust `akamsi_native` dengan cadangan C# yang hasilnya identik |
| Akamsi.Engine | format scene/prefab (`.akscene`), medan, tabrakan (kotak, lingkaran, poligon berlubang), motor karakter, kamera |
| Akamsi.Physics | BepuPhysics v2: medan, rintangan, properti dinamis |
| Akamsi.Rendering.Raylib | shader PBR-lite bergaya, langit, instancing, mesh `.akmesh` dari Blender, rig karakter prosedural, post-FX |
| Akamsi.UI | UI immediate-mode, tema, helper gerak `Fx` dan partikel, editor kode, kredit |
| Akamsi.AI | behavior tree, utility AI, NavGrid, teman AI, pemain AI, jadwal NPC, tingkat tick |
| Akamsi.AI.Llm | lapisan LLM opsional (Anthropic SDK, endpoint kompatibel OpenAI, Ollama) |
| Akamsi.Scripting | compiler Roslyn, penganalisis daftar izin, kuota, load context yang bisa dibuang |
| Akamsi.Gameplay | `GameSession` dan kontrak `IGameMode` |
| Akamsi.Networking | protokol UDP LiteNetLib, loop server otoritatif, prediksi dan interpolasi |
| Akamsi.Offline | slot simpanan SQLite, pengaturan, kebijakan sinkron offline ke online |
| Akamsi.Geo | data geo OSM/SRTM, layanan Google Maps saat berjalan, cuaca, jadwal salat |
| Akamsi.Client | klien bersama (GameView, mesin audio, klien platform) |
| Akamsi.Games | game bawaan |
| Akamsi.Server | server khusus tanpa layar |
| Akamsi.Platform.Api | akun, publikasi, moderasi, penemuan, toko, papan peringkat, sinkron, hub sosial |

## Satu frame
`PlayerApp.Frame` → input → `GameSession.Update(dt, input)` (lingkungan, tingkat AI, motor, tabrakan, fisika, update mode, skrip dengan kuota, quest) → `WorldRenderer` (bayangan, langit, dunia ter-instance, karakter, post-FX) → HUD dan UI → toast dan transisi.

## Mode game
Sebuah game adalah `IGameMode`: `CreateScene` (`SceneDocument` yang juga bisa dibuka Studio), `Register` (barang, karakter, quest), `Start`, `Update`, dan hook opsional: `OnInteract`, `OnChoice`, `OnCollected`, `GetMeters`, `GetPanels`, `Status`, `Map`, `NearestThreat` (persepsi AI), `TryCustomGoal` (mengarahkan teman AI), serta `Save`/`Load`.

## Aturan lintas sistem
- Kode kreator yang tidak tepercaya tidak pernah berjalan dengan izin penuh: penganalisis daftar izin, API kapabilitas, dan kuota langkah/waktu, lalu diperiksa ulang oleh platform.
- Barang, damage, mata uang, hadiah, dan papan peringkat diatur server. Simpanan offline tidak pernah mencetak mata uang premium, hasil peringkat, atau barang bernilai (`SyncPolicy`).
- Pemain AI selalu berlabel "AI". Biaya AI menyesuaikan jarak (tick bertingkat, simulasi abstrak untuk yang jauh).
- Rahasia (kunci LLM, kunci Google) dibaca saat berjalan dari variabel lingkungan atau file kunci dan hanya disimpan di memori.

## Performa
Ukur dulu. Hasil pengukuran (BenchmarkDotNet, job singkat): integrasi ECS 26,8 µs untuk 10 ribu entitas dan 237,8 µs untuk 100 ribu tanpa alokasi; tabrakan kerumunan 200 agen terhadap 2.000 poligon dalam 334 µs; perhitungan jadwal salat 1,27 µs. Kernel Rust hanya dipakai bila lebih cepat dari C#.
