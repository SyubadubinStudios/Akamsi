# Akamsi Studio

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

`AkamsiStudio` (atau tab **Studio** di peluncur) adalah tempat kreator membangun dunia.

![Editor Studio](../screenshots/11-studio-editor.png)

## Tata letak

- **Bilah atas**: Baru, templat (KC, MJ), Simpan, Urungkan/Ulangi, alat (Pilih `Q`, Geser `W`, Putar `E`, Jalan `R`), Coba Main (`F5`), dan bahasa.
- **Kiri**: isi dunia (hierarki) dan palet prefab (bangunan, alam, properti, kendaraan, lampu, gameplay, karakter, penanda, horor).
- **Viewport**: seret klik kanan untuk memutar, roda untuk zoom, klik untuk memilih, seret untuk menggeser atau memutar dengan snap, klik untuk menaruh prefab terpilih, lukis jalan dengan alat Jalan.
- **Tab kanan**: Inspektur, Prompt AI, Skrip, Dunia, dan Terbit.
- **Bilah status**: jumlah objek dan skrip, FPS, draw call, instancing, kernel native atau managed, dan baris kredit.

## Inspektur
Transformasi, warna, nama, baris dialog NPC, perilaku (jenis AI, kepribadian), dan properti bebas (`item`, `place`, `interact` …) yang dibaca mode game dan skrip.

## Dunia
Waktu, panjang hari, preset langit (Pagi, Siang, Sore, Malam, Mendung, Hujan), kabut, hujan, dan medan (ukuran, seed, bukit, radius datar, permukaan air).

## Skrip
Kreator menulis C# dengan API `Akamsi.Scripting` berbasis kapabilitas (`GameBehaviour`, `Npc`, `Dialogue`, `Quest`, `World`). Editor menampilkan diagnostik langsung dari penganalisis sandbox, yang menolak API file, jaringan, refleksi, thread, dan proses. Saat berjalan, skrip dibatasi kuota langkah dan waktu. Roslyn hanya dipakai sebagai compiler, bukan sandbox: lapisan keamanannya adalah penganalisis daftar izin dan kuota, dan platform mengulang pemeriksaan saat dunia diterbitkan.

![Editor skrip](../screenshots/14-studio-script.png)

## Bangun dengan Prompt
Jelaskan keinginanmu ("pasar malam dengan komidi putar dekat gapura"), lampirkan gambar, PDF, atau teks bila perlu (konsep art, cerita, skrip yang ada), pilih model (bawaan Claude Opus 5.5; juga Sonnet 5.5, Haiku 5.5, Fable 5.2, DeepSeek, Azure OpenAI, atau model Ollama lokal) dan tingkat usaha. Model mengembalikan rencana JSON. Studio memvalidasinya (prefab tak dikenal, nilai dibatasi, pemeriksaan sandbox untuk skrip buatan model), menampilkan pratinjau yang bisa dipilih, lalu menerapkannya sebagai satu langkah yang bisa diurungkan.

Kunci diambil dari variabel lingkungan atau file kunci pengembang dan hanya disimpan di memori, tidak pernah ditulis ke `llm.json`.

![Bangun dengan Prompt](../screenshots/12-studio-build-with-prompt.png)

## Coba main
`F5` menjalankan dunia di tempat dengan kode sesi yang sama seperti Player, termasuk teman AI dan skrip. Error skrip dilaporkan dan coba main tetap berjalan tanpa skrip yang bermasalah.

## Terbit
Tab **Terbit** mengirim dunia ke platform Akamsi untuk dimoderasi:
1. Isi URL platform (bawaan dari `AKAMSI_PLATFORM_URL`, atau `http://localhost:5080`).
2. Masuk dengan akun kreator. Token hanya disimpan di memori selama sesi Studio ini.
3. Isi judul dan deskripsi singkat lalu tekan **Kirim untuk moderasi**.

Platform memeriksa judul, mengulang pemeriksaan sandbox untuk setiap skrip (skrip yang ditolak dikembalikan beserta diagnostiknya), dan menolak akun di bawah 13 tahun. Dunia yang disetujui muncul di layar **Jelajahi** pada Player.

![Terbit](../screenshots/13b-studio-publish.png)

## Baris perintah
```
AkamsiStudio [scene.akscene] [--template kampung-chaos|malam-jumat|blank] [--lang en] [--size 1600x900]
             [--quality low|medium|high] [--data-dir DIR] [--smoke-test] [--capture-screenshots DIR]
```
