# Akamsi Studio

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

`AkamsiStudio` (or the **Studio** tab in the launcher) is where creators build worlds.

![Studio editor](../screenshots/11-studio-editor.png)

## Layout

- **Top bar**: New, templates (KC, MJ), Save, Undo/Redo, tools (Select `Q`, Move `W`, Rotate `E`, Path `R`), Playtest (`F5`) and language.
- **Left**: the world's contents (hierarchy) and the prefab palette (buildings, nature, props, vehicles, lights, gameplay, characters, markers, horror).
- **Viewport**: right-drag to orbit, wheel to zoom, click to select, drag to move or rotate with snapping, click to place the chosen prefab, paint roads with the Path tool.
- **Right tabs**: Inspector, AI Prompt, Script, World and Publish.
- **Status bar**: object and script counts, FPS, draw calls, instancing, native or managed kernels, and the credit line.

## Inspector
Transform, tint, name, NPC dialogue lines, behaviour (AI kind, personality) and free-form properties (`item`, `place`, `interact` …) that game modes and scripts read.

## World
Time of day, day length, sky preset (Pagi, Siang, Sore, Malam, Mendung, Hujan), fog, rain and terrain (size, seed, hills, flat radius, water level).

## Scripts
Creators write C# against the capability-based `Akamsi.Scripting` API (`GameBehaviour`, `Npc`, `Dialogue`, `Quest`, `World`). The editor shows live diagnostics from the sandbox analyzer, which refuses file, network, reflection, threading and process APIs. Scripts get step and time budgets at runtime. Roslyn is used as a compiler, not as a sandbox: the allowlist analyzer and the budgets are the safety layer, and the platform repeats the check on publish.

![Script editor](../screenshots/14-studio-script.png)

## Build with Prompt
Describe what you want ("a night market with a carousel by the gate"), optionally attach images, PDFs or text (concept art, a story, an existing script), pick a model (Claude Opus 5.5 by default; also Sonnet 5.5, Haiku 5.5, Fable 5.2, DeepSeek, Azure OpenAI or a local Ollama model) and an effort level. The model returns a JSON plan. Studio validates it (unknown prefabs, clamped values, a sandbox check of generated scripts), shows a selectable preview, and applies it as one undoable step.

Keys come from environment variables or a developer key file and stay in memory; they are never written to `llm.json`.

![Build with Prompt](../screenshots/12-studio-build-with-prompt.png)

## Playtest
`F5` runs the world in place with the same session code as the Player, including AI friends and scripts. Script errors are reported and the playtest continues without the faulty script.

## Publish
The **Publish** tab sends the world to an Akamsi platform for moderation:
1. Enter the platform URL (default from `AKAMSI_PLATFORM_URL`, else `http://localhost:5080`).
2. Sign in with your creator account. The token is kept in memory for this session only.
3. Set a title and short description and press **Submit for moderation**.

The platform checks the title, re-runs the sandbox check on every script (refused scripts come back with their diagnostics), and refuses accounts under 13. Approved worlds appear in the Player's **Discover** screen.

![Publish](../screenshots/13b-studio-publish.png)

## Command line
```
AkamsiStudio [scene.akscene] [--template kampung-chaos|malam-jumat|blank] [--lang en] [--size 1600x900]
             [--quality low|medium|high] [--data-dir DIR] [--smoke-test] [--capture-screenshots DIR]
```
