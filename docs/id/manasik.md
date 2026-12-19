# Manasik: simulasi haji dan umrah

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

**Manasik** adalah mini game bawaan Akamsi. Calon jamaah bisa berlatih manasik umrah dan haji sebelum berangkat dengan cara yang menyenangkan. Lokasinya dibangun ulang dari data peta asli. Cuaca, waktu shalat, dan fasilitas terdekat diambil dari layanan langsung saat online.

> **Penting.** Ini alat bantu belajar, bukan fatwa. Selalu ikuti bimbingan resmi Kemenag, KBIHU, dan pembimbing Anda. Doa ditampilkan dalam transliterasi Latin beserta artinya.

![Memilih program](../screenshots/m01-pilih-program.png)

## Program

| Program | Lokasi | Rangkaian |
|---|---|---|
| **Umrah** | Miqat Dzulhulaifah (Bir Ali) → Masjidil Haram | mandi sunnah dan pakaian ihram, niat dan talbiyah, bus ke Makkah, tawaf ×7, shalat 2 rakaat di belakang Maqam Ibrahim, zamzam, sa'i ×7 Shafa–Marwah, tahallul |
| **Haji (tamattu')** | Arafah → Muzdalifah → Mina → Masjidil Haram → Mina → Masjidil Haram | niat haji, wukuf sampai maghrib, mengumpulkan kerikil, mabit, lontar Jumrah Aqabah ×7, tahallul awal, tawaf ifadah, sa'i, lontar hari tasyrik (Ula → Wustha → Aqabah, 21), tawaf wada' |

Jamaah laki-laki dan perempuan sama-sama didukung. Perempuan memakai gamis putih dan jilbab, laki-laki memakai dua helai kain ihram, dengan *idhtiba'* (bahu kanan terbuka) saat tawaf.

## Apa yang membuatnya realistis

- **Tempat asli.** Bangunan, jalan, air, dan pohon dari OpenStreetMap, dan ketinggian medan dari SRTM, di-bake oleh `tools/Akamsi.GeoImport`. Ka'bah, busur Hijir Ismail, Maqam Ibrahim, Mas'a dengan zona lampu hijau (*mil akhdar*), dan tiga jamarat diletakkan sesuai koordinat dan arah aslinya.
- **Kondisi langsung.** Suhu, suhu terasa, kelembapan, UV, dan angin dari Google Weather, lalu Open-Meteo, lalu iklim rata-rata Makkah. Mode haji memakai iklim musim haji (sekitar 41 °C di Arafah). Waktu shalat memakai metode Umm al-Qura, dan jamaah berhenti untuk shalat saat adzan.
- **Kondisi tubuh.** Hidrasi, panas, dan stamina dipengaruhi matahari, tempat teduh (atap, tenda, payung dari petugas PPIH), kipas kabut, dan zamzam. Kalau pingsan, petugas kesehatan menolong dan memberi tips agar tidak terulang.
- **Orang-orang.** Ustaz Hasan (pembimbing rombongan), Bu Ratna (petugas kesehatan PPIH), dan Mbah Sumi, jamaah lansia yang terpisah dari rombongan, supaya Anda belajar apa yang harus dilakukan. Kerumunan jamaah bertawaf dan bersa'i di sekitar Anda. Teman AI selalu berlabel **AI**.
- **Pemeriksaan aturan.** Tawaf dihitung dari garis Hajar Aswad, berlawanan arah jarum jam. Masuk ke Hijir atau berjalan terbalik tidak dihitung, dan game menjelaskan alasannya. Sa'i dimulai dari Shafa. Lontaran harus mengenai jamrah, sesuai urutan.
- **HUD.** Peta mini (citra satelit Google saat online, atau garis bangunan OSM) dengan penanda tujuan, plus panel bacaan, kondisi, dan fasilitas terdekat (Google Places, atau OSM).

![Miqat](../screenshots/m02-miqat.png)
![Masjidil Haram](../screenshots/m03-haram-kabah.png)
![Tawaf](../screenshots/m04-tawaf.png)
![Sa'i](../screenshots/m05-sai.png)
![Arafah](../screenshots/m06-arafah.png)
![Muzdalifah](../screenshots/m07-muzdalifah.png)
![Jamarat](../screenshots/m08-jamarat.png)

## Kontrol

| Aksi | Tombol |
|---|---|
| Jalan / lari | WASD / Shift |
| Bicara, pakai (zamzam, bus, tukang cukur, tikar) | E |
| Melontar kerikil | klik kiri |
| Jalan otomatis saat tawaf dan sa'i (nyala/mati) | Q |
| Kuis dari Ustaz Hasan | ajak bicara lagi |

## Data langsung dan kunci API

Semua kunci opsional dan hanya dimuat saat berjalan. Kunci tidak pernah disimpan.

| Variabel | Layanan |
|---|---|
| `GOOGLE_MAPS_API_KEY` atau `AKAMSI_GOOGLE_KEYFILE` (path ke file) | Places, Elevation, Static Maps, Weather |
| `MAPTILER_API_KEY` | cadangan peta statis |

Saat offline, game memakai data OSM hasil bake, iklim rata-rata, dan waktu shalat hasil hitungan. Lisensi ada di [`assets/geo/ATTRIBUTION.md`](../../assets/geo/ATTRIBUTION.md).

## Pengujian

```
dotnet run --project src/Akamsi.Player -- --manasik-test [folder-screenshot]
```

Perintah ini memainkan umrah dan haji lengkap secara otomatis dan memeriksa setiap rangkaian. Kalau diberi folder, screenshot di atas juga diambil.

Bake ulang data peta: `dotnet run --project tools/Akamsi.GeoImport` (butuh internet; OpenTopoData membatasi 1 permintaan per detik).
