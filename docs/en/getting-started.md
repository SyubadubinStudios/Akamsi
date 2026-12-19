# Getting started

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

## Install

Use the installer for your platform (see the [README](../../README.md#download-and-install) or [installers.md](installers.md)), or run from source:

```sh
dotnet run --project src/Akamsi.Player
```

You need a 64-bit OS, an OpenGL 3.3 GPU and 4 GB RAM. No account, no network and no API key are needed to play.

## Your first game

1. **Play** (Main) shows the route board. Pick a game from the key-art strip at the bottom; its title rolls in on the destination blind.
2. Press **Main offline bareng AI ›** (Play offline with AI). On the team screen, choose up to three AI friends (each has a personality, such as Pelawak the joker or Pengintai the scout) and how many AI players join. AI players always carry an **AI** tag.
3. Press **Start**. The objective card (top left) tells you what to do; meters and status sit under it.

![AI team setup](../screenshots/03-ai-team-setup.png)

## Controls

| Key | Action |
|---|---|
| `WASD` / arrows | move (relative to the camera) |
| `Shift` | run |
| `Space` | jump |
| `E` / `Enter` | talk, use, pick up, next dialogue line |
| left click | action: strike (Legenda Nusantara, Pendekar Jalanan), throw (Manasik) |
| `Q` | secondary action (tiger step in Pendekar Jalanan, auto-walk in Manasik) and rotate the camera |
| right-drag, wheel | orbit and zoom the camera |
| `F` | first person |
| `1`–`5` | AI team: follow, wait, help, search for items, retreat |
| `Z X C V` | emotes: wave, laugh, cheer, think |
| `F5` / `F9` | quick save / quick load |
| `F12` | screenshot |
| `Esc` | pause menu (resume, save, load, settings, main menu) |

## Settings

Language (Bahasa Indonesia or English), display and UI scale, master volume, mouse sensitivity, **Reduce Motion** (turns off launcher animations, wipes and camera shake) and optional LLM dialogue for NPCs. Graphics quality is set with `--quality low|medium|high`. Optional features read their keys from environment variables at runtime and never write them to disk.

![Settings](../screenshots/10-settings.png)

## Where things are saved

| OS | Folder |
|---|---|
| Windows | `%LOCALAPPDATA%\SyubadubinStudios\Akamsi` |
| Linux | `~/.local/share/SyubadubinStudios/Akamsi` |
| macOS | `~/Library/Application Support/Akamsi` |
| Source checkout | `userdata/` next to `Akamsi.sln` |

Override with `--data-dir <path>` or `AKAMSI_DATA_DIR`.

## Command-line options

```
Akamsi [--game <id>] [--scene <file.akscene>] [--connect host[:port]] [--platform <url>]
       [--lang en] [--quality low|medium|high] [--size 1600x900] [--data-dir <path>]
       [--smoke-test] [--games-test [dir]] [--manasik-test [dir]] [--capture-screenshots [dir]]
```

Game ids: `kampung-chaos`, `malam-jumat`, `manasik`, `legenda-nusantara`, `angkot-racing`, `warung-tycoon`, `pendekar-jalanan`, `penjaga-rimba`, `kerajaan-langit`.
