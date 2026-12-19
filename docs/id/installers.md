# Installer dan rilis

*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine*

`deployment/build-installers.sh` menerbitkan Akamsi secara self-contained (tidak perlu memasang .NET) untuk tiap target lalu mengemasnya. Skrip ini berjalan di Windows (Git Bash, atau `deployment\build-installers.ps1`), Linux, dan macOS.

```sh
deployment/build-installers.sh                      # win-x64 linux-x64 osx-x64 osx-arm64
deployment/build-installers.sh win-x64              # satu target saja
```

Hasilnya ada di `artifacts/installers/`:

| Target | Berkas | Dibangun di |
|---|---|---|
| `win-x64` | `Akamsi-<ver>-win-x64-setup.exe` (Inno Setup: per pengguna secara bawaan, menu Start, ikon desktop opsional, uninstaller) dan `Akamsi-<ver>-win-x64-portable.zip` (dengan `install.ps1`/`uninstall.ps1`) | Windows dengan Inno Setup 6 atau 7 untuk setup; zip di mana saja |
| `linux-x64` | `Akamsi-<ver>-linux-x64.tar.gz` (dengan `install.sh`, `uninstall.sh`, entri `.desktop`, dan ikon); `Akamsi-<ver>-x86_64.AppImage` | tar.gz di mana saja; AppImage di Linux dengan `appimagetool` |
| `osx-x64`, `osx-arm64` | `Akamsi-<ver>-osx-<arch>.dmg` berisi **Akamsi.app** (Player, Studio, dan server dalam satu bundle) dan `Akamsi Studio.command`; juga tar.gz | .dmg di macOS (`hdiutil`, `codesign` ad-hoc); tar.gz di mana saja |

Setiap paket berisi `Akamsi` (Player), `AkamsiStudio`, `AkamsiServer`, aset game (tanpa berkas master Blender), `README.txt`, `CREDITS.txt`, dan lisensi.

## Kernel native
Skrip mencoba `cargo build --release --target <triple>` untuk tiap target dan menyertakan `akamsi_native` bila berhasil. Bila tidak bisa (misalnya membangun untuk Linux dari Windows tanpa linker Linux), Akamsi memakai kernel C# yang hasilnya sama.

## Tanda tangan digital
Setup Windows dan aplikasi macOS belum ditandatangani dengan sertifikat komersial. Windows SmartScreen bisa memperingatkan saat pertama dijalankan (More info → Run anyway). Di macOS, klik kanan aplikasi lalu pilih **Open** pada pertama kali, atau jalankan `xattr -dr com.apple.quarantine /Applications/Akamsi.app`. Untuk rilis toko, tandatangani dengan `signtool` (Windows) serta `codesign` dan notarisasi (macOS).

## Server dan platform
`deployment/docker/` berisi Dockerfile untuk server khusus dan API platform, serta file compose yang menjalankan keduanya. Berikan rahasia (`AKAMSI_SERVER_KEY`) saat menjalankan; jangan pernah menanamnya di image.

## Sudah diverifikasi di rilis ini
- Windows x64: setup terpasang tanpa dialog (`/VERYSILENT /CURRENTUSER`), salinan terpasang lulus `--games-test`, server berjalan, dan uninstaller menghapus semuanya. Folder hasil publish lulus `--smoke-test` dengan kernel Rust ikut terbawa.
- Linux x64 dan macOS: paket dihasilkan dengan izin eksekusi dan struktur yang benar. Paket ini masih perlu dijalankan di mesin Linux dan macOS sungguhan.
