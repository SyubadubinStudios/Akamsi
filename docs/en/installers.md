# Installers and releases

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

`deployment/build-installers.sh` publishes Akamsi self-contained (no .NET install needed) for each target and packages it. It runs on Windows (Git Bash, or `deployment\build-installers.ps1`), Linux and macOS.

```sh
deployment/build-installers.sh                      # win-x64 linux-x64 osx-x64 osx-arm64
deployment/build-installers.sh win-x64              # one target
```

Output goes to `artifacts/installers/`:

| Target | Files | Built where |
|---|---|---|
| `win-x64` | `Akamsi-<ver>-win-x64-setup.exe` (Inno Setup: per-user by default, Start Menu, optional desktop icon, uninstaller) and `Akamsi-<ver>-win-x64-portable.zip` (with `install.ps1`/`uninstall.ps1`) | Windows with Inno Setup 6 or 7 for the setup; the zip anywhere |
| `linux-x64` | `Akamsi-<ver>-linux-x64.tar.gz` (with `install.sh`, `uninstall.sh`, `.desktop` entries and icon); `Akamsi-<ver>-x86_64.AppImage` | tar.gz anywhere; the AppImage on Linux with `appimagetool` |
| `osx-x64`, `osx-arm64` | `Akamsi-<ver>-osx-<arch>.dmg` with **Akamsi.app** (Player, Studio and server in one bundle) and `Akamsi Studio.command`; also a tar.gz | the .dmg on macOS (`hdiutil`, ad-hoc `codesign`); the tar.gz anywhere |

Each package contains `Akamsi` (Player), `AkamsiStudio`, `AkamsiServer`, the game assets (without the Blender master files), `README.txt`, `CREDITS.txt` and the license.

## Native kernels
The script tries `cargo build --release --target <triple>` for each target and bundles `akamsi_native` when it builds. When it can't (for example, cross-compiling for Linux on Windows without a Linux linker), Akamsi uses its C# kernels, which give the same results.

## Signing
The Windows setup and the macOS app are not signed with a commercial certificate. Windows SmartScreen may warn on first run (More info → Run anyway). On macOS, right-click the app and choose **Open** the first time, or run `xattr -dr com.apple.quarantine /Applications/Akamsi.app`. For a store release, sign with `signtool` (Windows) and `codesign` plus notarization (macOS).

## Server and platform
`deployment/docker/` has Dockerfiles for the dedicated server and the platform API, and a compose file that runs both. Pass secrets (`AKAMSI_SERVER_KEY`) at run time; never bake them into images.

## Verified on this release
- Windows x64: the setup installs silently (`/VERYSILENT /CURRENTUSER`), the installed copy passes `--games-test`, the server runs, and the uninstaller removes everything. The published folder passes `--smoke-test` with the Rust kernels bundled.
- Linux x64 and macOS: packages are produced with executable permissions and the right layout. They still need a run on real Linux and macOS machines.
