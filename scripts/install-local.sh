#!/usr/bin/env bash
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PUBLISH_DIR="$REPO_ROOT/publish/linux-x64"
BIN_DIR="$HOME/.local/bin"
APP_DIR="$HOME/.local/share/applications"
ICON_DIR="$HOME/.local/share/icons/hicolor/scalable/apps"

echo "Publishing EscMark (Native AOT, linux-x64)..."
dotnet publish "$REPO_ROOT/src/EscMark.Linux/EscMark.Linux.csproj" -r linux-x64 -c Release -o "$PUBLISH_DIR"

mkdir -p "$BIN_DIR" "$APP_DIR" "$ICON_DIR"

# Atomic install so updates succeed even if another EscMark window is open.
install -m 755 "$PUBLISH_DIR/escmark" "$BIN_DIR/escmark.new"
mv -f "$BIN_DIR/escmark.new" "$BIN_DIR/escmark"

if [ -f "$REPO_ROOT/packaging/linux/escmark.svg" ]; then
    install -m 644 "$REPO_ROOT/packaging/linux/escmark.svg" "$ICON_DIR/escmark.svg"
fi
for SIZE in 48 128 256 512; do
    if [ -f "$REPO_ROOT/packaging/linux/icons/escmark-${SIZE}.png" ]; then
        install -d -m 755 "$HOME/.local/share/icons/hicolor/${SIZE}x${SIZE}/apps"
        install -m 644 "$REPO_ROOT/packaging/linux/icons/escmark-${SIZE}.png" "$HOME/.local/share/icons/hicolor/${SIZE}x${SIZE}/apps/escmark.png"
    fi
done

cat << EOF > "$APP_DIR/escmark.desktop"
[Desktop Entry]
Type=Application
Name=EscMark
GenericName=Markdown Viewer and Editor
Comment=Fast Native AOT Markdown viewer and editor
Exec=$BIN_DIR/escmark %f
Icon=escmark
Terminal=false
Categories=Utility;TextEditor;Office;
MimeType=text/markdown;text/x-markdown;
StartupWMClass=escmark
EOF

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "$APP_DIR" || true
fi

if command -v xdg-mime >/dev/null 2>&1; then
    xdg-mime default escmark.desktop text/markdown
    xdg-mime default escmark.desktop text/x-markdown
fi

if command -v kbuildsycoca6 >/dev/null 2>&1; then
    kbuildsycoca6 --noincremental >/dev/null 2>&1 || true
fi

echo "Installed: $BIN_DIR/escmark ($(du -h "$BIN_DIR/escmark" | awk '{print $1}'))"
echo "Desktop entry: $APP_DIR/escmark.desktop"
echo "Default handler for text/markdown: $(xdg-mime query default text/markdown 2>/dev/null || echo 'unknown')"
