<p align="center"><img src="assets/branding/akamsi.png" width="128" alt="Akamsi"></p>

<h1 align="center">Akamsi · Anak Kampung Sini</h1>

<p align="center">
<b>Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios</b><br>
Game Designer: <b>Raihanna Feyza Jasmine</b>
</p>

<p align="center"><a href="#english">English</a> · <a href="#bahasa-indonesia">Bahasa Indonesia</a></p>

![Akamsi launcher](docs/screenshots/01-launcher.png)

---

## English

Akamsi is a 3D game-creation platform full of Indonesian characters, humor, culture, legends and myths. Play nine built-in games **offline with AI friends**, AI players (always labeled "AI") and NPCs, or online on a dedicated server. Build your own worlds in **Akamsi Studio**, with safe C# scripting and **Build with Prompt** (multi-model LLM with image and document attachments), then publish them for moderation and discovery.

Built with **.NET 10 / C#** on raylib, with small **Rust** kernels where profiling justified them (and C# fallbacks that match them bit for bit).

### Download and install

| Platform | Package | How to install |
|---|---|---|
| Windows 10/11 x64 | `Akamsi-0.1.0-win-x64-setup.exe` | Run the setup. It installs per user by default (no admin), with Start Menu entries for Akamsi and Akamsi Studio. |
| Windows (portable) | `Akamsi-0.1.0-win-x64-portable.zip` | Unzip and run `Akamsi.exe`, or run `install.ps1` for Start Menu shortcuts. |
| Linux x64 | `Akamsi-0.1.0-linux-x64.tar.gz` (and an AppImage when built on Linux) | `tar xzf Akamsi-0.1.0-linux-x64.tar.gz && Akamsi/install.sh`, then run `akamsi`. |
| macOS (Apple silicon / Intel) | `Akamsi-0.1.0-osx-arm64.dmg` / `osx-x64.dmg` (tar.gz when built off a Mac) | Drag **Akamsi.app** to Applications. The build is ad-hoc signed: the first time, right-click the app and choose **Open**. |

Build the installers yourself with `deployment/build-installers.sh` (see [docs/en/installers.md](docs/en/installers.md)). Requirements: a 64-bit OS, an OpenGL 3.3 GPU and 4 GB RAM.

### The nine built-in games

| | Game | Genre | What you do |
|---|---|---|---|
| KC | **Kampung Chaos** | Open-world comedy | Kerja bakti, deliver bakso, a ghost parking attendant, football, chaos events, an AI trash race |
| MJ | **Malam Jumat** | Light horror | Find clues with a flashlight, outwit a pocong and a kuntilanak, keep your fear meter down |
| HU | **Manasik Haji & Umrah** | Educational simulation | Rehearse umrah and hajj at the real sites, rebuilt from map data ([guide](docs/en/manasik.md)) |
| LN | **Legenda Nusantara** | Action RPG | Restore the heirloom keris, calm forest spirits, face Buto Ijo at the old temple |
| AR | **Angkot Racing** | Arcade racing | Three laps of the kampung loop against AI drivers, picking up passengers at the halte |
| WT | **Warung Tycoon** | Business sim | Cook bakso, es teh and gorengan, serve before patience runs out, upgrade between days |
| PJ | **Pendekar Jalanan** | Beat 'em up | Silat against the silly "Geng Sandal Jepit" and Bang Jago. Foes sit down dizzy; nobody gets hurt |
| PR | **Penjaga Rimba** | Survival crafting | Gather fallen wood, build a shelter, put out wildfires, keep the forest healthy for 3 days |
| KL | **Kerajaan Langit** | Fantasy strategy | Build on three islands, balance padi, wood and stone, survive wind storms, raise the Wind Gate |

| | | |
|---|---|---|
| ![Legenda Nusantara](docs/screenshots/g-legenda-nusantara.png) | ![Angkot Racing](docs/screenshots/g-angkot-racing.png) | ![Warung Tycoon](docs/screenshots/g-warung-tycoon.png) |
| ![Pendekar Jalanan](docs/screenshots/g-pendekar-jalanan.png) | ![Penjaga Rimba](docs/screenshots/g-penjaga-rimba.png) | ![Kerajaan Langit](docs/screenshots/g-kerajaan-langit.png) |
| ![Kampung Chaos](docs/screenshots/04-kampung-chaos.png) | ![Malam Jumat](docs/screenshots/08-malam-jumat.png) | ![Manasik: tawaf](docs/screenshots/m04-tawaf.png) |

More in [docs/en/games.md](docs/en/games.md).

### Launcher

The launcher uses a "terminal kampung" look: full-bleed key art with Ken Burns drift and mouse parallax, per-game accent colors and particles, a rolling destination blind for the title, route stops that reveal in sequence, and an "angkot lewat" wipe between screens. Reduce Motion in Settings turns the motion off.

| | |
|---|---|
| ![Transition](docs/screenshots/01b-transition.png) | ![Discover](docs/screenshots/02-discover.png) |
| ![AI team](docs/screenshots/03-ai-team-setup.png) | ![Pause](docs/screenshots/07-pause.png) |

### Akamsi Studio

World builder, inspector, sandboxed C# scripts with live diagnostics, playtest (F5), **Build with Prompt** and **Publish**. See [docs/en/studio.md](docs/en/studio.md).

| | |
|---|---|
| ![Build with Prompt](docs/screenshots/12-studio-build-with-prompt.png) | ![Publish](docs/screenshots/13b-studio-publish.png) |

### Controls

`WASD` move · `Shift` run · `Space` jump · `E` talk / use / pick up · left click: action (strike, throw) · `Q` secondary action · right-drag: orbit camera · wheel: zoom · `F` first person · `1`–`5` AI team commands (follow, wait, help, search, retreat) · `Z X C V` emotes · `F5` / `F9` quick save / load · `Esc` pause.

### Build from source

```sh
dotnet build Akamsi.sln                                   # .NET SDK 10.0.4xx; Rust (cargo) optional
dotnet run --project src/Akamsi.Player                    # the launcher
dotnet run --project src/Akamsi.Studio                    # the creator tool
dotnet run --project src/Akamsi.Server -- --game kampung-chaos --port 27015
dotnet run --project src/Akamsi.Platform.Api              # platform API (accounts, publishing, moderation)
```

Tests: `dotnet test tests/Akamsi.Tests` (25 tests), plus in-game checks: `--smoke-test` (all 9 games), `--games-test` (the six newest games played through), `--manasik-test` (the whole umrah and hajj). Details in [docs/en/testing.md](docs/en/testing.md).

### Documentation

[Getting started](docs/en/getting-started.md) · [Games](docs/en/games.md) · [Manasik](docs/en/manasik.md) · [Studio](docs/en/studio.md) · [Architecture](docs/en/architecture.md) · [Multiplayer and platform](docs/en/platform.md) · [Installers](docs/en/installers.md) · [Testing](docs/en/testing.md) · [Media kit](docs/marketing/en/README.md) · [Roadmap](PLAN.md) · [Progress](Progress.md)

### Principles

Child-safe by default. Humor is situational and never targets vulnerable groups or real people. Real brands and people become fictional parodies. No pay-to-win and no paid gacha. Items, currency, rewards and leaderboards are server-authoritative, and offline saves never mint them. AI players are always labeled "AI". LLM features are optional, and the games run fully offline.

---

## Bahasa Indonesia

Akamsi adalah platform pembuatan game 3D yang penuh karakter, humor, budaya, legenda, dan mitologi Indonesia. Mainkan sembilan game bawaan **secara offline bersama teman AI**, pemain AI (selalu berlabel "AI"), dan NPC, atau online di server khusus. Bangun dunia sendiri di **Akamsi Studio** dengan skrip C# yang aman dan **Bangun dengan Prompt** (LLM multi-model dengan lampiran gambar dan dokumen), lalu terbitkan untuk dimoderasi dan dijelajahi pemain lain.

Dibangun dengan **.NET 10 / C#** di atas raylib, dengan kernel **Rust** kecil di bagian yang terbukti perlu lewat profiling (dan cadangan C# yang hasilnya identik).

### Unduh dan pasang

| Platform | Paket | Cara memasang |
|---|---|---|
| Windows 10/11 x64 | `Akamsi-0.1.0-win-x64-setup.exe` | Jalankan setup. Secara bawaan terpasang per pengguna (tanpa admin), lengkap dengan menu Start untuk Akamsi dan Akamsi Studio. |
| Windows (portable) | `Akamsi-0.1.0-win-x64-portable.zip` | Ekstrak lalu jalankan `Akamsi.exe`, atau jalankan `install.ps1` untuk membuat pintasan Start Menu. |
| Linux x64 | `Akamsi-0.1.0-linux-x64.tar.gz` (dan AppImage bila dibangun di Linux) | `tar xzf Akamsi-0.1.0-linux-x64.tar.gz && Akamsi/install.sh`, lalu jalankan `akamsi`. |
| macOS (Apple silicon / Intel) | `Akamsi-0.1.0-osx-arm64.dmg` / `osx-x64.dmg` (tar.gz bila dibangun di luar Mac) | Seret **Akamsi.app** ke Applications. Build ini ditandatangani ad-hoc: pertama kali, klik kanan aplikasi lalu pilih **Open**. |

Bangun installer sendiri dengan `deployment/build-installers.sh` (lihat [docs/id/installers.md](docs/id/installers.md)). Kebutuhan: OS 64-bit, GPU OpenGL 3.3, dan RAM 4 GB.

### Sembilan game bawaan

| | Game | Genre | Yang kamu lakukan |
|---|---|---|---|
| KC | **Kampung Chaos** | Komedi dunia terbuka | Kerja bakti, antar bakso, tukang parkir gaib, sepak bola, kejadian kacau, lomba pungut sampah melawan AI |
| MJ | **Malam Jumat** | Horor ringan | Cari petunjuk dengan senter, akali pocong dan kuntilanak, jaga meteran takut |
| HU | **Manasik Haji & Umrah** | Simulasi edukasi | Berlatih umrah dan haji di lokasi asli yang dibangun dari data peta ([panduan](docs/id/manasik.md)) |
| LN | **Legenda Nusantara** | Aksi RPG | Pulihkan keris pusaka, tenangkan lelembut hutan, hadapi Buto Ijo di candi tua |
| AR | **Angkot Racing** | Balap arcade | Tiga putaran keliling kampung melawan sopir AI sambil mengangkut penumpang di halte |
| WT | **Warung Tycoon** | Simulasi bisnis | Masak bakso, es teh, dan gorengan, sajikan sebelum pembeli bosan, upgrade di antara hari |
| PJ | **Pendekar Jalanan** | Beat 'em up | Silat melawan "Geng Sandal Jepit" dan Bang Jago yang konyol. Lawan terduduk pusing, tidak ada yang terluka |
| PR | **Penjaga Rimba** | Survival crafting | Kumpulkan kayu tumbang, bangun pondok, padamkan api liar, jaga hutan tetap sehat selama 3 hari |
| KL | **Kerajaan Langit** | Strategi fantasi | Bangun di tiga pulau, seimbangkan padi, kayu, dan batu, tahan badai angin, dirikan Gerbang Angin |

Penjelasan lengkap ada di [docs/id/games.md](docs/id/games.md).

### Peluncur

Peluncur bergaya "terminal kampung": key art layar penuh dengan gerak Ken Burns dan parallax mouse, warna aksen dan partikel per game, papan trayek bergulir untuk judul, halte rute yang muncul berurutan, dan transisi "angkot lewat" antar layar. Opsi Kurangi Gerak di Pengaturan mematikan semua animasi.

### Akamsi Studio

Pembangun dunia, inspektur, skrip C# dalam sandbox dengan diagnostik langsung, coba main (F5), **Bangun dengan Prompt**, dan **Terbit**. Lihat [docs/id/studio.md](docs/id/studio.md).

### Kontrol

`WASD` jalan · `Shift` lari · `Spasi` lompat · `E` bicara / pakai / ambil · klik kiri: aksi (pukul, lempar) · `Q` aksi kedua · seret klik kanan: putar kamera · roda mouse: zoom · `F` orang pertama · `1`–`5` perintah tim AI (ikuti, tunggu, bantu, cari, mundur) · `Z X C V` emote · `F5` / `F9` simpan / muat cepat · `Esc` jeda.

### Membangun dari kode sumber

```sh
dotnet build Akamsi.sln                                   # .NET SDK 10.0.4xx; Rust (cargo) opsional
dotnet run --project src/Akamsi.Player                    # peluncur
dotnet run --project src/Akamsi.Studio                    # alat kreator
dotnet run --project src/Akamsi.Server -- --game kampung-chaos --port 27015
dotnet run --project src/Akamsi.Platform.Api              # API platform (akun, publikasi, moderasi)
```

Tes: `dotnet test tests/Akamsi.Tests` (25 tes), ditambah pemeriksaan di dalam game: `--smoke-test` (9 game), `--games-test` (enam game terbaru dimainkan sampai selesai), `--manasik-test` (umrah dan haji lengkap). Rinciannya di [docs/id/testing.md](docs/id/testing.md).

### Dokumentasi

[Mulai](docs/id/getting-started.md) · [Game](docs/id/games.md) · [Manasik](docs/id/manasik.md) · [Studio](docs/id/studio.md) · [Arsitektur](docs/id/architecture.md) · [Multiplayer dan platform](docs/id/platform.md) · [Installer](docs/id/installers.md) · [Pengujian](docs/id/testing.md) · [Media kit](docs/marketing/id/README.md) · [Rencana](PLAN.md) · [Kemajuan](Progress.md)

### Prinsip

Ramah anak secara bawaan. Humor bersifat situasional dan tidak pernah menyasar kelompok rentan atau orang sungguhan. Merek dan tokoh nyata menjadi parodi fiktif. Tanpa pay-to-win dan tanpa gacha berbayar. Barang, mata uang, hadiah, dan papan peringkat diatur server, dan simpanan offline tidak pernah mencetaknya. Pemain AI selalu berlabel "AI". Fitur LLM bersifat opsional, dan semua game bisa dimainkan sepenuhnya offline.

---

<p align="center">
<b>Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios</b> · Game Designer: <b>Raihanna Feyza Jasmine</b><br>
MIT License · map data © OpenStreetMap contributors (ODbL) · see <a href="deployment/common/CREDITS.txt">CREDITS</a>
</p>
