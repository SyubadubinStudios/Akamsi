# Multiplayer and platform services

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

## Dedicated server
```
AkamsiServer [--game <id>] [--scene <file.akscene>] [--port 27015] [--max-seconds N]
```
A headless, server-authoritative simulation of a built-in game or a creator scene over UDP (LiteNetLib, default port 27015). Chat passes through `ChatFilter`, which masks blocked words and replaces links and phone numbers. Players join from the launcher (**Play online**) or with `Akamsi --connect host:port`.

## Platform API (`AkamsiPlatform`)
ASP.NET Core 10 minimal API with SQLite storage (the PostgreSQL deployment keeps the same `PlatformStore` surface).

| Area | Endpoints |
|---|---|
| Health | `GET /healthz` |
| Accounts | `POST /api/auth/register` (name, password, birth year), `POST /api/auth/login` → bearer token, `GET /api/me` |
| Publishing | `POST /api/experiences` (title, description, scene JSON) → `202 pending` |
| Discovery | `GET /api/experiences?q=&sort=popular|new|rating&limit=`, `GET /api/experiences/{id}`, `GET /api/experiences/{id}/scene`, `POST …/{id}/play`, `POST …/{id}/rate`, `POST …/{id}/report` |
| Moderation | `GET /api/moderation/queue`, `POST /api/moderation/{id}/approve|reject` (moderators only) |
| Store | `GET /api/store`, `POST /api/store/purchase` (cosmetics only) |
| Game servers | `POST /api/server/reward`, `POST /api/server/score` (need the `X-Akamsi-Server-Key` header) |
| Leaderboards | `GET /api/leaderboards/{game}` |
| Offline sync | `POST /api/sync/offline` (applies `SyncPolicy`: progress yes, currency and ranked results no) |
| Social | SignalR hub `/hub/social` (accounts under 13 can only send preset phrases) |

Configuration: `Akamsi:Database`, `Akamsi:ServerKey` or `AKAMSI_SERVER_KEY`, `Akamsi:Moderators` or `AKAMSI_MODERATORS` (comma-separated account names).

### Safety rules
- Passwords are hashed with PBKDF2; tokens are stored hashed.
- Accounts under 13 can't publish and are limited to preset chat.
- Every published script is statically checked by the sandbox analyzer. Scripts never run on the platform service.
- Three reports send an approved experience back to the moderation queue.
- New accounts get 100 coins. Coins only come from the server (rewards with the server key) and buy cosmetics (peci, batik, sarung, emotes, angkot stickers). No gacha, no pay-to-win.

## Publishing flow
1. Creator: Studio → **Publish** tab → sign in → **Submit for moderation**.
2. Moderator: `GET /api/moderation/queue`, then `POST /api/moderation/{id}/approve` with a note.
3. Player: launcher → **Discover**. With `AKAMSI_PLATFORM_URL` (or `--platform <url>`) set, approved worlds appear as **WEB** cards. Picking one downloads the scene, counts a play and opens the AI-team setup.

![Discover with an online world](../screenshots/02-discover.png)

## Running it locally
```sh
AKAMSI_SERVER_KEY=dev-key-0123456789 AKAMSI_MODERATORS=YourName \
  ASPNETCORE_URLS=http://localhost:5080 dotnet run --project src/Akamsi.Platform.Api
AKAMSI_PLATFORM_URL=http://localhost:5080 dotnet run --project src/Akamsi.Player
```
Or with Docker: `AKAMSI_SERVER_KEY=… docker compose -f deployment/docker/docker-compose.yml up --build` starts the platform on :8080 and a Kampung Chaos server on udp/27015.
