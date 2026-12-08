#!/usr/bin/env bash
# OtoKurulum (Linux) — DEB ve RPM betiklerinin ortak kütüphanesi.
#
# Windows sürümündeki davranışın Linux karşılığı:
#   * güvenli indirme: yalnızca HTTPS, yönlendirme sonrası alan adı beyaz listesi,
#     SHA-256 (sabit veya GitHub/üretici yayınladığı) doğrulaması,
#   * depo anahtarları parmak iziyle doğrulanır,
#   * kurulum sonrası: masaüstü kısayolu, dock/görev çubuğuna sabitleme (GNOME),
#     Firefox Developer Edition'ı varsayılan tarayıcı yapma.
#
# Bu dosya tek başına çalıştırılmaz; deb/otokurulum-deb.sh veya rpm/otokurulum-rpm.sh
# tarafından "source" edilir. Aile betiği şunları tanımlar:
#   PAKET_AILESI ("deb" | "rpm"), aile_hazirla, yerel_paket_kur <dosya>,
#   paket_kurulu_mu <paket>, ve her uygulama için kur_<anahtar> işlevi.

set -o pipefail

OTO_SURUM="1.0"
KURU=0             # --kuru: hiçbir şeyi değiştirme, yalnızca ne yapılacağını yaz
KISAYOL=1          # --kisayolsuz
SABITLE=1          # --sabitlemesiz
VARSAYILAN=1       # --varsayilan-yok
GUNLUK_DIZIN="${XDG_STATE_HOME:-$HOME/.local/state}/otokurulum"
GUNLUK="$GUNLUK_DIZIN/otokurulum.log"
INDIRME_DIZIN="${TMPDIR:-/tmp}/otokurulum-$(id -u 2>/dev/null || echo 0)"

# ------------------------------------------------------------------ katalog
# Windows kataloğuyla aynı anahtarlar ve sıra.
ANAHTARLAR=(steam vscode firefox opencode cline antigravity claudecode claude discord nvidia chrome lact)

declare -A AD=(
  [steam]="Steam"
  [vscode]="Visual Studio Code"
  [firefox]="Firefox Developer Edition"
  [opencode]="OpenCode GUI"
  [cline]="Cline GUI"
  [antigravity]="Antigravity GUI"
  [claudecode]="Claude Code"
  [claude]="Claude Desktop"
  [discord]="Discord"
  [nvidia]="NVIDIA sürücüsü"
  [chrome]="Google Chrome"
  [lact]="LACT"
)

declare -A ACIKLAMA=(
  [steam]="Oyun mağazası ve kütüphane yöneticisi"
  [vscode]="Kod editörü (Microsoft deposu)"
  [firefox]="Web geliştiricileri için Firefox (Mozilla deposu)"
  [opencode]="Açık kaynak AI kodlama ajanı — masaüstü sürümü"
  [cline]="Cline kodlama ajanının masaüstü uygulaması"
  [antigravity]="Google'ın AI ajan masaüstü uygulaması (Antigravity 2.0)"
  [claudecode]="Anthropic'in terminal tabanlı AI kodlama ajanı (CLI)"
  [claude]="Claude'un resmî masaüstü uygulaması (Linux beta)"
  [discord]="Sohbet, topluluk ve sesli görüşme"
  [nvidia]="NVIDIA ekran kartı sürücüsü (Linux'ta NVIDIA App yok)"
  [chrome]="Google'ın web tarayıcısı (resmî Google deposu)"
  [lact]="AMD/NVIDIA/Intel ekran kartı kontrol ve izleme aracı"
)

# .desktop dosyasındaki Name= alanı için kalıp (Windows'taki Başlat menüsü araması gibi).
declare -A MASAUSTU_ADI=(
  [steam]="^Steam$"
  [vscode]="^Visual Studio Code$"
  [firefox]="^Firefox Developer Edition$"
  [opencode]="^OpenCode"
  [cline]="^Cline$"
  [antigravity]="^Antigravity$"
  [claude]="^Claude$"
  [discord]="^Discord$"
  [chrome]="^Google Chrome$"
  [lact]="^LACT$"
)

# Kurulu sayılmak için yeterli komut veya dosya (boşlukla ayrılmış).
declare -A DENETIM=(
  [steam]="steam"
  [vscode]="code"
  [firefox]="firefox-devedition /usr/lib/firefox-devedition/firefox /opt/firefox-devedition/firefox"
  [opencode]=""
  [cline]=""
  [antigravity]="/opt/antigravity/antigravity"
  [claudecode]="$HOME/.local/bin/claude claude"
  [claude]="claude-desktop"
  [discord]="discord /usr/share/discord/Discord"
  [nvidia]="nvidia-smi"
  [chrome]="google-chrome google-chrome-stable /opt/google/chrome/chrome"
  [lact]="lact /usr/bin/lact /usr/bin/lactd"
)

# Kısayol/sabitleme yapılmayacaklar (komut satırı araçları, sürücüler).
declare -A KISAYOL_YOK=([claudecode]=1 [nvidia]=1)

# ------------------------------------------------------------------ günlük
_zaman() { date '+%Y-%m-%d %H:%M:%S'; }
_yaz() {
  local satir; satir="$(_zaman) [$1] $2"
  printf '%s\n' "$satir"
  if [[ $KURU -eq 0 ]]; then
    mkdir -p "$GUNLUK_DIZIN" 2>/dev/null && printf '%s\n' "$satir" >>"$GUNLUK" 2>/dev/null
  fi
}
bilgi()  { _yaz "BILGI" "$*"; }
uyari()  { _yaz "UYARI" "$*"; }
hata()   { _yaz "HATA " "$*"; }
baslik() { _yaz "=====" "$*"; }

# Sistemi değiştiren her komut buradan geçer; --kuru kipinde yalnızca yazılır.
calistir() {
  if [[ $KURU -eq 1 ]]; then
    printf '%s [KURU ] %s\n' "$(_zaman)" "$*"
    return 0
  fi
  "$@"
}

# root olarak çalıştır (kendimiz root değilsek sudo ile).
# GUI, SUDO_ASKPASS tanımlıysa parola için grafik pencere kullanır (sudo -A).
yonetici() {
  if [[ $EUID -eq 0 ]]; then
    calistir "$@"
  elif [[ -n "${SUDO_ASKPASS:-}" ]]; then
    calistir sudo -A "$@"
  else
    calistir sudo "$@"
  fi
}

komut_var() { command -v "$1" >/dev/null 2>&1; }

# ------------------------------------------------------------ güvenli indirme

# Alan adı izinli listede mi? (alt alan adları dahil)
alan_guvenilir_mi() {
  local alan="${1,,}" iz
  shift
  for iz in "$@"; do
    iz="${iz,,}"
    [[ "$alan" == "$iz" || "$alan" == *".$iz" ]] && return 0
  done
  return 1
}

# indir <adres> <hedef-dosya> <izinli-alan>...
# Yalnızca HTTPS; yönlendirmeler de HTTPS olmalı; son alan adı listede olmalı.
indir() {
  local adres="$1" hedef="$2"; shift 2
  local son alan
  if [[ "$adres" != https://* ]]; then
    hata "Yalnızca HTTPS üzerinden indirme yapılır: $adres"; return 1
  fi
  if [[ $KURU -eq 1 ]]; then
    printf '%s [KURU ] indir %s -> %s\n' "$(_zaman)" "$adres" "$hedef"
    return 0
  fi
  mkdir -p "$(dirname "$hedef")"
  bilgi "İndiriliyor: $adres"
  son=$(curl -fL --proto '=https' --proto-redir '=https' --tlsv1.2 --retry 3 \
        --connect-timeout 30 -sS -o "$hedef.indiriliyor" -w '%{url_effective}' "$adres") || {
    rm -f "$hedef.indiriliyor"; hata "İndirme başarısız: $adres"; return 1; }
  alan=$(printf '%s' "$son" | sed -E 's#^https://([^/:]+).*#\1#')
  if ! alan_guvenilir_mi "$alan" "$@"; then
    rm -f "$hedef.indiriliyor"
    hata "İndirme güvenilir olmayan bir alan adına yönlendi: $alan (izinli: $*)"
    return 1
  fi
  mv -f "$hedef.indiriliyor" "$hedef"
  bilgi "İndirme tamamlandı ($(du -h "$hedef" | cut -f1)), kaynak: $alan — güvenilir listede."
}

# sha256_dogrula <dosya> <beklenen>
sha256_dogrula() {
  local dosya="$1" beklenen="${2,,}" gercek
  [[ $KURU -eq 1 ]] && { printf '%s [KURU ] sha256 %s == %s\n' "$(_zaman)" "$dosya" "$beklenen"; return 0; }
  if [[ -z "$beklenen" ]]; then hata "Beklenen SHA-256 yok; dosya kurulmadı."; return 1; fi
  gercek=$(sha256sum "$dosya" | cut -d' ' -f1)
  if [[ "$gercek" == "$beklenen" ]]; then
    bilgi "SHA-256 eşleşti: $gercek"
  else
    hata "SHA-256 UYUŞMUYOR! beklenen: $beklenen, indirilen: $gercek"
    rm -f "$dosya"; return 1
  fi
}

# anahtar_dogrula <anahtar-dosyası> <parmak-izi>...  — dosyadaki tüm anahtarlar beklenenler olmalı.
anahtar_dogrula() {
  local dosya="$1"; shift
  [[ $KURU -eq 1 ]] && { printf '%s [KURU ] anahtar parmak izi == %s\n' "$(_zaman)" "$*"; return 0; }
  local izler iz beklenen bulundu
  izler=$(gpg --show-keys --with-colons "$dosya" 2>/dev/null | awk -F: '/^pub/{p=1;next} p&&/^fpr/{print $10;p=0}')
  if [[ -z "$izler" ]]; then hata "İmzalama anahtarı okunamadı: $dosya"; return 1; fi
  for iz in $izler; do
    bulundu=0
    for beklenen in "$@"; do [[ "$iz" == "$beklenen" ]] && bulundu=1; done
    if [[ $bulundu -eq 0 ]]; then
      hata "Beklenmeyen imzalama anahtarı: $iz (beklenen: $*)"; return 1
    fi
  done
  bilgi "İmzalama anahtarı doğrulandı: $izler"
}

# github_varlik <depo> <etiket-öneki> <varlık-sonu>  → "adres sha256" yazar
# GitHub'ın varlık "digest" alanındaki SHA-256 özeti kullanılır (Windows'taki gibi).
github_varlik() {
  local depo="$1" onek="$2" son="$3"
  # GitHub API çıktısı satır başına bir alan olacak şekilde biçimlenir; ek bağımlılık
  # (python/jq) gerektirmeden awk ile okunur. Sürüm içinde alan sırası:
  # tag_name, draft, prerelease, assets[ name, digest, browser_download_url ].
  # Önce tamamı alınır: awk ilk eşleşmede çıktığında curl'ün yazma hatası (23)
  # pipefail yüzünden boru hattını başarısız göstermesin.
  local json
  json=$(curl -fsSL --proto '=https' -H 'Accept: application/vnd.github+json' \
    "https://api.github.com/repos/$depo/releases?per_page=30") || return 1
  printf '%s\n' "$json" |
  awk -v onek="$onek" -v son="$son" '
    function deger(s) { sub(/^[^:]*: *"?/, "", s); sub(/"?,? *$/, "", s); return s }
    /^    "tag_name":/   { etiket = deger($0); taslak = 0; on = 0; ad = ""; ozet = "" }
    /^    "draft": true/ { taslak = 1 }
    /^    "prerelease": true/ { on = 1 }
    /^        "name":/   { ad = deger($0); ozet = "" }
    /^        "digest":/ { ozet = deger($0); sub(/^sha256:/, "", ozet); if (ozet == "null") ozet = "" }
    /^        "browser_download_url":/ {
      if (!bulundu && !taslak && !on && index(etiket, onek) == 1 &&
          length(ad) >= length(son) && substr(ad, length(ad) - length(son) + 1) == son) {
        print deger($0), ozet; bulundu = 1
      }
    }
    END { exit !bulundu }'
}

# -------------------------------------------------------- kurulu algılama

# .desktop dosyası bul: Name= alanı kalıba uyan ilk uygulama girdisi.
masaustu_dosyasi_bul() {
  local kalip="$1" d f ad
  [[ -z "$kalip" ]] && return 1
  for d in "$HOME/.local/share/applications" /usr/local/share/applications /usr/share/applications \
           /var/lib/flatpak/exports/share/applications "$HOME/.local/share/flatpak/exports/share/applications"; do
    [[ -d "$d" ]] || continue
    for f in "$d"/*.desktop; do
      [[ -f "$f" ]] || continue
      ad=$(grep -m1 -E '^Name=' "$f" | cut -d= -f2-)
      if [[ "$ad" =~ $kalip ]] && ! grep -qiE '^NoDisplay=true' "$f"; then
        printf '%s\n' "$f"; return 0
      fi
    done
  done
  return 1
}

kurulu_mu() {
  local a="$1" d
  for d in ${DENETIM[$a]}; do
    if [[ "$d" == /* ]]; then [[ -x "$d" ]] && return 0
    else komut_var "$d" && return 0; fi
  done
  masaustu_dosyasi_bul "${MASAUSTU_ADI[$a]:-}" >/dev/null && return 0
  return 1
}

# --------------------------------------------------- kurulum sonrası işler

masaustu_klasoru() {
  local d=""
  komut_var xdg-user-dir && d=$(xdg-user-dir DESKTOP 2>/dev/null)
  [[ -z "$d" || "$d" == "$HOME" ]] && d="$HOME/Desktop"
  printf '%s\n' "$d"
}

# Uygulamanın .desktop dosyasını masaüstüne kopyalar (aynısı varsa dokunmaz).
masaustune_ekle() {
  local a="$1" kaynak="$2" klasor hedef exec_k f
  klasor=$(masaustu_klasoru)
  if [[ ! -d "$klasor" && $KURU -eq 0 ]]; then
    uyari "${AD[$a]}: masaüstü klasörü yok ($klasor)."; return 0
  fi
  hedef="$klasor/$(basename "$kaynak")"
  exec_k=$(grep -m1 -E '^Exec=' "$kaynak" 2>/dev/null | cut -d= -f2- | awk '{print $1}')
  for f in "$klasor"/*.desktop; do
    [[ -f "$f" ]] || continue
    if [[ "$(basename "$f")" == "$(basename "$kaynak")" ]] ||
       { [[ -n "$exec_k" ]] && grep -m1 -E '^Exec=' "$f" | cut -d= -f2- | awk '{print $1}' | grep -qxF -- "$exec_k"; }; then
      bilgi "${AD[$a]}: masaüstü kısayolu zaten var."; return 0
    fi
  done
  calistir cp -f "$kaynak" "$hedef" && calistir chmod +x "$hedef" || {
    uyari "${AD[$a]}: masaüstü kısayolu oluşturulamadı."; return 0; }
  # GNOME (Nautilus/DING) kısayolu "güvenilir" işaretlenmezse çalıştırmaz.
  komut_var gio && calistir gio set "$hedef" metadata::trusted true 2>/dev/null
  bilgi "${AD[$a]}: masaüstü kısayolu oluşturuldu ($(basename "$hedef"))."
}

# GNOME / Ubuntu dock'una (favorite-apps) sona ekler.
docka_sabitle() {
  local a="$1" kimlik="$2" mevcut yeni
  if ! komut_var gsettings || ! gsettings list-schemas 2>/dev/null | grep -qx 'org.gnome.shell'; then
    uyari "${AD[$a]}: GNOME dock'u bulunamadı; sabitleme yalnızca GNOME/Ubuntu masaüstünde otomatik yapılır."
    return 0
  fi
  mevcut=$(gsettings get org.gnome.shell favorite-apps 2>/dev/null)
  if [[ "$mevcut" == *"'$kimlik'"* ]]; then
    bilgi "${AD[$a]}: dock'ta zaten sabitli."; return 0
  fi
  if [[ "$mevcut" == "@as []" || "$mevcut" == "[]" || -z "$mevcut" ]]; then
    yeni="['$kimlik']"
  else
    yeni="${mevcut%]}, '$kimlik']"
  fi
  calistir gsettings set org.gnome.shell favorite-apps "$yeni" &&
    bilgi "${AD[$a]}: dock'a sabitlendi." ||
    uyari "${AD[$a]}: dock'a sabitlenemedi."
}

# Firefox Developer Edition'ı varsayılan tarayıcı yapar ve doğrular.
varsayilan_tarayici_yap() {
  local a="$1" kimlik="$2" simdiki t
  baslik "${AD[$a]} — varsayılan tarayıcı"
  if ! komut_var xdg-settings; then
    uyari "xdg-settings bulunamadı (xdg-utils paketi); varsayılan tarayıcı ayarlanamadı."; return 0
  fi
  simdiki=$(xdg-settings get default-web-browser 2>/dev/null)
  if [[ "$simdiki" == "$kimlik" ]]; then
    bilgi "${AD[$a]} zaten varsayılan tarayıcı."; return 0
  fi
  calistir xdg-settings set default-web-browser "$kimlik"
  for t in x-scheme-handler/http x-scheme-handler/https text/html application/xhtml+xml; do
    komut_var xdg-mime && calistir xdg-mime default "$kimlik" "$t"
  done
  [[ $KURU -eq 1 ]] && return 0
  if [[ "$(xdg-settings get default-web-browser 2>/dev/null)" == "$kimlik" ]]; then
    bilgi "${AD[$a]} artık varsayılan tarayıcı."
  else
    uyari "${AD[$a]} varsayılan yapılamadı; Ayarlar > Varsayılan Uygulamalar'dan elle seç."
  fi
}

son_islemler() {
  local a kaynak kimlik
  [[ $KISAYOL -eq 0 && $SABITLE -eq 0 && $VARSAYILAN -eq 0 ]] && return 0
  baslik "Masaüstü kısayolları ve dock"
  for a in "$@"; do
    [[ -n "${KISAYOL_YOK[$a]:-}" ]] && continue
    kaynak=$(masaustu_dosyasi_bul "${MASAUSTU_ADI[$a]:-}") || {
      if [[ $KURU -eq 1 ]]; then
        printf '%s [KURU ] %s: masaüstü kısayolu%s%s (Name~%s)\n' "$(_zaman)" "${AD[$a]}" \
          "$([[ $SABITLE -eq 1 ]] && echo ' + dock')" \
          "$([[ "$a" == firefox && $VARSAYILAN -eq 1 ]] && echo ' + varsayılan tarayıcı')" \
          "${MASAUSTU_ADI[$a]:-}"
        continue
      fi
      uyari "${AD[$a]}: uygulama menüsü girdisi (.desktop) bulunamadı; kısayol oluşturulamadı."; continue; }
    kimlik=$(basename "$kaynak")
    [[ $KISAYOL -eq 1 ]] && masaustune_ekle "$a" "$kaynak"
    [[ $SABITLE -eq 1 ]] && docka_sabitle "$a" "$kimlik"
    if [[ "$a" == "firefox" && $VARSAYILAN -eq 1 ]]; then
      varsayilan_tarayici_yap "$a" "$kimlik"
    fi
  done
}

# Uygulama menüsü girdisi oluşturur (tarball ile kurulanlar için).
masaustu_girdisi_yaz() {
  local dosya="$1" ad="$2" exec_k="$3" simge="$4" aciklama="$5" kategori="$6"
  if [[ $KURU -eq 1 ]]; then
    printf '%s [KURU ] masaüstü girdisi yaz %s (Exec=%s)\n' "$(_zaman)" "$dosya" "$exec_k"; return 0
  fi
  yonetici tee "$dosya" >/dev/null <<EOF
[Desktop Entry]
Type=Application
Name=$ad
Comment=$aciklama
Exec=$exec_k %U
Icon=$simge
Terminal=false
Categories=$kategori
StartupWMClass=$ad
EOF
  yonetici chmod 644 "$dosya"
  komut_var update-desktop-database && yonetici update-desktop-database /usr/share/applications >/dev/null 2>&1
  return 0
}

# ------------------------------------------------- aileden bağımsız kurulumlar

# Antigravity: Google yalnızca tarball yayınlıyor (paket deposu yok). Sürüme sabit
# adres + SHA-256 (bu sürüm için hesaplandı), /opt/antigravity altına kurulur.
ANTIGRAVITY_URL="https://storage.googleapis.com/antigravity-public/antigravity-hub/2.38.0-4725664708952064/linux-x64/Antigravity.tar.gz"
ANTIGRAVITY_SHA256="7e4ab69b1e5074faf438ec66916bc5a1ece3405447fe1d3815b20ebdee4fe07b"

kur_antigravity_ortak() {
  local dosya="$INDIRME_DIZIN/Antigravity.tar.gz" gecici
  if [[ "$(uname -m)" != "x86_64" ]]; then
    hata "Antigravity için yalnızca x86_64 Linux paketi tanımlı."; return 1
  fi
  indir "$ANTIGRAVITY_URL" "$dosya" storage.googleapis.com || return 1
  sha256_dogrula "$dosya" "$ANTIGRAVITY_SHA256" || return 1
  gecici="$INDIRME_DIZIN/antigravity-acilan"
  calistir rm -rf "$gecici" && calistir mkdir -p "$gecici" &&
  calistir tar -xzf "$dosya" -C "$gecici" || { hata "Arşiv açılamadı."; return 1; }
  yonetici rm -rf /opt/antigravity
  yonetici mv "$gecici/Antigravity-x64" /opt/antigravity || { hata "/opt/antigravity oluşturulamadı."; return 1; }
  # Electron korumalı alanı (sandbox) root sahipli ve setuid olmalı.
  yonetici chown root:root /opt/antigravity/chrome-sandbox
  yonetici chmod 4755 /opt/antigravity/chrome-sandbox
  yonetici ln -sf /opt/antigravity/antigravity /usr/local/bin/antigravity
  masaustu_girdisi_yaz /usr/share/applications/antigravity.desktop "Antigravity" \
    /opt/antigravity/antigravity applications-development "${ACIKLAMA[antigravity]}" "Development;"
  calistir rm -f "$dosya"
}

# Claude Code: tek dosyalık ikili ~/.local/bin/claude (yönetici gerekmez).
# Sürüm ve SHA-256, Anthropic'in yayınladığı manifest.json'dan okunur.
kur_claudecode_ortak() {
  local mimari surum ozet hedef="$HOME/.local/bin/claude" dosya
  case "$(uname -m)" in
    x86_64)  mimari="linux-x64" ;;
    aarch64) mimari="linux-arm64" ;;
    *) hata "Desteklenmeyen mimari: $(uname -m)"; return 1 ;;
  esac
  # musl tabanlı sistemler (Alpine) için ayrı ikili
  if ldd --version 2>&1 | grep -qi musl; then mimari="$mimari-musl"; fi
  surum=$(curl -fsSL --proto '=https' https://downloads.claude.ai/claude-code-releases/latest) || {
    hata "Claude Code sürüm bilgisi alınamadı."; return 1; }
  # manifest.json: "platforms": { "linux-x64": { "binary": ..., "checksum": "<sha256>", ... } }
  ozet=$(curl -fsSL --proto '=https' "https://downloads.claude.ai/claude-code-releases/$surum/manifest.json" |
         tr -d ' \n\r\t' | grep -oE "\"$mimari\":\{[^}]*\}" |
         grep -oE '"checksum":"[0-9a-f]{64}"' | cut -d'"' -f4)
  if [[ ! "$ozet" =~ ^[0-9a-f]{64}$ ]]; then hata "Claude Code manifest.json okunamadı."; return 1; fi
  bilgi "Claude Code $surum ($mimari)"
  dosya="$INDIRME_DIZIN/claude-$surum"
  indir "https://downloads.claude.ai/claude-code-releases/$surum/$mimari/claude" "$dosya" claude.ai anthropic.com || return 1
  sha256_dogrula "$dosya" "$ozet" || return 1
  calistir mkdir -p "$HOME/.local/bin"
  calistir install -m 755 "$dosya" "$hedef" || return 1
  calistir rm -f "$dosya"
  case ":$PATH:" in
    *":$HOME/.local/bin:"*) ;;
    *) uyari "~/.local/bin PATH'te değil. ~/.bashrc dosyana ekle: export PATH=\"\$HOME/.local/bin:\$PATH\"" ;;
  esac
  bilgi "Claude Code kuruldu: $hedef (yeni terminalde 'claude')."
}

nvidia_var_mi() {
  komut_var lspci && lspci 2>/dev/null | grep -qiE 'vga|3d|display' &&
    lspci 2>/dev/null | grep -iE 'vga|3d|display' | grep -qi nvidia
}

# Herhangi bir ekran kartı var mı? (LACT AMD, NVIDIA ve Intel GPU'ları destekler)
gpu_var_mi() {
  if komut_var lspci; then
    lspci 2>/dev/null | grep -qiE '(vga|3d|display)'
    return
  fi
  # pciutils yoksa sysfs'e bak (masaüstü/dizüstü GPU'ları card0 olarak görünür).
  compgen -G '/sys/class/drm/card[0-9]*' >/dev/null 2>&1
}

# surum_ge <sürüm> <en-az> — "24.04" >= "24.04" gibi sürüm karşılaştırması.
surum_ge() {
  [[ "$(printf '%s\n%s\n' "$2" "$1" | sort -V | head -n1)" == "$2" ]]
}

# ------------------------------------------------------------- komut satırı

kullanim() {
  cat <<EOF

Kullanım: $0 [seçenekler]
  --hepsi                 Tüm uygulamaları kur
  --sec steam,discord     Yalnızca seçilenleri kur
  --liste                 Kurulu durumları listele
  --kisayol-uygula        Kurulu uygulamalara kısayol/sabitleme/varsayılan tarayıcı uygula
  --katalog               Uygulama kataloğunu sekme ayraçlı yaz (GUI için)
  --durum-tsv             Kurulu durumları sekme ayraçlı yaz (GUI için)

Seçenekler:
  --kisayolsuz            masaüstü kısayolu oluşturma
  --sabitlemesiz          dock'a sabitleme
  --varsayilan-yok        Firefox Developer Edition'ı varsayılan tarayıcı yapma
  --kuru                  hiçbir şeyi değiştirmeden ne yapılacağını göster
  --yardim                bu metni göster

Anahtarlar: $(IFS=,; echo "${ANAHTARLAR[*]}")
EOF
}

# GUI için: anahtar<TAB>ad<TAB>açıklama
katalog_yaz() {
  local a
  for a in "${ANAHTARLAR[@]}"; do
    printf '%s\t%s\t%s\n' "$a" "${AD[$a]}" "${ACIKLAMA[$a]}"
  done
}

# GUI için: anahtar<TAB>kurulu|kurulu-degil
durum_tsv() {
  local a
  for a in "${ANAHTARLAR[@]}"; do
    if kurulu_mu "$a"; then printf '%s\tkurulu\n' "$a"
    else printf '%s\tkurulu-degil\n' "$a"; fi
  done
}

durum_tablosu() {
  local a ad durum bosluk
  printf '\n%-12s %-26s %s\n' "ANAHTAR" "UYGULAMA" "DURUM"
  printf '%s\n' "------------------------------------------------------------"
  for a in "${ANAHTARLAR[@]}"; do
    ad="${AD[$a]}"
    if kurulu_mu "$a"; then durum="kurulu"; else durum="kurulu değil"; fi
    # printf bayt sayar; Türkçe harfler için hizayı karakter sayısıyla yap.
    bosluk=$(( 27 - $(LC_ALL=C.UTF-8 bash -c 'printf %s "${#1}"' _ "$ad") ))
    (( bosluk < 1 )) && bosluk=1
    printf '%-12s %s%*s%s\n' "$a" "$ad" "$bosluk" "" "$durum"
  done
  echo
}

anahtar_gecerli_mi() {
  local a
  for a in "${ANAHTARLAR[@]}"; do [[ "$a" == "$1" ]] && return 0; done
  return 1
}

# Aile betiği hazırlıkları yaptıktan sonra çağırır.
ana() {
  local hepsi=0 liste=0 uygula=0 katalog=0 durum=0 secim="" a
  local -a secili=() kurulan=()
  local basarili=0 basarisiz=0 atlanan=0 rc

  while [[ $# -gt 0 ]]; do
    case "$1" in
      --hepsi) hepsi=1 ;;
      --liste) liste=1 ;;
      --kisayol-uygula) uygula=1 ;;
      --katalog) katalog=1 ;;
      --durum-tsv) durum=1 ;;
      --sec|--secim) shift; secim="${1:-}" ;;
      --kisayolsuz) KISAYOL=0 ;;
      --sabitlemesiz) SABITLE=0 ;;
      --varsayilan-yok) VARSAYILAN=0 ;;
      --kuru) KURU=1 ;;
      -h|--yardim) kullanim; return 0 ;;
      *) echo "Bilinmeyen seçenek: $1"; kullanim; return 1 ;;
    esac
    shift
  done

  if [[ $katalog -eq 1 ]]; then katalog_yaz; return 0; fi
  if [[ $durum -eq 1 ]]; then durum_tsv; return 0; fi

  echo "==============================================="
  echo "  OtoKurulum ($PAKET_AILESI) — toplu uygulama kurulumu"
  echo "==============================================="

  if [[ $EUID -eq 0 && $KURU -eq 0 ]]; then
    echo "Bu betiği normal kullanıcı olarak çalıştır (gerektiğinde sudo sorulur)."
    echo "root olarak çalışırsa kısayollar, dock ve varsayılan tarayıcı yanlış kullanıcıya uygulanır."
    return 1
  fi

  if [[ $liste -eq 1 ]]; then durum_tablosu; return 0; fi

  if [[ $hepsi -eq 1 || ( $uygula -eq 1 && -z "$secim" ) ]]; then
    secili=("${ANAHTARLAR[@]}")
  elif [[ -n "$secim" ]]; then
    IFS=', ' read -r -a secili <<<"$secim"
    for a in "${secili[@]}"; do
      anahtar_gecerli_mi "$a" || { echo "Bilinmeyen uygulama: $a"; echo "Geçerli anahtarlar: $(IFS=,; echo "${ANAHTARLAR[*]}")"; return 1; }
    done
  else
    kullanim; durum_tablosu; return 0
  fi

  if [[ $uygula -eq 1 ]]; then
    for a in "${secili[@]}"; do kurulu_mu "$a" && kurulan+=("$a"); done
    if [[ ${#kurulan[@]} -eq 0 ]]; then echo "Seçilenler arasında kurulu uygulama yok."; return 1; fi
    son_islemler "${kurulan[@]}"
    return 0
  fi

  # GUI'den gelindiyse sudo parolasını bir kez sor (sonraki adımlar önbelleği kullanır).
  if [[ $KURU -eq 0 && $EUID -ne 0 && -n "${SUDO_ASKPASS:-}" ]]; then
    baslik "Yönetici izni"
    yonetici true || { hata "Yönetici izni alınamadı."; return 1; }
  fi

  baslik "Kurulum başlıyor — ${#secili[@]} uygulama ($PAKET_AILESI)"
  [[ $KURU -eq 1 ]] && uyari "KURU ÇALIŞTIRMA: sisteme hiçbir değişiklik yapılmayacak."
  [[ $KURU -eq 0 ]] && mkdir -p "$INDIRME_DIZIN" && chmod 700 "$INDIRME_DIZIN"

  aile_hazirla || { hata "Gerekli araçlar hazırlanamadı."; return 1; }

  for a in "${secili[@]}"; do
    baslik "${AD[$a]} ($a)"
    "kur_$a"; rc=$?
    case $rc in
      0) basarili=$((basarili + 1)); kurulan+=("$a"); bilgi "${AD[$a]}: tamamlandı." ;;
      2) atlanan=$((atlanan + 1)) ;;   # bu dağıtımda desteklenmiyor / gereksiz
      *) basarisiz=$((basarisiz + 1)); hata "${AD[$a]}: kurulamadı." ;;
    esac
  done

  [[ ${#kurulan[@]} -gt 0 ]] && son_islemler "${kurulan[@]}"

  baslik "Kurulum bitti — başarılı: $basarili, başarısız: $basarisiz, atlanan: $atlanan"
  [[ $KURU -eq 0 ]] && echo "Günlük dosyası: $GUNLUK"
  [[ $basarisiz -eq 0 ]]
}
