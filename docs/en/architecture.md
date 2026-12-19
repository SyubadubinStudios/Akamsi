# Architecture

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

Akamsi is a .NET 10 solution (`Akamsi.sln`). The design document is [`solution-design.md`](../../solution-design.md).

## Layers

```
Apps        Akamsi.Player   Akamsi.Studio   Akamsi.Server   Akamsi.Platform.Api
               │               │               │                 │
Client      Akamsi.Client (GameView: input, camera, HUD, dialogue, online sync, audio, PlatformClient)
               │
Games       Akamsi.Games (9 modes + GameKit + GameCatalog)
               │
Gameplay    Akamsi.Gameplay (GameSession, quests, dialogue, inventory, script host, saves)
               │
Systems     Akamsi.AI  Akamsi.AI.Llm  Akamsi.Scripting(+Abstractions)  Akamsi.Networking  Akamsi.Offline  Akamsi.Geo
               │
Engine      Akamsi.Engine (scene/prefab format, terrain, collision, character motor, camera)  Akamsi.Physics
               │
Core        Akamsi.ECS  Akamsi.Core  Akamsi.Native (Rust kernels + C# fallback)
Rendering   Akamsi.Rendering.Raylib  Akamsi.UI   (used only by the client apps)
```

| Project | Role |
|---|---|
| Akamsi.Core | product info and credits, EN/ID localization, logging, math, paths |
| Akamsi.ECS | archetype ECS: column storage, zero-allocation queries, command buffer |
| Akamsi.Native | Rust `akamsi_native` kernels with bit-identical C# fallbacks |
| Akamsi.Engine | scene/prefab format (`.akscene`), terrain, collision (boxes, circles, polygons with holes), character motor, camera rig |
| Akamsi.Physics | BepuPhysics v2: terrain, obstacles, dynamic props |
| Akamsi.Rendering.Raylib | stylized PBR-lite shaders, sky, instancing, `.akmesh` meshes made in Blender, procedural character rig, post-FX |
| Akamsi.UI | immediate-mode UI, theme, `Fx` motion helpers and particles, code editor, credits |
| Akamsi.AI | behavior trees, utility AI, NavGrid, companions, AI players, NPC schedules, tiered tick rates |
| Akamsi.AI.Llm | optional LLM layer (Anthropic SDK, OpenAI-compatible endpoints, Ollama) |
| Akamsi.Scripting | Roslyn compiler, allowlist analyzer, budgets, collectible load contexts |
| Akamsi.Gameplay | `GameSession` and the `IGameMode` contract |
| Akamsi.Networking | LiteNetLib UDP protocol, authoritative server loop, prediction and interpolation |
| Akamsi.Offline | SQLite save slots, settings, offline-to-online sync policy |
| Akamsi.Geo | OSM/SRTM geodata, runtime Google Maps services, weather, prayer times |
| Akamsi.Client | shared client (GameView, audio engine, platform client) |
| Akamsi.Games | the built-in games |
| Akamsi.Server | headless dedicated server |
| Akamsi.Platform.Api | accounts, publishing, moderation, discovery, store, leaderboards, sync, social hub |

## A frame
`PlayerApp.Frame` → input → `GameSession.Update(dt, input)` (environment, AI tiers, motor, collision, physics, mode update, scripts with budgets, quests) → `WorldRenderer` (shadow, sky, instanced world, characters, post-FX) → HUD and UI → toasts and transitions.

## Game modes
A game is an `IGameMode`: `CreateScene` (a `SceneDocument` that Studio can also open), `Register` (items, characters, quests), `Start`, `Update`, and optional hooks: `OnInteract`, `OnChoice`, `OnCollected`, `GetMeters`, `GetPanels`, `Status`, `Map`, `NearestThreat` (AI perception), `TryCustomGoal` (steer AI friends) and `Save`/`Load`.

## Rules that cut across systems
- Untrusted creator code never runs with full permissions: an allowlist analyzer, capability APIs and step/time budgets, with a re-check on the platform.
- Items, damage, currency, rewards and leaderboards are server-authoritative. Offline saves never mint premium currency, ranked results or valuable items (`SyncPolicy`).
- AI players are always labeled "AI". AI cost scales with distance (tiered ticks, abstract simulation far away).
- Secrets (LLM keys, the Google key) are read at runtime from environment variables or key files and kept in memory only.

## Performance
Profile first. Measured (BenchmarkDotNet, short job): ECS integrate 26.8 µs for 10k entities and 237.8 µs for 100k with zero allocations; crowd collision for 200 agents against 2,000 polygons in 334 µs; prayer-time calculation 1.27 µs. Rust kernels are used only where they beat C#.
