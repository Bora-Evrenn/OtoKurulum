#!/usr/bin/env bash
# OtoKurulum Linux GUI başlatıcı.
# Gerekli tek bağımlılık: python3 + tkinter (Debian/Ubuntu: python3-tk,
# Fedora: python3-tkinter). Eksikse paket yöneticisiyle kurmayı dener.

KOK="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PY="${PYTHON:-python3}"

if ! command -v "$PY" >/dev/null 2>&1; then
  echo "python3 bulunamadı. Kur: sudo apt install python3   (veya: sudo dnf install python3)" >&2
  exit 1
fi

if ! "$PY" -c 'import tkinter' >/dev/null 2>&1; then
  echo "Tkinter eksik; kuruluyor (python3-tk / python3-tkinter)..."
  if command -v apt-get >/dev/null 2>&1; then
    if command -v pkexec >/dev/null 2>&1; then
      pkexec sh -c 'apt-get update -qq && DEBIAN_FRONTEND=noninteractive apt-get install -y python3-tk'
    else
      sudo apt-get update && sudo env DEBIAN_FRONTEND=noninteractive apt-get install -y python3-tk
    fi
  elif command -v dnf >/dev/null 2>&1; then
    if command -v pkexec >/dev/null 2>&1; then
      pkexec sh -c 'dnf install -y python3-tkinter'
    else
      sudo dnf install -y python3-tkinter
    fi
  else
    echo "Paket yöneticisi bulunamadı. python3-tk / python3-tkinter paketini kur." >&2
    exit 1
  fi

  if ! "$PY" -c 'import tkinter' >/dev/null 2>&1; then
    echo "Tkinter hâlâ yüklenemedi. Elle kurup tekrar dene: python3-tk (Debian/Ubuntu) veya python3-tkinter (Fedora)." >&2
    exit 1
  fi
fi

exec "$PY" "$KOK/otokurulum-gui.py" "$@"
