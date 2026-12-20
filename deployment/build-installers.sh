#!/usr/bin/env bash
# Akamsi: build self-contained releases and installers for each target platform.
# Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios.
#
# Usage:  deployment/build-installers.sh [rid ...]
#         rids: win-x64 linux-x64 osx-x64 osx-arm64   (default: all four)
# Runs on Windows (Git Bash), Linux and macOS. Each platform packages what its tools allow:
#   win-x64    Inno Setup installer (ISCC on PATH, in Program Files or %LOCALAPPDATA%\Programs) + portable zip
#   linux-x64  tar.gz with a per-user install.sh and .desktop entries; AppImage when appimagetool is available
#   osx-*      Akamsi.app (Player + Studio + server) in a tar.gz; .dmg when built on macOS (hdiutil)
# Output: artifacts/installers/
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEPLOY="$ROOT/deployment"
OUT="$ROOT/artifacts"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/Directory.Build.props" | head -1)"
RIDS=("$@")
[ ${#RIDS[@]} -eq 0 ] && RIDS=(win-x64 linux-x64 osx-x64 osx-arm64)
APPS=(src/Akamsi.Player/Akamsi.Player.csproj src/Akamsi.Studio/Akamsi.Studio.csproj src/Akamsi.Server/Akamsi.Server.csproj)

log() { printf '\033[1;33m[akamsi]\033[0m %s\n' "$*"; }
mkdir -p "$OUT/installers"

rust_triple() {
  case "$1" in
    win-x64) echo x86_64-pc-windows-msvc ;; linux-x64) echo x86_64-unknown-linux-gnu ;;
    osx-x64) echo x86_64-apple-darwin ;; osx-arm64) echo aarch64-apple-darwin ;;
  esac
}

# Try to build the Rust kernels for the target. Failure is fine: Akamsi falls back to the C# kernels.
build_native() {
  local triple; triple="$(rust_triple "$1")"
  command -v cargo >/dev/null || return 0
  ( cd "$ROOT/native/akamsi-native" && cargo build --release --target "$triple" >/dev/null 2>&1 ) \
    && log "native kernels built for $triple" || log "native kernels skipped for $triple (C# fallback)"
}

publish() {
  local rid="$1" dir="$OUT/publish/$1/Akamsi"
  rm -rf "$dir"; mkdir -p "$dir"
  build_native "$rid"
  for app in "${APPS[@]}"; do
    log "publish $(basename "$app" .csproj) → $rid"
    dotnet publish "$ROOT/$app" -c Release -r "$rid" --self-contained true -o "$dir" --nologo -v q \
      -p:DebugType=None -p:DebugSymbols=false -p:AkamsiSkipNative=true -p:SatelliteResourceLanguages=en
  done
  # assets (Blender master files and raw Rodin downloads stay local; the game loads baked .akmesh and optimized rodin_*.glb)
  mkdir -p "$dir/assets"
  (cd "$ROOT/assets" && tar --exclude='*.blend' --exclude='*.blend1' --exclude='models/rodin_raw' -cf - .) | (cd "$dir/assets" && tar -xf -)
  cp "$ROOT/LICENSE" "$dir/LICENSE.txt" 2>/dev/null || true
  cp "$DEPLOY/common/CREDITS.txt" "$dir/CREDITS.txt"
  cp "$DEPLOY/common/README-INSTALL.txt" "$dir/README.txt"
}

package_windows() {
  local rid="$1" dir="$OUT/publish/$1/Akamsi"
  cp "$DEPLOY/windows/install.ps1" "$DEPLOY/windows/uninstall.ps1" "$dir/"
  local zipf="$OUT/installers/Akamsi-$VERSION-$rid-portable.zip"; rm -f "$zipf"
  case "$(uname -s)" in
    MINGW*|MSYS*|CYGWIN*) powershell -NoProfile -Command "Compress-Archive -Path '$(cygpath -w "$dir")' -DestinationPath '$(cygpath -w "$zipf")' -CompressionLevel Optimal -Force" ;;
    *) (cd "$OUT/publish/$rid" && zip -qr "$zipf" Akamsi) ;;
  esac
  log "portable zip: artifacts/installers/Akamsi-$VERSION-$rid-portable.zip"
  local iscc=""
  for c in "$(command -v ISCC.exe 2>/dev/null || true)" "$(command -v iscc 2>/dev/null || true)" \
           "${LOCALAPPDATA:-}/Programs/InnoSetup7/ISCC.exe" "${LOCALAPPDATA:-}/Programs/Inno Setup 6/ISCC.exe" \
           "/c/Program Files (x86)/Inno Setup 6/ISCC.exe" "/c/Program Files/Inno Setup 7/ISCC.exe"; do
    [ -n "$c" ] && [ -f "$c" ] && iscc="$c" && break
  done
  if [ -n "$iscc" ]; then
    local w; w() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
    MSYS2_ARG_CONV_EXCL='*' "$iscc" /Q "/DAppVersion=$VERSION" "/DSourceDir=$(w "$dir")" "/DOutputDir=$(w "$OUT/installers")" "/DRepoRoot=$(w "$ROOT")" "$(w "$DEPLOY/windows/Akamsi.iss")"
    log "setup: artifacts/installers/Akamsi-$VERSION-$rid-setup.exe"
  else
    log "Inno Setup not found: skipped the setup.exe (the portable zip includes install.ps1)"
  fi
}

package_linux() {
  local rid="$1" dir="$OUT/publish/$1/Akamsi"
  cp "$DEPLOY/linux/install.sh" "$DEPLOY/linux/uninstall.sh" "$dir/"
  cp "$DEPLOY/linux/"*.desktop "$dir/"
  cp "$ROOT/assets/branding/akamsi.png" "$dir/akamsi.png"
  local tgz="$OUT/installers/Akamsi-$VERSION-$rid.tar.gz"
  (cd "$OUT/publish/$rid" && tar --owner=0 --group=0 --mode='u+rwX,go+rX' -czf "$tgz" Akamsi)
  # mark the binaries and scripts executable inside the archive even when built on Windows
  if [ "$(uname -s)" != "Linux" ]; then
    local tmp; tmp="$(mktemp -d)"; (cd "$tmp" && tar -xzf "$tgz")
    (cd "$tmp" && tar --owner=0 --group=0 --mode='a+rx,u+w' -czf "$tgz" Akamsi); rm -rf "$tmp"
  else
    chmod +x "$dir/Akamsi" "$dir/AkamsiStudio" "$dir/AkamsiServer" "$dir/install.sh" "$dir/uninstall.sh"
    (cd "$OUT/publish/$rid" && tar --owner=0 --group=0 -czf "$tgz" Akamsi)
  fi
  log "linux: artifacts/installers/Akamsi-$VERSION-$rid.tar.gz"
  if command -v appimagetool >/dev/null && [ "$(uname -s)" = "Linux" ]; then
    local appdir="$OUT/publish/$rid/Akamsi.AppDir"; rm -rf "$appdir"; mkdir -p "$appdir/usr/lib"
    cp -r "$dir" "$appdir/usr/lib/akamsi"
    cp "$DEPLOY/linux/AppRun" "$appdir/AppRun"; chmod +x "$appdir/AppRun"
    cp "$DEPLOY/linux/akamsi.desktop" "$appdir/akamsi.desktop"; cp "$ROOT/assets/branding/akamsi.png" "$appdir/akamsi.png"
    ARCH=x86_64 appimagetool "$appdir" "$OUT/installers/Akamsi-$VERSION-x86_64.AppImage" >/dev/null
    log "linux: artifacts/installers/Akamsi-$VERSION-x86_64.AppImage"
  fi
}

make_app() { # make_app <publish dir> <bundle path> <bundle name> <executable> <bundle id>
  local src="$1" app="$2" name="$3" exe="$4" id="$5"
  mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  cp -R "$src/." "$app/Contents/MacOS/"
  mv "$app/Contents/MacOS/assets" "$app/Contents/Resources/assets"
  cp "$ROOT/assets/branding/akamsi.icns" "$app/Contents/Resources/akamsi.icns"
  sed -e "s/@NAME@/$name/g" -e "s/@EXE@/launch-$exe/g" -e "s/@ID@/$id/g" -e "s/@VERSION@/$VERSION/g" "$DEPLOY/macos/Info.plist" > "$app/Contents/Info.plist"
  sed -e "s/@EXE@/$exe/g" "$DEPLOY/macos/launcher.sh" > "$app/Contents/MacOS/launch-$exe"
  chmod +x "$app/Contents/MacOS/launch-$exe" "$app/Contents/MacOS/$exe" 2>/dev/null || true
}

package_macos() {
  local rid="$1" dir="$OUT/publish/$1/Akamsi" stage="$OUT/publish/$1/dmg"
  rm -rf "$stage"; mkdir -p "$stage"
  make_app "$dir" "$stage/Akamsi.app" "Akamsi" "Akamsi" "studio.syubadubin.akamsi"
  # one bundle holds Player, Studio and the server; Studio opens from the launcher's Studio tab
  cat > "$stage/Akamsi Studio.command" <<'CMD'
#!/bin/sh
exec "/Applications/Akamsi.app/Contents/MacOS/launch-AkamsiStudio" "$@"
CMD
  sed -e "s/@EXE@/AkamsiStudio/g" "$DEPLOY/macos/launcher.sh" > "$stage/Akamsi.app/Contents/MacOS/launch-AkamsiStudio"
  chmod +x "$stage/Akamsi Studio.command" "$stage/Akamsi.app/Contents/MacOS/launch-AkamsiStudio"
  cp "$DEPLOY/common/README-INSTALL.txt" "$stage/README.txt"; cp "$DEPLOY/common/CREDITS.txt" "$stage/CREDITS.txt"
  local tgz="$OUT/installers/Akamsi-$VERSION-$rid.tar.gz"
  if [ "$(uname -s)" = "Darwin" ]; then
    (cd "$stage" && tar -czf "$tgz" .)
    ln -sf /Applications "$stage/Applications"
    command -v codesign >/dev/null && codesign --force --deep --sign - "$stage/Akamsi.app" || true
    hdiutil create -volname "Akamsi $VERSION" -srcfolder "$stage" -ov -format UDZO "$OUT/installers/Akamsi-$VERSION-$rid.dmg" >/dev/null
    log "macOS: artifacts/installers/Akamsi-$VERSION-$rid.dmg"
  else
    (cd "$stage" && tar --owner=0 --group=0 --mode='a+rx,u+w' -czf "$tgz" .)
    log "macOS .dmg needs hdiutil: run this script on a Mac for the disk image"
  fi
  log "macOS: artifacts/installers/Akamsi-$VERSION-$rid.tar.gz"
}

log "Akamsi $VERSION → ${RIDS[*]}"
for rid in "${RIDS[@]}"; do
  publish "$rid"
  case "$rid" in
    win-*) package_windows "$rid" ;;
    linux-*) package_linux "$rid" ;;
    osx-*) package_macos "$rid" ;;
    *) log "unknown rid $rid" ;;
  esac
done
log "done:"; ls -lh "$OUT/installers"
