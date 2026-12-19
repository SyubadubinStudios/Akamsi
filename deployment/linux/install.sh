#!/usr/bin/env sh
# Akamsi per-user install for Linux: ~/.local/share/akamsi, launchers in ~/.local/bin and menu entries.
# Pasang Akamsi untuk pengguna ini: ~/.local/share/akamsi, peluncur di ~/.local/bin, dan entri menu aplikasi.
set -e
SRC="$(cd "$(dirname "$0")" && pwd)"
DEST="${XDG_DATA_HOME:-$HOME/.local/share}/akamsi"
BIN="$HOME/.local/bin"
APPS="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
ICONS="${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/512x512/apps"
echo "Installing Akamsi to $DEST ..."
mkdir -p "$DEST" "$BIN" "$APPS" "$ICONS"
cp -R "$SRC/." "$DEST/"
chmod +x "$DEST/Akamsi" "$DEST/AkamsiStudio" "$DEST/AkamsiServer" "$DEST/uninstall.sh" 2>/dev/null || true
ln -sf "$DEST/Akamsi" "$BIN/akamsi"
ln -sf "$DEST/AkamsiStudio" "$BIN/akamsi-studio"
ln -sf "$DEST/AkamsiServer" "$BIN/akamsi-server"
cp "$DEST/akamsi.png" "$ICONS/akamsi.png"
for f in akamsi.desktop akamsi-studio.desktop; do
  sed "s|^Exec=.*|Exec=$DEST/$( [ "$f" = akamsi.desktop ] && echo Akamsi || echo AkamsiStudio )|" "$DEST/$f" > "$APPS/$f"
done
command -v update-desktop-database >/dev/null && update-desktop-database "$APPS" >/dev/null 2>&1 || true
echo "Done. Run 'akamsi' or open Akamsi from your app menu. / Selesai. Jalankan 'akamsi' atau buka dari menu aplikasi."
echo "Needs OpenGL 3.3 and the usual X11/Wayland libraries (libGL, libX11, libXrandr, libXi, libXcursor, libasound2)."
