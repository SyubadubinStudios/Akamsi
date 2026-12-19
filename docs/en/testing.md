# Testing

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

## Unit and integration tests (xUnit)
```sh
dotnet test tests/Akamsi.Tests                                         # 25 tests
dotnet test tests/Akamsi.Tests --filter "FullyQualifiedName~PlatformClient"   # a subset
```
They cover the ECS, the network protocol, the chat filter, the offline sync policy, the script sandbox, geometry (point in ring, polygons with holes), quests, Makkah prayer times, Manasik step counts and saves, the game catalog (all 9 games playable, each with a spawn point, valid prefabs and key art), the platform API (publish → moderate → discover → rate, unsafe scripts → 422, children → 403, purchases, server-only rewards, refused sync, leaderboard server key) and the Player/Studio `PlatformClient` against the API hosted in-process.

## In-game checks (real renderer, offscreen, fixed time step)
| Command | What it does |
|---|---|
| `dotnet run --project src/Akamsi.Player -- --smoke-test` | starts each of the 9 games, plays for a while, talks to an NPC, commands the AI team, saves and loads, checks scripts |
| `dotnet run --project src/Akamsi.Player -- --games-test [dir]` | plays the six newest games through their core loop: shards and Buto Ijo, three waves and Bang Jago, cooking and serving, three laps with passengers, gathering, crafting and firefighting, building and storms |
| `dotnet run --project src/Akamsi.Player -- --manasik-test [dir]` | plays the whole umrah and the whole hajj and checks every rite |
| `dotnet run --project src/Akamsi.Player -- --capture-screenshots [dir]` | renders the documentation screenshots |
| `dotnet run --project src/Akamsi.Studio -- --smoke-test` | prompt plan parse/validate/apply/undo, sandbox refusal, playtest, save and open |

## Benchmarks
```sh
dotnet run -c Release --project benchmarks/Akamsi.Benchmarks -- --filter * --job short
```
