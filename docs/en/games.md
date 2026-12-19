# The built-in games

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

Every game runs fully offline with AI friends, AI players and NPCs, and online on a dedicated server (`AkamsiServer --game <id>`). Every game saves with `F5` and loads with `F9`. All conflict is child-safe: opponents are calmed, get dizzy and sit down, or run home; nobody is hurt or killed.

## Kampung Chaos · `kampung-chaos`
Open-world comedy in a lively kampung: community clean-up (kerja bakti), delivering bakso for the bakso seller, a ghost parking attendant, a football match, random chaos events and a trash-collecting race against AI players.

![Kampung Chaos](../screenshots/04-kampung-chaos.png)

## Malam Jumat · `malam-jumat`
Light horror on a Thursday night. Investigate the empty house with your flashlight, collect clues, and keep your fear meter in check while a pocong and a kuntilanak wander. Shine the light on a ghost to stun it.

![Malam Jumat](../screenshots/08-malam-jumat.png)

## Manasik Haji & Umrah · `manasik`
A rehearsal of umrah (8 steps) and hajj tamattu' (15 steps) at the real sites, rebuilt from OpenStreetMap and SRTM data. Full guide: [manasik.md](manasik.md).

## Legenda Nusantara · `legenda-nusantara`
**Action RPG.** The forest's guardian keris has shattered and the lelembut (forest spirits) are restless.
- Talk to **Empu Sora** at his hut, then find the three heirloom shards (hilt, blade and sheath) by the forbidden banyan, in the eastern bamboo and near the shore. Torches mark each one.
- Spirits guard the shards. Left click swings the keris; three hits in a row make a combo that hits harder. Calmed spirits sit down and drift away.
- With all three shards the keris glows: go to the **old temple** in the heart of the forest, where **Buto Ijo** waits. Calm him (he was only hungry and lonely) and bring the heirloom back to Empu Sora.
- AI friends join the fight. If your spirit runs out, Empu Sora carries you back to the hut.

![Legenda Nusantara](../screenshots/g-legenda-nusantara.png)

## Angkot Racing · `angkot-racing`
**Arcade racing.** Three laps of the kampung loop in your own angkot against AI drivers (labeled AI on the map and in the name tags).
- Drive through the **yellow checkpoint** marker; the minimap shows the next one. Hold `Shift` to floor it.
- Pull up close to the people waving at the **halte** (bus stops) to pick up passengers, up to 8.
- The status line shows your position and time. AI difficulty in the team setup sets how fast the rivals drive.

![Angkot Racing](../screenshots/g-angkot-racing.png)

## Warung Tycoon · `warung-tycoon`
**Business sim.** Run Warung Barokah for three days.
- Customers sit down and order **bakso** (cart), **es teh** (counter) or **gorengan** (wok). The Orders panel lists them by remaining patience.
- Press `E` at a station and **stay close** while it cooks, then press `E` on the customer. Faster service earns a bigger tip.
- Each day has a takings target (120, 220, 340). After closing, talk to **Pak Juragan** to buy an upgrade: an extra table, a fast stove, or an AI friend who serves customers for you.
- Takings are an in-game score. Nothing here touches the platform's coins.

![Warung Tycoon](../screenshots/g-warung-tycoon.png)

## Pendekar Jalanan · `pendekar-jalanan`
**Silat beat 'em up** at the night market. The fictional **Geng Sandal Jepit** keeps knocking over the stalls.
- Left click strikes; chain hits for combos. `Q` is the **tiger step**, a quick dodge with a short cooldown.
- Three waves (3, 4 and 5 goons), then **Bang Jago**. Defeated goons sit down dizzy, apologize and run home. Bang Jago promises to become an honest parking attendant.
- Talk to **Mbah Karto**, the silat master, for ginger tea that restores your spirit.

![Pendekar Jalanan](../screenshots/g-pendekar-jalanan.png)

## Penjaga Rimba · `penjaga-rimba`
**Survival crafting** with a conservation heart. Time flows (a day lasts six minutes).
- Watch **fullness**, **energy** and **forest health**. Nights away from the campfire drain you faster.
- Gather **fallen wood**, **stones** and **fruit** with `E`; they come back after a while. Living trees are never cut.
- At the **campfire**: eat roasted fruit, craft a **bucket** (2 wood), build a **shelter** (6 wood, 4 stone), and sleep through the night once you have shelter.
- **Wildfires** start in the afternoon. Fill the bucket at the river and put them out before they spread and hurt the forest. Picking up **litter** helps too.
- Survive to day 3 with the forest at least half healthy. Kak Rani, the forest ranger, shares food if you are starving.

![Penjaga Rimba](../screenshots/g-penjaga-rimba.png)

## Kerajaan Langit · `kerajaan-langit`
**Light fantasy strategy** with no war: the challenge is the weather.
- Walk to empty plots on the East, West and North isles and press `E` to build: **rice terrace** (padi), **woodcutter** (wood), **quarry** (stone), **joglo house** (+5 citizens) or **wind tower**.
- Citizens eat a little padi. The Royal Stores panel shows your stock.
- **Wind storms** hit one island every minute or so and stop its buildings for 30 seconds, unless the island has a wind tower.
- Goals: 2 terraces → 2 joglo houses → a wind tower → 20 citizens → raise the **Wind Gate** (30 padi, 30 wood, 20 stone).

![Kerajaan Langit](../screenshots/g-kerajaan-langit.png)

## For developers
Games live in `games/Akamsi.Games/<Name>/<Name>Mode.cs` and implement `IGameMode` (scene, registration, start, update, interaction, choices, meters, panels, minimap, save/load). Shared helpers are in `GameKit.cs`: bilingual text (`T`), movement and facing, save parsing, appearance building, and the child-safe `Brawl` combat system (strike arcs, combos, helpers, dizzy-and-leave defeat). Register a new game in `GameCatalog.All`, add key art at `assets/art/keyart/<id>.jpg`, and the launcher, Discover, the smoke test and the catalog test pick it up.
