#!/usr/bin/env sh
# Removes Akamsi (saves in ~/.local/share/SyubadubinStudios/Akamsi are kept). / Menghapus Akamsi (simpanan tetap ada).
DEST="${XDG_DATA_HOME:-$HOME/.local/share}/akamsi"
APPS="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
rm -f "$HOME/.local/bin/akamsi" "$HOME/.local/bin/akamsi-studio" "$HOME/.local/bin/akamsi-server"
rm -f "$APPS/akamsi.desktop" "$APPS/akamsi-studio.desktop" "${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/512x512/apps/akamsi.png"
rm -rf "$DEST"
echo "Akamsi removed. / Akamsi sudah dihapus."
