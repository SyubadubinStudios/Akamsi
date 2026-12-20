# Akamsi: Progress / Kemajuan

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

Last updated / Terakhir diperbarui: 2026-12-20

## Done / Selesai

### Engine & runtime
- `Akamsi.Core`, `Akamsi.ECS` (archetype ECS), `Akamsi.Native` (Rust `akamsi_native` + managed fallback), `Akamsi.Engine` (scene format `.akscene`, prefab catalog, terrain, collision, character motor, camera rig with **camera collision**), `Akamsi.Physics`.
- `Akamsi.Rendering.Raylib`: stylized semi-realistic GGX PBR-lite shaders (`stylized.fs` with multi-scale organic terrain/surface micro-grain, sky Fresnel reflections, directional sun-scattered aerial fog, warm hemisphere bounce; `char_textured.vs`/`.fs` for full-textured PBR Rodin 3D characters), procedural GPU atmospheric sky shader (`sky.fs`: Rayleigh + Mie scattering, living sun disc & corona, curved-dome volumetric-style 3D self-shadowed cumulus + wispy cirrus clouds, cratered textured moon, twinkling colored stars & desert Milky Way), living water & celestial cloud-sea shader (`water.fs`: dual-layer animated wave ripples, Fresnel reflections, sun sparkles & rolling sunlit cloud ocean for Kerajaan Langit), ambient world life (fireflies, sunlit pollen/butterflies, wind-crystal wisps & soaring birds), biome-rich slope/shoreline terrain (`nusantara`, `rimba`, `langit` floating sky islands, `pasar` konblok plazas, racing curbs & carved rivers), compact binary Blender mesh loader (`AkMeshLoader`, `.akmesh`), GPU instancing (foliage-only wind sway), **88/91 Blender-crafted prefab meshes** (100% of playable world prefabs across all 9 built-in games) + **19 full-textured skeletally animated Rodin 3D GLB character archetypes** (covering every player, Pendekar, companion, Pak RT/Juragan, Bu RT Kebaya, Abang Bakso, Hansip, Forest Ranger Kak Rani, Bocah Kampung, Empu/Mbah Karto/Patih Blangkon, Buto Ijo, Lelembut Hutan, Pocong, Mbak Kunti, Bang Jago, Jamaah Ihram, Jamaah Muslimah & Petugas PPIH; auto-rigged in Blender 5.2 with 12-bone/4-bone armatures and 5 baked animations `Idle`/`Walk`/`Run`/`Cheer`/`Pray`, ~6.46 MB total) + 50 modular Blender character rig fallback/accessory parts, upgraded Hejaz facade `GeoMeshes`, rain, flashlight, post-FX.
- `Akamsi.Client/Audio`: 100% offline procedural & 3D spatial soundscape engine (`SoundSynth`, `AudioEngine`, `SessionAudio`, `AudioEvents`) with 45 parallel-synthesized PCM clips (15 click-free dual-voice ambient/world loops + 30 polyphonic SFX banks, optional `assets/audio/*.wav|.ogg` overrides), covering Masjidil Haram reverberant pilgrim crowd, Miqat Madinah palm breeze & doves, Arafah desert wind, Muzdalifah starry night, Mina Jamarat hall, spatialized misting fans/buses/ablution water/Zamzam/tents/torches/bakso clink, respectful Hijaz-maqam Adhan & Talbiyah/Doa resonance, pebble throw/stone impact, Tahallul, surface-aware footsteps (marble/sand/asphalt/grass), procedural NPC speech blabber, and persistent Master Volume slider in Settings.
- `tools/blender/`: reproducible Blender MCP & CLI Python generators (`akamsi_blender_lib.py`, `build_buildings.py`, `build_props_and_nature.py`, `build_characters.py`, `build_manasik_landmarks.py`, `build_manasik_props.py`, `build_manasik_characters.py`, `build_six_games_landmarks.py`, `build_six_games_props.py`, `build_six_games_characters.py`, `build_six_games_environment.py`, `process_rodin_character.py`) + master `.blend` libraries in `assets/models/`.
- `Akamsi.UI`: immediate-mode UI on raylib (route-board cards, blirik rim), code editor with C# highlighting and diagnostics, scrolling credits.

### AI
- Behavior trees, utility AI, NavGrid pathfinding, companions with commands (follow/wait/help/search/retreat), AI players (always labeled **AI**), NPC schedules, tiered tick rates.
- `Akamsi.AI.Llm`: Claude (Opus 5.5 default, Sonnet 5.5, Haiku 5.5, Fable 5.2), DeepSeek, Azure OpenAI, Ollama (local). Optional; the game never requires it.
  - Keys from env vars / developer key file are **memory-only** (never written to `llm.json`); Anthropic workspace id supported; Azure only counts as ready with an endpoint.

### Games
- **Kampung Chaos** (open-world comedy): kerja bakti, antar bakso, parkir gaib, football, chaos events, AI trash race.
- **Malam Jumat** (light horror): clues, pocong + kuntilanak, fear meter, flashlight, ending.
- **Manasik** (hajj and umrah rehearsal, see `docs/en/manasik.md` and `docs/id/manasik.md`): umrah (8 steps) and hajj tamattu' (15 steps) across Miqat Bir Ali, Masjidil Haram, Arafah, Muzdalifah and Mina.
  - `Akamsi.Geo` + `tools/Akamsi.GeoImport`: OSM (Overpass mirrors) + SRTM (OpenTopoData) baked to `assets/geo/*.geo.json` (ODbL, `assets/geo/ATTRIBUTION.md`).
  - Runtime-only Google Places, Elevation, Static Maps and Weather. The key is loaded from env or a key file and kept in memory only. Fallbacks: Open-Meteo, MapTiler, climate normals.
  - Umm al-Qura prayer times with crowd adzan pauses; heat/hydration/stamina model; tawaf counted from the Hajar Aswad line (Hijr and wrong direction rejected); sa'i trips with mil akhdar; jamrah throws in order.
  - Engine additions: polygon collision with holes, geo terrain areas with 30m smooth feathered elevation blending (eliminating SRTM spikes around flattened footprints), offline vector HUD mini map (shaded OSM areas, roads & building footprints, zero Google API key needed at runtime) and info panels, `GameSession.TravelTo` for station changes, Ihram/Idhtiba/Muslimah/PPIH character rig support, pray and istilam emotes, full Blender-sculpted Manasik prefab & landmark suite.
  - Manasik / Manasik: umrah dan haji tamattu' dengan lokasi, cuaca, dan fasilitas nyata; selalu menampilkan pengingat untuk mengikuti bimbingan resmi Kemenag/KBIHU.

- **Legenda Nusantara** (action RPG): Empu Sora's quest (`Blangkon` + Keris), 3 glowing `pecahan_pusaka` shards guarded by sculpted `Lelembut Hutan`, towering `Buto Ijo` calmed before carved volcanic `candi_tua` & `lentera_candi` on a `nusantara` forest/coastal biome with `dermaga_kayu` at Pantai Selatan.
- **Angkot Racing** (arcade racing): 9-checkpoint `race_road` circuit with red/white curbs & lane dashes, `gerbang_balap` start gantry, 3 `halte_angkot` shelters, `pembatas_balap` tire barriers, livery-tinted `angkot_balap` racers with spoilers, terraced `sawah` & `bunga_kampung`.
- **Warung Tycoon** (business sim): cozy `konblok` courtyard plaza with bamboo fence, `bunga_kampung`, overhead `lampu_pasar_malam`, `wajan_gorengan` wok stall, `gerobak_bakso`, `warung`, customer patience, tips, daily targets & upgrades.
- **Pendekar Jalanan** (silat beat 'em up): glowing night-market `konblok` plaza & harbor `dermaga_kayu` waterfront, `lapak_pasar_malam` Martabak stalls, `lampu_pasar_malam` carnival string lights, `patung_silat` dummies, Pendekar `ikat_kepala`, Geng Sandal Jepit & Bang Jago `bandana+shades`, Mbah Karto `Blangkon`, 3 waves + combos + tiger-step dodge (Q).
- **Penjaga Rimba** (survival crafting): `rimba` jungle biome with carved winding river (`kolam`), `gua_kapur` karst cave, `api_unggun` tripod campfire, mossy `kayu_tumbang`, crafted stilt `pondok_rimba`, roaring sculpted `api_liar`, `pakis_hutan` ferns & `rumput_liar`.
- **Kerajaan Langit** (fantasy strategy): sculpted floating `langit` sky islands connected by `lentera_langit` marble causeways above a rolling sunlit Cloud Sea (`water.fs`), hovering `pulau_awan` rock islets, `istana_langit` palace, 12 `lahan_bangun` blueprint plots, terraced `sawah`, `pondok_penebang`, `tambang_batu`, `menara_angin`, and `gerbang_angin` finale.
- Shared `GameKit` (bilingual text, movement, save parsing, appearance) and the child-safe `Brawl` combat system (opponents get dizzy, sit down and leave).

### Apps
- **Player** (`Akamsi.exe`): AAA "terminal kampung" launcher: full-bleed key art per game (Ken Burns, mouse parallax, crossfade, accent color sampled from the art, particles), route-bar nav with sliding indicator, rolling destination blind (spring), staggered route stops, key-art strip, "angkot lewat" wipe transitions, hover/press micro-interactions, Reduce Motion; route-stop pause menu; Discover with ArtCards and **online worlds** from the platform (`AKAMSI_PLATFORM_URL` / `--platform`); AI team setup, offline/online play, quick save/load, settings, credits (Ariana Mischa Fadhila · Raihanna Feyza Jasmine as Game Designer).
- **Studio** (`AkamsiStudio.exe`): hierarchy, prefab palette, 3D viewport (select/move/rotate/place/path tools, snapping), inspector (transform, paint, dialogue, behaviour, properties), world settings (time, sky, fog, rain, terrain), script editor with live sandbox diagnostics, playtest (F5), undo/redo, save/open, drag & drop.
  - **Build with Prompt**: model picker across providers, effort level, image/PDF/text attachments (path or drag & drop), JSON plan → validation (unknown prefabs, clamping, sandbox check of generated scripts) → selectable preview → one-step undoable apply.
  - **Publish** tab: sign in (token in memory only), submit the world for moderation, see sandbox diagnostics when scripts are refused.
  - Verified live with Claude Opus 5.5 + concept-art attachment: 41-operation "Pasar Malam Rakyat" plan applied cleanly (`docs/screenshots/12-…`, `13-…`).

### Services
- **Dedicated server** (`AkamsiServer`): headless authoritative simulation of any built-in game or creator scene over LiteNetLib UDP, `ChatFilter` on chat.
- **Platform API** (`AkamsiPlatform`, ASP.NET Core 10 + SQLite): accounts (PBKDF2, hashed tokens, under-13 child accounts), publishing with sandbox re-check, moderation queue, discovery/rating/reports, cosmetic store (no gacha), server-key rewards and scores, leaderboards, offline sync via `SyncPolicy`, SignalR social hub (preset phrases for children).
- `Akamsi.Client.Platform.PlatformClient`: shared HTTP client for Studio and Player, fails soft when offline.

### Release
- `deployment/build-installers.sh` (+ `.ps1` wrapper): self-contained publish of Player, Studio and server per RID, per-target Rust kernels when available.
  - Windows: Inno Setup installer (per-user, Start Menu, uninstaller) and portable zip with `install.ps1`. Verified: silent install, `--games-test` from the installed copy, server run, clean uninstall.
  - Linux: tar.gz with `install.sh`, `.desktop` entries and icon; AppImage when built on Linux.
  - macOS: single `Akamsi.app` bundle (Info.plist, icns, launcher sets assets/data paths) in a .dmg on macOS, tar.gz elsewhere.
  - Docker: `Dockerfile.platform`, `Dockerfile.server`, `docker-compose.yml`.
- App icon (`assets/branding/akamsi.*`): yellow route plate with the blirik strip.

### Release history / Riwayat rilis
- **v0.2.1** (2026-12-19), [GitHub release](https://github.com/SyubadubinStudios/Akamsi/releases/tag/v0.2.1): Windows setup + portable, Linux tar.gz, macOS arm64/x64.
  - Mouse clicks work on every button again (`Ui` cleared the pressed widget before the release check). HUD clicks no longer trigger strike/throw or camera orbit (`Ui.PointerOverUi`).
    Tombol kembali bisa diklik dengan mouse; klik di HUD tidak lagi memicu aksi di dunia game.
  - Small screens: `WindowFit` keeps the window inside the monitor (1600x900 on a 1366x768 screen used to be cropped, hiding the top nav and offsetting the mouse). Home, AI team setup (Start/Back in the title row), two-column Settings and the Studio toolbar adapt to the window size; MAIN works from setup/connect; footer band; visible chip buttons.
    Layar kecil: jendela menyesuaikan monitor, dan semua tombol menu tetap terlihat.
  - In-app version now matches the release (was stuck at 0.1.0). Screenshots 01–11 and 14–15 refreshed.
- **v0.2.0** (2026-12-19): Blender models and folklore characters for the six new games, new biomes, water/cloud-sea shaders, road and river clearance audit.

### Verification
- `dotnet run --project src/Akamsi.Player -- --smoke-test`: all 9 games pass.
- `dotnet run --project src/Akamsi.Player -- --games-test [dir]`: plays the core loop of the six M13 games; screenshots `docs/screenshots/g-*`.
- `dotnet test tests/Akamsi.Tests`: 26/26 (ECS, protocol, chat filter, sync policy, sandbox, geometry, quests, prayer times, Manasik, catalog, zero-stray-object road/river clearance audit across all 6 new games, platform API, PlatformClient end to end).
- BenchmarkDotNet: ECS integrate 26.8 µs (10k) / 237.8 µs (100k), 0 B allocated; crowd collision 334 µs; prayer times 1.27 µs.
- `dotnet run --project src/Akamsi.Player -- --manasik-test [dir]`: plays the full umrah and the full hajj and checks every rite; screenshots `docs/screenshots/m01`–`m08`.
- `dotnet run --project src/Akamsi.Studio -- --smoke-test`: prompt plan parse/validate/apply/undo, sandbox rejects `System.IO`, playtest, save/open pass.
- Real-mouse UI tour (OS-level clicks via `SendInput`, window screenshots) at 1280x640 and at the default size fitted to a 1366x768 screen: Home, Discover, Settings, Credits, Join Online, AI team setup, in-game pause and Studio. Every button visible and clickable.
- Installed `Akamsi-0.2.1-win-x64-setup.exe` silently: `--smoke-test` passes from the installed copy, uninstall leaves no files.
- Screenshots 01–15 in `docs/screenshots/` (01–11 and 14–15 refreshed for v0.2.1; 02, 12, 13 and 13b keep the live platform/LLM captures).

## In progress / Sedang dikerjakan
- Nothing open. Next steps are listed under M17 in PLAN.md. / Tidak ada yang terbuka. Langkah berikutnya ada di M17 pada PLAN.md.

## Known gaps / Kekurangan yang diketahui
- Optional recorded voice lines / ElevenLabs dialogue clips are not bundled yet; the offline audio engine currently synthesizes procedural NPC "blabber" voices, ambient soundscapes, and musical Hijaz motifs with drop-in `assets/audio/{id}.wav|.ogg` override slots ready for real recordings later.
  **Rekaman suara/dialog asli belum dibundel.** Mesin audio offline saat ini memakai suara NPC "blabber" prosedural, suasana lingkungan 3D, dan motif Hijaz yang menghormati ibadah, dengan slot `assets/audio/{id}.wav|.ogg` siap pakai bila ingin menaruh rekaman suara asli nanti.
- Prefab catalog lacks large fairground rides (carousel, ferris wheel); night-market stalls & string lights (`lapak_pasar_malam`, `lampu_pasar_malam`) are now built-in.
- Moderation is API-only (no web console yet). / Moderasi baru lewat API (belum ada konsol web).
- Linux and macOS packages are built but not yet run on real hardware; installers are not code-signed. / Paket Linux dan macOS sudah dibangun tetapi belum dijalankan di perangkat asli; installer belum ditandatangani.
