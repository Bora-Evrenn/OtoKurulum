#!/usr/bin/env bash
# OtoKurulum GUI'yi kullanıcı uygulama menüsüne ve masaüstüne ekler.
# Yönetici gerekmez; yalnızca ~/.local altına yazar.

set -euo pipefail

KOK="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
VERI="${XDG_DATA_HOME:-$HOME/.local/share}"
UYGULAMA_DIZIN="$VERI/applications"
IKON_DIZIN="$VERI/icons/hicolor/128x128/apps"
IKON="$IKON_DIZIN/otokurulum.png"
GIRDI="$UYGULAMA_DIZIN/otokurulum-gui.desktop"

mkdir -p "$UYGULAMA_DIZIN" "$IKON_DIZIN"

if [[ -f "$KOK/otokurulum.png" ]]; then
  install -m 0644 "$KOK/otokurulum.png" "$IKON"
fi

chmod +x "$KOK/otokurulum-gui.sh" 2>/dev/null || true

cat >"$GIRDI" <<EOF
[Desktop Entry]
Type=Application
Name=OtoKurulum
GenericName=Toplu Uygulama Kurulumu
Comment=Uygulamaları tek tıkla kur (Linux DEB/RPM)
Exec=bash "$KOK/otokurulum-gui.sh"
Icon=$IKON
Terminal=false
Categories=System;PackageManager;Utility;
Keywords=install;kurulum;deb;rpm;otokurulum;
StartupWMClass=OtoKurulum
EOF
chmod +x "$GIRDI"

# Masaüstü kısayolu (varsa)
DESKTOP_DIR="$(command -v xdg-user-dir >/dev/null 2>&1 && xdg-user-dir DESKTOP 2>/dev/null || true)"
[[ -z "$DESKTOP_DIR" || "$DESKTOP_DIR" == "$HOME" ]] && DESKTOP_DIR="$HOME/Desktop"
if [[ -d "$DESKTOP_DIR" ]]; then
  cp -f "$GIRDI" "$DESKTOP_DIR/otokurulum-gui.desktop"
  chmod +x "$DESKTOP_DIR/otokurulum-gui.desktop"
  if command -v gio >/dev/null 2>&1; then
    gio set "$DESKTOP_DIR/otokurulum-gui.desktop" metadata::trusted true 2>/dev/null || true
  fi
fi

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database "$UYGULAMA_DIZIN" >/dev/null 2>&1 || true
fi

echo "OtoKurulum GUI kuruldu:"
echo "  Uygulama menüsü: $GIRDI"
[[ -f "$DESKTOP_DIR/otokurulum-gui.desktop" ]] && echo "  Masaüstü: $DESKTOP_DIR/otokurulum-gui.desktop"
echo "Başlatmak için: bash \"$KOK/otokurulum-gui.sh\""
