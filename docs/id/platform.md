# Multiplayer dan layanan platform

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

## Server khusus
```
AkamsiServer [--game <id>] [--scene <file.akscene>] [--port 27015] [--max-seconds N]
```
Simulasi otoritatif tanpa layar untuk game bawaan atau scene kreator melalui UDP (LiteNetLib, port bawaan 27015). Chat melewati `ChatFilter`, yang menyamarkan kata terlarang serta mengganti tautan dan nomor telepon. Pemain bergabung dari peluncur (**Main online**) atau dengan `Akamsi --connect host:port`.

## API Platform (`AkamsiPlatform`)
Minimal API ASP.NET Core 10 dengan penyimpanan SQLite (deployment PostgreSQL memakai antarmuka `PlatformStore` yang sama).

| Area | Endpoint |
|---|---|
| Kesehatan | `GET /healthz` |
| Akun | `POST /api/auth/register` (nama, kata sandi, tahun lahir), `POST /api/auth/login` → token bearer, `GET /api/me` |
| Publikasi | `POST /api/experiences` (judul, deskripsi, JSON scene) → `202 pending` |
| Penemuan | `GET /api/experiences?q=&sort=popular|new|rating&limit=`, `GET /api/experiences/{id}`, `GET /api/experiences/{id}/scene`, `POST …/{id}/play`, `POST …/{id}/rate`, `POST …/{id}/report` |
| Moderasi | `GET /api/moderation/queue`, `POST /api/moderation/{id}/approve|reject` (khusus moderator) |
| Toko | `GET /api/store`, `POST /api/store/purchase` (hanya kosmetik) |
| Server game | `POST /api/server/reward`, `POST /api/server/score` (butuh header `X-Akamsi-Server-Key`) |
| Papan peringkat | `GET /api/leaderboards/{game}` |
| Sinkron offline | `POST /api/sync/offline` (menerapkan `SyncPolicy`: progres boleh, mata uang dan hasil peringkat tidak) |
| Sosial | hub SignalR `/hub/social` (akun di bawah 13 tahun hanya bisa mengirim frasa yang disediakan) |

Konfigurasi: `Akamsi:Database`, `Akamsi:ServerKey` atau `AKAMSI_SERVER_KEY`, `Akamsi:Moderators` atau `AKAMSI_MODERATORS` (nama akun dipisah koma).

### Aturan keamanan
- Kata sandi di-hash dengan PBKDF2; token disimpan dalam bentuk hash.
- Akun di bawah 13 tahun tidak bisa menerbitkan dan hanya bisa memakai chat frasa.
- Setiap skrip yang diterbitkan diperiksa statis oleh penganalisis sandbox. Skrip tidak pernah dijalankan di layanan platform.
- Tiga laporan mengembalikan pengalaman yang sudah disetujui ke antrean moderasi.
- Akun baru mendapat 100 koin. Koin hanya datang dari server (hadiah dengan kunci server) dan dipakai untuk kosmetik (peci, batik, sarung, emote, stiker angkot). Tanpa gacha, tanpa pay-to-win.

## Alur publikasi
1. Kreator: Studio → tab **Terbit** → masuk → **Kirim untuk moderasi**.
2. Moderator: `GET /api/moderation/queue`, lalu `POST /api/moderation/{id}/approve` dengan catatan.
3. Pemain: peluncur → **Jelajahi**. Bila `AKAMSI_PLATFORM_URL` (atau `--platform <url>`) diisi, dunia yang disetujui tampil sebagai kartu **WEB**. Memilihnya akan mengunduh scene, menghitung satu kali main, lalu membuka layar atur tim AI.

![Jelajahi dengan dunia online](../screenshots/02-discover.png)

## Menjalankan secara lokal
```sh
AKAMSI_SERVER_KEY=dev-key-0123456789 AKAMSI_MODERATORS=NamaKamu \
  ASPNETCORE_URLS=http://localhost:5080 dotnet run --project src/Akamsi.Platform.Api
AKAMSI_PLATFORM_URL=http://localhost:5080 dotnet run --project src/Akamsi.Player
```
Atau dengan Docker: `AKAMSI_SERVER_KEY=… docker compose -f deployment/docker/docker-compose.yml up --build` menjalankan platform di :8080 dan server Kampung Chaos di udp/27015.
