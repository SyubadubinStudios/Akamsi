# Mulai bermain

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

## Pasang

Gunakan installer untuk platformmu (lihat [README](../../README.md#bahasa-indonesia) atau [installers.md](installers.md)), atau jalankan dari kode sumber:

```sh
dotnet run --project src/Akamsi.Player
```

Kebutuhan: OS 64-bit, GPU OpenGL 3.3, dan RAM 4 GB. Untuk bermain tidak perlu akun, internet, maupun API key.

## Game pertamamu

1. **Main** menampilkan papan trayek. Pilih game dari deretan key art di bawah; judulnya bergulir di papan tujuan.
2. Tekan **Main offline bareng AI ›**. Di layar tim, pilih sampai tiga teman AI (masing-masing punya kepribadian, misalnya Pelawak atau Pengintai) dan jumlah pemain AI. Pemain AI selalu berlabel **AI**.
3. Tekan **Mulai**. Kartu tujuan (kiri atas) memberi tahu apa yang harus dilakukan; meteran dan status ada di bawahnya.

![Atur tim AI](../screenshots/03-ai-team-setup.png)

## Kontrol

| Tombol | Aksi |
|---|---|
| `WASD` / panah | jalan (mengikuti arah kamera) |
| `Shift` | lari |
| `Spasi` | lompat |
| `E` / `Enter` | bicara, pakai, ambil, lanjut dialog |
| klik kiri | aksi: pukul (Legenda Nusantara, Pendekar Jalanan), lempar (Manasik) |
| `Q` | aksi kedua (langkah harimau di Pendekar Jalanan, jalan otomatis di Manasik) sekaligus memutar kamera |
| seret klik kanan, roda mouse | putar dan zoom kamera |
| `F` | sudut pandang orang pertama |
| `1`–`5` | tim AI: ikuti, tunggu, bantu, cari barang, mundur |
| `Z X C V` | emote: lambai, tertawa, sorak, berpikir |
| `F5` / `F9` | simpan cepat / muat cepat |
| `F12` | tangkapan layar |
| `Esc` | menu jeda (lanjut, simpan, muat, pengaturan, menu utama) |

## Pengaturan

Bahasa (Bahasa Indonesia atau English), tampilan dan skala UI, volume utama, sensitivitas mouse, **Kurangi Gerak** (mematikan animasi peluncur, transisi, dan guncangan kamera), dan dialog LLM opsional untuk NPC. Kualitas grafis diatur dengan `--quality low|medium|high`. Fitur opsional membaca kunci dari variabel lingkungan saat dijalankan dan tidak pernah menyimpannya ke disk.

![Pengaturan](../screenshots/10-settings.png)

## Lokasi simpanan

| OS | Folder |
|---|---|
| Windows | `%LOCALAPPDATA%\SyubadubinStudios\Akamsi` |
| Linux | `~/.local/share/SyubadubinStudios/Akamsi` |
| macOS | `~/Library/Application Support/Akamsi` |
| Dari kode sumber | `userdata/` di samping `Akamsi.sln` |

Ubah dengan `--data-dir <path>` atau `AKAMSI_DATA_DIR`.

## Opsi baris perintah

```
Akamsi [--game <id>] [--scene <file.akscene>] [--connect host[:port]] [--platform <url>]
       [--lang en] [--quality low|medium|high] [--size 1600x900] [--data-dir <path>]
       [--smoke-test] [--games-test [dir]] [--manasik-test [dir]] [--capture-screenshots [dir]]
```

Id game: `kampung-chaos`, `malam-jumat`, `manasik`, `legenda-nusantara`, `angkot-racing`, `warung-tycoon`, `pendekar-jalanan`, `penjaga-rimba`, `kerajaan-langit`.
