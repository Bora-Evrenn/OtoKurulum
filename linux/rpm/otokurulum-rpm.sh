#!/usr/bin/env bash
# OtoKurulum — RPM ailesi (Fedora, RHEL/Rocky/Alma, Nobara ...)
# Kullanım: ./otokurulum-rpm.sh --hepsi | --sec vscode,firefox | --liste | --kuru --hepsi

KOK="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=../ortak.sh
. "$KOK/ortak.sh"

PAKET_AILESI="rpm"

dnf_kur() { yonetici dnf install -y "$@"; }

yerel_paket_kur() {
  local dosya="$1"
  [[ "$dosya" == /* ]] || dosya="./$dosya"
  dnf_kur "$dosya"
}

fedora_mu() { [[ -r /etc/os-release ]] && grep -qE '^ID=("?)fedora' /etc/os-release; }

aile_hazirla() {
  if [[ $KURU -eq 0 ]] && ! komut_var dnf; then
    hata "dnf bulunamadı: bu betik Fedora/RHEL tabanlı dağıtımlar içindir (DEB için deb/otokurulum-deb.sh)."
    return 1
  fi
  local eksik=() k
  for k in curl gpg; do komut_var "$k" || eksik+=("$k"); done
  komut_var xdg-settings || eksik+=(xdg-utils)
  if [[ ${#eksik[@]} -gt 0 ]]; then
    bilgi "Gerekli araçlar kuruluyor: ${eksik[*]}"
    local paketler=()
    for k in "${eksik[@]}"; do
      case "$k" in gpg) paketler+=(gnupg2) ;; *) paketler+=("$k") ;; esac
    done
    dnf_kur "${paketler[@]}" || return 1
  fi
}

# depo_dosyasi <ad> <içerik>  — /etc/yum.repos.d/<ad>.repo yazar.
depo_dosyasi() {
  if [[ $KURU -eq 1 ]]; then printf '%s [KURU ] /etc/yum.repos.d/%s.repo yaz\n' "$(_zaman)" "$1"; return 0; fi
  printf '%s\n' "$2" | yonetici tee "/etc/yum.repos.d/$1.repo" >/dev/null
}

# rpm_anahtari <adres> <parmak-izi>...  — indir, parmak izini doğrula, rpm'e içe aktar.
rpm_anahtari() {
  local adres="$1"; shift
  local gecici="$INDIRME_DIZIN/$(basename "$adres").anahtar"
  local alan; alan=$(printf '%s' "$adres" | sed -E 's#^https://([^/:]+).*#\1#')
  indir "$adres" "$gecici" "$alan" || return 1
  anahtar_dogrula "$gecici" "$@" || return 1
  yonetici rpm --import "$gecici"
}

# RPM Fusion (free + nonfree): Steam, Discord ve NVIDIA sürücüsü buradan gelir.
RPMFUSION_HAZIR=0
rpmfusion_etkinlestir() {
  [[ $RPMFUSION_HAZIR -eq 1 ]] && return 0
  if rpm -q rpmfusion-nonfree-release >/dev/null 2>&1; then RPMFUSION_HAZIR=1; return 0; fi
  if ! fedora_mu; then
    hata "RPM Fusion otomatik etkinleştirme yalnızca Fedora için tanımlı (RHEL'de önce EPEL gerekir)."
    return 1
  fi
  local s; s=$(rpm -E %fedora)
  bilgi "RPM Fusion (free + nonfree) etkinleştiriliyor (Fedora $s)."
  dnf_kur "https://mirrors.rpmfusion.org/free/fedora/rpmfusion-free-release-$s.noarch.rpm" \
          "https://mirrors.rpmfusion.org/nonfree/fedora/rpmfusion-nonfree-release-$s.noarch.rpm" || return 1
  RPMFUSION_HAZIR=1
}

# ================================================================ uygulamalar

kur_steam() {
  rpmfusion_etkinlestir || return 1
  dnf_kur steam
}

kur_vscode() {
  rpm_anahtari https://packages.microsoft.com/keys/microsoft.asc BC528686B50D79E339D3721CEB3E94ADBE1229CF || return 1
  depo_dosyasi vscode "[code]
name=Visual Studio Code
baseurl=https://packages.microsoft.com/yumrepos/vscode
enabled=1
autorefresh=1
type=rpm-md
gpgcheck=1
gpgkey=https://packages.microsoft.com/keys/microsoft.asc"
  dnf_kur code
}

kur_firefox() {
  # Mozilla'nın resmî RPM deposu. Depo meta verisi 35BA... anahtarıyla, paketler RSA ile imzalı.
  rpm_anahtari https://packages.mozilla.org/rpm/firefox/signing-key.gpg 14F26682D0916CDD81E37B6D61B7B526D98F0353 || return 1
  rpm_anahtari https://packages.mozilla.org/apt/repo-signing-key.gpg 35BAA0B33E9EB396F59CA838C0BA5CE6DC6315A3 || return 1
  depo_dosyasi mozilla "[mozilla]
name=Mozilla Packages
baseurl=https://packages.mozilla.org/rpm/firefox
enabled=1
repo_gpgcheck=1
gpgcheck=1
gpgkey=https://packages.mozilla.org/rpm/firefox/signing-key.gpg https://packages.mozilla.org/apt/repo-signing-key.gpg"
  dnf_kur firefox-devedition || return 1
  if [[ "${LANG:-}" == tr* ]]; then dnf_kur firefox-devedition-l10n-tr >/dev/null 2>&1 || true; fi
}

github_rpm_kur() {
  local depo="$1" onek="$2" son="$3" bilgi_ adres ozet dosya
  bilgi_=$(github_varlik "$depo" "$onek" "$son") || { hata "GitHub'da uygun .rpm bulunamadı ($depo)."; return 1; }
  read -r adres ozet <<<"$bilgi_"
  bilgi "GitHub'dan en son sürüm bulundu: $(basename "$adres")"
  dosya="$INDIRME_DIZIN/$(basename "$adres")"
  indir "$adres" "$dosya" github.com githubusercontent.com || return 1
  sha256_dogrula "$dosya" "$ozet" || return 1
  yerel_paket_kur "$dosya" || return 1
  calistir rm -f "$dosya"
}

kur_opencode() {
  case "$(uname -m)" in
    x86_64)  github_rpm_kur anomalyco/opencode "v" "opencode-desktop-linux-x86_64.rpm" ;;
    aarch64) github_rpm_kur anomalyco/opencode "v" "opencode-desktop-linux-aarch64.rpm" ;;
    *) hata "OpenCode için bu mimaride paket yok."; return 1 ;;
  esac
}

kur_cline() {
  case "$(uname -m)" in
    x86_64)  github_rpm_kur cline/cline "desktop-v" "_x86_64.rpm" ;;
    aarch64) github_rpm_kur cline/cline "desktop-v" "_aarch64.rpm" ;;
    *) hata "Cline için bu mimaride paket yok."; return 1 ;;
  esac
}

kur_antigravity() { kur_antigravity_ortak; }

kur_claudecode() { kur_claudecode_ortak; }

kur_claude() {
  # Anthropic, Claude Desktop'ı Linux'ta yalnızca Debian/Ubuntu için yayınlıyor.
  uyari "Claude Desktop'ın Fedora/RHEL sürümü yok (yalnızca Debian/Ubuntu beta). Atlandı;" \
        "aynı ajan için 'claudecode' (Claude Code CLI) kurulabilir."
  return 2
}

kur_discord() {
  rpmfusion_etkinlestir || return 1
  dnf_kur discord
}

kur_nvidia() {
  if ! nvidia_var_mi; then
    bilgi "NVIDIA ekran kartı bulunamadı; sürücü kurulumu atlandı."; return 2
  fi
  if komut_var nvidia-smi; then bilgi "NVIDIA sürücüsü zaten kurulu."; return 0; fi
  rpmfusion_etkinlestir || return 1
  dnf_kur akmod-nvidia xorg-x11-drv-nvidia-cuda || return 1
  uyari "Çekirdek modülü arka planda derleniyor; birkaç dakika bekleyip bilgisayarı yeniden başlat."
}

kur_chrome() {
  # Google Chrome: resmî Google RPM deposu; anahtar parmak iziyle doğrulanır.
  [[ "$(uname -m)" == "x86_64" ]] || { hata "Google Chrome yalnızca x86_64 için."; return 1; }
  rpm_anahtari https://dl.google.com/linux/linux_signing_key.pub \
    EB4C1BFD4F042F6DDDCCEC917721F63BD38B4796 || return 1
  depo_dosyasi google-chrome "[google-chrome]
name=Google Chrome
baseurl=https://dl.google.com/linux/chrome/rpm/stable/x86_64
enabled=1
autorefresh=1
type=rpm-md
gpgcheck=1
gpgkey=https://dl.google.com/linux/linux_signing_key.pub"
  dnf_kur google-chrome-stable
}

kur_lact() {
  # LACT: ekran kartı kontrol arayüzü (AMD/NVIDIA/Intel).
  if ! gpu_var_mi; then
    bilgi "Ekran kartı bulunamadı; LACT kurulumu atlandı."; return 2
  fi
  if ! fedora_mu; then
    hata "LACT RPM kurulumu yalnızca Fedora için tanımlı (RHEL'de yalnızca headless paket var)."; return 2
  fi
  # Projenin resmî önerdiği Fedora yolu: Copr deposu.
  if ! rpm -q dnf-plugins-core >/dev/null 2>&1; then
    dnf_kur dnf-plugins-core || return 1
  fi
  yonetici dnf copr enable -y ilyaz/LACT || return 1
  dnf_kur lact || return 1
  yonetici systemctl enable --now lactd 2>/dev/null ||
    uyari "lactd servisi başlatılamadı; 'sudo systemctl enable --now lactd' ile başlat."
}

ana "$@"
