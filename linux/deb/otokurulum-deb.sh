#!/usr/bin/env bash
# OtoKurulum — DEB ailesi (Debian, Ubuntu, Linux Mint, Pop!_OS, Zorin ...)
# Kullanım: ./otokurulum-deb.sh --hepsi | --sec vscode,firefox | --liste | --kuru --hepsi

KOK="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=../ortak.sh
. "$KOK/ortak.sh"

PAKET_AILESI="deb"
APT_GUNCEL=0

apt_kur() {
  if [[ $APT_GUNCEL -eq 0 ]]; then yonetici apt-get update -qq && APT_GUNCEL=1; fi
  yonetici env DEBIAN_FRONTEND=noninteractive apt-get install -y "$@"
}

# Depo eklendikten sonra listeler yenilenmeli.
apt_yenile() { APT_GUNCEL=0; }

yerel_paket_kur() {
  # apt-get, "./" ile verilen yerel .deb dosyasının bağımlılıklarını da kurar.
  local dosya="$1"
  [[ "$dosya" == /* ]] || dosya="./$dosya"
  apt_kur "$dosya"
}

deb_mimari() { dpkg --print-architecture 2>/dev/null || echo amd64; }

aile_hazirla() {
  if [[ $KURU -eq 0 ]] && ! komut_var apt-get; then
    hata "apt-get bulunamadı: bu betik Debian/Ubuntu tabanlı dağıtımlar içindir (RPM için rpm/otokurulum-rpm.sh)."
    return 1
  fi
  local eksik=() k
  for k in curl gpg; do komut_var "$k" || eksik+=("$k"); done
  komut_var xdg-settings || eksik+=(xdg-utils)
  if [[ ${#eksik[@]} -gt 0 ]]; then
    bilgi "Gerekli araçlar kuruluyor: ${eksik[*]}"
    local paketler=()
    for k in "${eksik[@]}"; do
      case "$k" in gpg) paketler+=(gnupg) ;; *) paketler+=("$k") ;; esac
    done
    apt_kur ca-certificates "${paketler[@]}" || return 1
  fi
  yonetici install -d -m 0755 /etc/apt/keyrings
}

# depo_anahtari <adres> <hedef .asc/.gpg> <parmak-izi>...  — indir, doğrula, yerleştir.
depo_anahtari() {
  local adres="$1" hedef="$2"; shift 2
  local gecici="$INDIRME_DIZIN/$(basename "$hedef")"
  local alan; alan=$(printf '%s' "$adres" | sed -E 's#^https://([^/:]+).*#\1#')
  indir "$adres" "$gecici" "$alan" || return 1
  anahtar_dogrula "$gecici" "$@" || return 1
  yonetici install -m 0644 "$gecici" "$hedef"
}

# depo_satiri <dosya> <satır>  — /etc/apt/sources.list.d altına yazar.
depo_satiri() {
  if [[ $KURU -eq 1 ]]; then printf '%s [KURU ] %s <- %s\n' "$(_zaman)" "$1" "$2"; return 0; fi
  printf '%s\n' "$2" | yonetici tee "$1" >/dev/null && apt_yenile
}

# ================================================================ uygulamalar

kur_steam() {
  # Valve'ın resmî paketi (steam-launcher); kendi APT deposunu da ekler.
  local dosya="$INDIRME_DIZIN/steam_latest.deb"
  [[ "$(deb_mimari)" == "amd64" ]] || { hata "Steam yalnızca amd64 için."; return 1; }
  # 32 bit kütüphaneler (oyunlar ve Steam istemcisi için)
  dpkg --print-foreign-architectures 2>/dev/null | grep -qx i386 || { yonetici dpkg --add-architecture i386 && apt_yenile; }
  indir "https://repo.steampowered.com/steam/archive/stable/steam_latest.deb" "$dosya" steampowered.com || return 1
  yerel_paket_kur "$dosya" || return 1
  calistir rm -f "$dosya"
}

kur_vscode() {
  depo_anahtari https://packages.microsoft.com/keys/microsoft.asc /etc/apt/keyrings/packages.microsoft.asc \
    BC528686B50D79E339D3721CEB3E94ADBE1229CF || return 1
  depo_satiri /etc/apt/sources.list.d/vscode.list \
    "deb [arch=amd64,arm64,armhf signed-by=/etc/apt/keyrings/packages.microsoft.asc] https://packages.microsoft.com/repos/code stable main"
  apt_kur code
}

kur_firefox() {
  # Mozilla'nın resmî APT deposu (firefox-devedition paketi).
  depo_anahtari https://packages.mozilla.org/apt/repo-signing-key.gpg /etc/apt/keyrings/packages.mozilla.org.asc \
    35BAA0B33E9EB396F59CA838C0BA5CE6DC6315A3 || return 1
  depo_satiri /etc/apt/sources.list.d/mozilla.list \
    "deb [signed-by=/etc/apt/keyrings/packages.mozilla.org.asc] https://packages.mozilla.org/apt mozilla main"
  apt_kur firefox-devedition || return 1
  # Türkçe dil paketi (varsa)
  if [[ "${LANG:-}" == tr* ]]; then apt_kur firefox-devedition-l10n-tr >/dev/null 2>&1 || true; fi
}

github_deb_kur() {
  local depo="$1" onek="$2" son="$3" bilgi_ adres ozet dosya
  bilgi_=$(github_varlik "$depo" "$onek" "$son") || { hata "GitHub'da uygun .deb bulunamadı ($depo)."; return 1; }
  read -r adres ozet <<<"$bilgi_"
  bilgi "GitHub'dan en son sürüm bulundu: $(basename "$adres")"
  dosya="$INDIRME_DIZIN/$(basename "$adres")"
  indir "$adres" "$dosya" github.com githubusercontent.com || return 1
  sha256_dogrula "$dosya" "$ozet" || return 1
  yerel_paket_kur "$dosya" || return 1
  calistir rm -f "$dosya"
}

kur_opencode() {
  case "$(deb_mimari)" in
    amd64) github_deb_kur anomalyco/opencode "v" "opencode-desktop-linux-amd64.deb" ;;
    arm64) github_deb_kur anomalyco/opencode "v" "opencode-desktop-linux-arm64.deb" ;;
    *) hata "OpenCode için bu mimaride paket yok."; return 1 ;;
  esac
}

kur_cline() {
  case "$(deb_mimari)" in
    amd64) github_deb_kur cline/cline "desktop-v" "_amd64.deb" ;;
    arm64) github_deb_kur cline/cline "desktop-v" "_arm64.deb" ;;
    *) hata "Cline için bu mimaride paket yok."; return 1 ;;
  esac
}

kur_antigravity() { kur_antigravity_ortak; }

kur_claudecode() { kur_claudecode_ortak; }

kur_claude() {
  # Claude Desktop Linux (beta): Anthropic'in resmî APT deposu.
  depo_anahtari https://downloads.claude.ai/claude-desktop/key.asc \
    /usr/share/keyrings/claude-desktop-archive-keyring.asc \
    31DDDE24DDFAB679F42D7BD2BAA929FF1A7ECACE || return 1
  depo_satiri /etc/apt/sources.list.d/claude-desktop.list \
    "deb [arch=amd64,arm64 signed-by=/usr/share/keyrings/claude-desktop-archive-keyring.asc] https://downloads.claude.ai/claude-desktop/apt/stable stable main"
  apt_kur claude-desktop
}

kur_discord() {
  local dosya="$INDIRME_DIZIN/discord.deb"
  [[ "$(deb_mimari)" == "amd64" ]] || { hata "Discord yalnızca amd64 için."; return 1; }
  indir "https://discord.com/api/download?platform=linux&format=deb" "$dosya" \
    discord.com discordapp.net discordapp.com || return 1
  yerel_paket_kur "$dosya" || return 1
  calistir rm -f "$dosya"
}

kur_nvidia() {
  # Linux'ta NVIDIA App yok; karşılığı sürücü kurulumudur.
  if ! nvidia_var_mi; then
    bilgi "NVIDIA ekran kartı bulunamadı; sürücü kurulumu atlandı."; return 2
  fi
  if komut_var nvidia-smi; then bilgi "NVIDIA sürücüsü zaten kurulu."; return 0; fi
  if komut_var ubuntu-drivers; then
    yonetici ubuntu-drivers install || return 1
  else
    # Debian: non-free deposu etkin olmalı.
    apt_kur nvidia-driver firmware-misc-nonfree || {
      hata "Debian'da 'contrib non-free non-free-firmware' bileşenlerini etkinleştirip tekrar dene."; return 1; }
  fi
  uyari "NVIDIA sürücüsünün etkinleşmesi için bilgisayarı yeniden başlat."
}

kur_chrome() {
  # Google Chrome: resmî Google APT deposu; anahtar parmak iziyle doğrulanır.
  [[ "$(deb_mimari)" == "amd64" ]] || { hata "Google Chrome yalnızca amd64 için."; return 1; }
  depo_anahtari https://dl.google.com/linux/linux_signing_key.pub /etc/apt/keyrings/google-chrome.asc \
    EB4C1BFD4F042F6DDDCCEC917721F63BD38B4796 || return 1
  depo_satiri /etc/apt/sources.list.d/google-chrome.list \
    "deb [arch=amd64 signed-by=/etc/apt/keyrings/google-chrome.asc] https://dl.google.com/linux/chrome/deb/ stable main"
  apt_kur google-chrome-stable
}

kur_lact() {
  # LACT: ekran kartı kontrol arayüzü (AMD/NVIDIA/Intel).
  # Yalnızca amd64; Debian 13+ / Ubuntu 24.04+ (gtk4.14). Paket GitHub sürümünden gelir.
  local asset=""
  [[ "$(deb_mimari)" == "amd64" ]] || { hata "LACT yalnızca amd64 için paketleniyor."; return 1; }
  if ! gpu_var_mi; then
    bilgi "Ekran kartı bulunamadı; LACT kurulumu atlandı."; return 2
  fi
  if [[ -r /etc/os-release ]]; then . /etc/os-release; fi
  case "${ID:-}" in
    ubuntu)
      if surum_ge "${VERSION_ID:-0}" 26.04; then asset="ubuntu-2604.deb"
      elif surum_ge "${VERSION_ID:-0}" 24.04; then asset="ubuntu-2404.deb"
      else hata "LACT Ubuntu 24.04+ (gtk4.14) gerektirir; bu sürüm: ${VERSION_ID:-bilinmiyor}."; return 1; fi ;;
    debian)
      surum_ge "${VERSION_ID:-0}" 13 || { hata "LACT Debian 13+ gerektirir; bu sürüm: ${VERSION_ID:-bilinmiyor}."; return 1; }
      asset="debian-13.deb" ;;
    *)
      # Ubuntu/Debian türevleri (Mint, Pop!_OS ...): kod adına göre seç.
      case "${UBUNTU_CODENAME:-}" in
        resolute) asset="ubuntu-2604.deb" ;;
        noble)    asset="ubuntu-2404.deb" ;;
        *) hata "LACT için dağıtım tanınamadı (Ubuntu 24.04+ veya Debian 13+ gerekir)."; return 1 ;;
      esac ;;
  esac
  github_deb_kur ilya-zlobintsev/LACT "v" "$asset" || return 1
  yonetici systemctl enable --now lactd 2>/dev/null ||
    uyari "lactd servisi başlatılamadı; 'sudo systemctl enable --now lactd' ile başlat."
}

ana "$@"
