# Geo data attribution / Atribusi data geo

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

The baked files `*.geo.json` in this folder are produced by `tools/Akamsi.GeoImport` from open data only.
File `*.geo.json` di folder ini dibuat oleh `tools/Akamsi.GeoImport` hanya dari data terbuka.

| Source / Sumber | Used for / Dipakai untuk | Licence / Lisensi |
|---|---|---|
| OpenStreetMap (via Overpass API mirrors) | buildings, roads, water, vegetation, safe POIs / bangunan, jalan, air, vegetasi, POI aman | © OpenStreetMap contributors, [ODbL 1.0](https://opendatacommons.org/licenses/odbl/) |
| SRTM 30 m (via OpenTopoData) | terrain height / ketinggian medan | Public domain (NASA/USGS) |

The baked files are a **derivative database** of OpenStreetMap and are shared under the ODbL. Show "© OpenStreetMap contributors" wherever this data appears; the game does this in the HUD map and the facilities panel.
File hasil bake adalah **basis data turunan** OpenStreetMap dan dibagikan dengan ODbL. Tampilkan "© OpenStreetMap contributors" di mana pun data ini muncul; game melakukannya di peta HUD dan panel fasilitas.

## Runtime-only content / Konten khusus saat berjalan

Google Maps Platform (Places, Elevation, Static Maps, Weather) is fetched **at runtime only**, kept in memory, and never written to disk, saves or this repository, as the Google Maps Platform Terms require. It is shown with "Map data © Google". Without a key (env `GOOGLE_MAPS_API_KEY` or `AKAMSI_GOOGLE_KEYFILE`) the game falls back to Open-Meteo (weather, no key), MapTiler static maps (`MAPTILER_API_KEY`, optional) or the baked OSM data.

Google Maps Platform (Places, Elevation, Static Maps, Weather) diambil **hanya saat berjalan**, disimpan di memori, dan tidak pernah ditulis ke disk, simpanan, atau repositori ini, sesuai Ketentuan Google Maps Platform. Ditampilkan dengan "Map data © Google". Tanpa kunci, game memakai Open-Meteo (cuaca, tanpa kunci), peta statis MapTiler (opsional), atau data OSM hasil bake.
