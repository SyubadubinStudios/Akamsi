# Manasik: Hajj & Umrah simulation

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

**Manasik** is a built-in Akamsi mini game. It lets pilgrims rehearse the rites of umrah and hajj before they leave, in a friendly, game-like way. The sites are rebuilt from real map data. Weather, prayer times and nearby facilities come from live services when you are online.

> **Important.** This is a learning aid, not a fatwa. Always follow the official guidance of the Ministry of Religious Affairs (Kemenag), your KBIHU group and your mentor (pembimbing). Prayers are shown in Latin transliteration with their meaning.

![Choosing a program](../screenshots/m01-pilih-program.png)

## Programs

| Program | Stations | Rites |
|---|---|---|
| **Umrah** | Miqat Dzulhulaifah (Bir Ali) → Masjidil Haram | ghusl and ihram clothing, niat and talbiyah, bus to Makkah, tawaf ×7, two rakaat behind Maqam Ibrahim, zamzam, sa'i ×7 between Safa and Marwah, tahallul |
| **Hajj (tamattu')** | Arafah → Muzdalifah → Mina → Masjidil Haram → Mina → Masjidil Haram | niat hajj, wukuf until maghrib, gathering pebbles, mabit, Jumrah Aqabah ×7, first tahallul, tawaf ifadah, sa'i, tashriq throws (Ula → Wustha → Aqabah, 21), farewell tawaf (wada') |

Male and female pilgrims are both supported. Women wear a white dress and hijab, men the two-piece ihram, with *idhtiba'* (right shoulder bare) during tawaf.

## What makes it realistic

- **Real places.** Buildings, roads, water and trees come from OpenStreetMap, and terrain height from SRTM, baked by `tools/Akamsi.GeoImport`. The Kaaba, the Hijr Ismail arc, Maqam Ibrahim, the Mas'a with its green-light zone (*mil akhdar*) and the three jamarat are placed from surveyed coordinates and orientation.
- **Live conditions.** Temperature, feels-like, humidity, UV and wind come from Google Weather, then Open-Meteo, then Makkah climate normals. A hajj run uses hajj-season climate (around 41 °C at Arafah). Prayer times use the Umm al-Qura method, and the crowd stops and prays at adzan.
- **Body condition.** Hydration, heat and stamina react to sun, shade (roofs, tents, an umbrella from the PPIH officer), misting fans and zamzam. Faint and a medic helps you, with a tip on how to avoid it.
- **People.** Ustaz Hasan (the group mentor), Bu Ratna (a PPIH health officer) and Mbah Sumi, an elderly pilgrim who gets separated from the group, so you learn what to do. A crowd of pilgrims walks tawaf and sa'i around you. AI companions are always labelled **AI**.
- **Rule checks.** Tawaf is counted from the Hajar Aswad line, anticlockwise. Walking inside the Hijr or the wrong way does not count, and the game explains why. Sa'i starts at Safa. Throws must hit the jamrah, in order.
- **HUD.** A mini map (Google satellite imagery when online, otherwise the OSM outlines) with the objective marker, plus panels for the current prayer, conditions and nearby facilities (Google Places, otherwise OSM).

![Miqat](../screenshots/m02-miqat.png)
![Masjidil Haram](../screenshots/m03-haram-kabah.png)
![Tawaf](../screenshots/m04-tawaf.png)
![Sa'i](../screenshots/m05-sai.png)
![Arafah](../screenshots/m06-arafah.png)
![Muzdalifah](../screenshots/m07-muzdalifah.png)
![Jamarat](../screenshots/m08-jamarat.png)

## Controls

| Action | Key |
|---|---|
| Walk / run | WASD / Shift |
| Talk, use (zamzam, bus, barber, mat) | E |
| Throw a pebble | left mouse button |
| Auto-walk during tawaf and sa'i (toggle) | Q |
| Answer quiz questions from Ustaz Hasan | talk to him again |

## Live data and keys

All keys are optional and loaded at runtime only. They are never saved.

| Variable | Service |
|---|---|
| `GOOGLE_MAPS_API_KEY` or `AKAMSI_GOOGLE_KEYFILE` (path to a file) | Places, Elevation, Static Maps, Weather |
| `MAPTILER_API_KEY` | static map fallback |

Offline, the game uses the baked OSM data, climate normals and computed prayer times. See [`assets/geo/ATTRIBUTION.md`](../../assets/geo/ATTRIBUTION.md) for licences.

## Testing

```
dotnet run --project src/Akamsi.Player -- --manasik-test [screenshot-dir]
```

This plays the full umrah and the full hajj automatically and checks every rite. With a directory it also captures the screenshots above.

To re-bake the map data: `dotnet run --project tools/Akamsi.GeoImport` (it needs internet, and OpenTopoData allows 1 request per second).
