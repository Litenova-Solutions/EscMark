#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BIN_DIR="${XDG_BIN_HOME:-$HOME/.local/bin}"
APP_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
ICON_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/scalable/apps"

mkdir -p "$BIN_DIR" "$APP_DIR" "$ICON_DIR"

# Atomic install so updates succeed even if another EscMark window is running.
install -m 755 "$SCRIPT_DIR/escmark" "$BIN_DIR/escmark.new"
mv -f "$BIN_DIR/escmark.new" "$BIN_DIR/escmark"

if [ -f "$SCRIPT_DIR/escmark.svg" ]; then
  install -m 644 "$SCRIPT_DIR/escmark.svg" "$ICON_DIR/escmark.svg"
fi
for SIZE in 48 128 256 512; do
  if [ -f "$SCRIPT_DIR/icons/escmark-${SIZE}.png" ]; then
    install -d -m 755 "${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/${SIZE}x${SIZE}/apps"
    install -m 644 "$SCRIPT_DIR/icons/escmark-${SIZE}.png" "${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/${SIZE}x${SIZE}/apps/escmark.png"
  fi
done

sed "s|^Exec=escmark %f|Exec=$BIN_DIR/escmark %f|" "$SCRIPT_DIR/escmark.desktop" > "$APP_DIR/escmark.desktop"

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database "$APP_DIR" || true
fi

if command -v gtk-update-icon-cache >/dev/null 2>&1; then
  gtk-update-icon-cache -f -t "${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor" >/dev/null 2>&1 || true
fi

if command -v xdg-mime >/dev/null 2>&1; then
  xdg-mime default escmark.desktop text/markdown || true
  xdg-mime default escmark.desktop text/x-markdown || true
fi

if command -v kbuildsycoca6 >/dev/null 2>&1; then
  kbuildsycoca6 --noincremental >/dev/null 2>&1 || true
fi

echo "Installed EscMark to $BIN_DIR/escmark"
echo "Desktop entry: $APP_DIR/escmark.desktop"
