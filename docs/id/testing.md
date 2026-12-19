# Pengujian

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

## Tes unit dan integrasi (xUnit)
```sh
dotnet test tests/Akamsi.Tests                                         # 25 tes
dotnet test tests/Akamsi.Tests --filter "FullyQualifiedName~PlatformClient"   # sebagian
```
Cakupannya: ECS, protokol jaringan, filter chat, kebijakan sinkron offline, sandbox skrip, geometri (titik dalam ring, poligon berlubang), quest, jadwal salat Makkah, jumlah langkah dan simpanan Manasik, katalog game (9 game bisa dimainkan, masing-masing punya titik muncul, prefab valid, dan key art), API platform (terbit → moderasi → jelajah → nilai, skrip berbahaya → 422, anak → 403, pembelian, hadiah khusus server, sinkron ditolak, kunci server papan peringkat), serta `PlatformClient` milik Player/Studio terhadap API yang di-host di dalam proses.

## Pemeriksaan di dalam game (renderer asli, offscreen, langkah waktu tetap)
| Perintah | Fungsinya |
|---|---|
| `dotnet run --project src/Akamsi.Player -- --smoke-test` | memulai 9 game satu per satu, bermain sebentar, bicara dengan NPC, memerintah tim AI, simpan dan muat, memeriksa skrip |
| `dotnet run --project src/Akamsi.Player -- --games-test [dir]` | memainkan alur inti enam game terbaru: pecahan pusaka dan Buto Ijo, tiga gelombang dan Bang Jago, memasak dan menyajikan, tiga putaran dengan penumpang, mengumpulkan, meramu dan memadamkan api, membangun dan badai |
| `dotnet run --project src/Akamsi.Player -- --manasik-test [dir]` | memainkan umrah dan haji lengkap serta memeriksa setiap rukun |
| `dotnet run --project src/Akamsi.Player -- --capture-screenshots [dir]` | membuat tangkapan layar dokumentasi |
| `dotnet run --project src/Akamsi.Studio -- --smoke-test` | rencana prompt parse/validasi/terapkan/urungkan, penolakan sandbox, coba main, simpan dan buka |

## Benchmark
```sh
dotnet run -c Release --project benchmarks/Akamsi.Benchmarks -- --filter * --job short
```
