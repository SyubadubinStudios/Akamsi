#!/bin/sh
# Starts the bundled binary with the bundle's Resources/assets and a per-user data folder.
HERE="$(cd "$(dirname "$0")" && pwd)"
export AKAMSI_ASSETS="$HERE/../Resources/assets"
export AKAMSI_DATA_DIR="${AKAMSI_DATA_DIR:-$HOME/Library/Application Support/Akamsi}"
exec "$HERE/@EXE@" "$@"
