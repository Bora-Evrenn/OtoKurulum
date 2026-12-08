# OtoKurulum

**Steam · VS Code · Firefox Developer Edition · Google Chrome · OpenCode GUI · Cline GUI · Discord · NVIDIA App — tek tıkla kuran Windows uygulaması (+ Linux DEB/RPM GUI ve betikleri)**

OtoKurulum, seçtiğin uygulamaları **winget** ile (yoksa doğrudan indirme ile) sessizce kurar.
Her indirme **güvenilir alan adı + SHA-256 + Authenticode dijital imza** ile doğrulanır;
doğrulanamayan dosya **kurulmaz**.
Türkçe, koyu temalı bir arayüzü ve betikler için bir konsol sürümü vardır.
Harici paket/SDK gerekmez: Windows'un kendi `csc.exe` derleyicisiyle derlenir.

---

## Kurulum (kısa)

### Windows 10/11

```bat
git clone https://github.com/Bora-Evrenn/OtoKurulum.git
cd OtoKurulum
derle.bat
baslat.bat
```

1. `derle.bat` kaynaktan derler (Windows'ta hazır gelen .NET Framework 4.x kullanılır).
2. `baslat.bat` arayüzü açar; UAC onayı ver, uygulamaları seç ve **SEÇİLENLERİ KUR**'a bas.
3. Arayüzsüz kurulum: `hepsini-kur.bat` veya `build\OtoKurulum-cli.exe --hepsi`.
   Yalnızca Chrome için: `build\OtoKurulum-cli.exe --sec chrome`.

> Yönetici izni gerekir (Steam, Firefox, Chrome, NVIDIA App gibi makine geneli kurulumlar için).

### Linux (DEB / RPM)

```bash
git clone https://github.com/Bora-Evrenn/OtoKurulum.git
cd OtoKurulum/linux

# Debian / Ubuntu / Linux Mint / Pop!_OS:
bash deb/otokurulum-deb.sh --hepsi
# Fedora:
bash rpm/otokurulum-rpm.sh --hepsi

# Yalnızca seçilenler (ör. Chrome + LACT):
bash deb/otokurulum-deb.sh --sec chrome,lact
bash rpm/otokurulum-rpm.sh --sec chrome,lact
```

#### Linux GUI

```bash
# linux/ klasöründen doğrudan başlat:
bash otokurulum-gui.sh

# Uygulama menüsüne + masaüstüne kısayol ekle (yönetici gerekmez):
bash gui-kur.sh
```

- Tkinter gerekir (`python3-tk` / `python3-tkinter`); başlatıcı eksikse kurmayı dener.
- Arayüzde uygulamaları işaretle, seçenekleri belirle ve **SEÇİLENLERİ KUR**'a bas.
- Yönetici gereken adımlarda sudo parolası grafik pencerede sorulur.
- Canlı günlük, kurulu/kurulu değil durumu, `--kuru` (değişiklik yapmadan plan) ve **Durdur** vardır.

**Konsol seçenekleri:**

- Betiği **normal kullanıcı** olarak çalıştır; gerektiğinde `sudo` şifresi sorulur.
- `--liste` kurulu durumları gösterir; `--kuru --hepsi` hiçbir değişiklik yapmadan planı yazar.
- Günlük: `~/.local/state/otokurulum/otokurulum.log`
- **LACT** (ekran kartı kontrolü) yalnızca `amd64` içindir: DEB tarafında Debian 13+ / Ubuntu 24.04+,
  RPM tarafında Fedora gerekir. NVIDIA'da proprietary sürücü + CUDA kitaplıkları gerekir.

---

## 1. Ne yapar?

| Özellik | Açıklama |
|---|---|
| Tek tıkla kurulum | Seçilen tüm uygulamalar sırayla, sessizce indirilip kurulur |
| winget önceliği | Önce `winget install --silent` denenir (hızlı, güncel, imza doğrulamalı) |
| Doğrudan indirme yedeği | winget yoksa/başarısızsa resmî indirme adresinden indirip sessiz kurar |
| **Güvenilir kaynak doğrulama** | Alan adı beyaz listesi + SHA-256 + Authenticode imza + yayıncı adı; doğrulanamayan dosya **kurulmaz** |
| GitHub "en son sürüm" | OpenCode ve Cline için sürüm **GitHub Releases API**'den çözülür; varlık `digest` özeti de doğrulanır |
| Kurulu algılama | Kayıt defteri + bilinen dosya yollarıyla hangi uygulama kurulu, sürümü ne |
| Otomatik yükseltme | Kurulu uygulama seçilirse winget onu güncellemeyi dener |
| **Tek kurulum kilidi** | Aynı anda ikinci bir kurulum başlatılamaz → indirme dosyaları çakışmaz |
| **İndirme önbelleği** | Sabit özeti bilinen paketlerde (NVIDIA App) doğrulanmış dosya yeniden kullanılır, 176 MB tekrar indirilmez |
| **Yeniden başlatma uyarısı** | Windows yeniden başlatma bekliyorsa günlükte uyarır (NVIDIA bu durumda erken hata verir) |
| **Taşınabilir paketler** | Tek dosyalık araçlar (Claude Code) doğrulanıp hedef konuma kopyalanır, klasörü kullanıcı PATH'ine eklenir — kurulum sihirbazı yok |
| Kurulum kodu yorumu | `0` başarılı, `3010`/`1641` "başarılı ama yeniden başlatma gerekli", diğer kodlar Türkçe açıklamayla raporlanır |
| Yönetici (UAC) | **Arayüz her zaman yönetici çalışır** (`requireAdministrator` manifest gömülü); Windows açılışta izin ister |
| Canlı günlük | Arayüzde renkli günlük + `%APPDATA%\OtoKurulum\otokurulum.log` |
| Durdurma | "Durdur" düğmesi çalışan indirme/kurulumu sonlandırır |
| Sessiz kip | `--hepsi` ile hiç arayüz açmadan toplu kurulum (`.bat` içinden) |
| Simge | Arayüz ve exe simgesi kodla üretilir (`tools/MakeIcon.cs`), harici dosya yok |

---

## 2. Kurulabilen uygulamalar

| Anahtar | Uygulama | winget kimliği | Yedek indirme kaynağı |
|---|---|---|---|
| `steam` | Steam | `Valve.Steam` | `cdn.akamai.steamstatic.com` (SteamSetup.exe) |
| `vscode` | Visual Studio Code (kullanıcı kurulumu) | `Microsoft.VisualStudioCode` | `update.code.visualstudio.com` (latest) |
| `firefox` | Firefox Developer Edition | `Mozilla.Firefox.DeveloperEdition` | `download.mozilla.org` → `download-installer.cdn.mozilla.net` |
| `opencode` | OpenCode GUI (masaüstü) | `Anomaly.OpenCode.Desktop` | GitHub `anomalyco/opencode` (en son sürüm) |
| `cline` | Cline GUI (masaüstü) | `Cline.ClineDesktop` | GitHub `cline/cline` `desktop-v*` (en son sürüm) |
| `claudecode` | **Claude Code** (terminal ajanı) | `Anthropic.ClaudeCode` | `downloads.claude.ai/claude-code-releases/.../claude.exe` |
| `claude` | **Claude Desktop** (Claude Code GUI) | `Anthropic.Claude` | `downloads.claude.ai/releases/win32/x64/.../Claude-*.exe` |
| `discord` | Discord | `Discord.Discord` | `stable.dl2.discordapp.net` (DiscordSetup.exe) |
| `nvidia` | NVIDIA App | *(winget'te yok)* | `us.download.nvidia.com/nvapp/client/...` |
| `chrome` | Google Chrome | `Google.Chrome` | `dl.google.com` (chrome_installer.exe) |

> **Not:** NVIDIA App, winget deposunda bulunmadığı için her zaman doğrudan indirme ile kurulur
> (`-s` sessiz parametresi). NVIDIA ekran kartı olmayan makinelerde kurulum anlamsızdır.
> Firefox Developer Edition varsayılan olarak `C:\Program Files\Firefox Developer Edition` altına
> kurulduğu için yönetici izni ister.
>
> **Claude Code taşınabilir bir araçtır:** kurulum dosyası yoktur; indirilen tek dosya
> `%UserProfile%\.local\bin\claude.exe` konumuna kopyalanır ve bu klasör **kullanıcı PATH**'ine
> eklenir. Yeni bir terminal açıp `claude` yazman yeterli (oturum açmak için `claude` → `/login`).
>
> **Claude Desktop = Claude Code'un GUI sürümü:** Anthropic'in resmî masaüstü uygulaması,
> Claude Code oturumlarını grafik arayüzde sunar. Squirrel kurulumcudur (`--silent`),
> `%LocalAppData%\AnthropicClaude` altına kurulur, yönetici izni gerekmez.

---

## 3. Hızlı başlangıç

```bat
derle.bat        :: 1) kaynaktan derle (build\OtoKurulum.exe + build\OtoKurulum-cli.exe)
baslat.bat       :: 2) arayüzü aç, istediklerini işaretle, "SEÇİLENLERİ KUR"a bas
```

> **UAC:** Arayüz exe'sine `requireAdministrator` bildirimi gömülüdür; her açılışta Windows
> "Bu uygulamanın değişiklik yapmasına izin verilsin mi?" diye sorar → **Evet**.
> Böylece Steam, Firefox, NVIDIA App gibi makine geneli kurulumlar hiçbir ek adım gerektirmez.
> Konsol sürümü (`OtoKurulum-cli.exe`) `asInvoker` çalışır; kurulum gerektiren durumlarda
> kendini yönetici olarak yeniden başlatır (betiklerde/otomasyonda esneklik için).

Toplu/otomatik kurulum (arayüz açılmadan):

```bat
hepsini-kur.bat                      :: hepsini kur (gerekirse UAC onayı ister)
```

Masaüstü kısayolu:

```powershell
powershell -ExecutionPolicy Bypass -File .\kisayol-olustur.ps1
```

---

## 4. Konsol (sessiz) kullanım

```text
OtoKurulum-cli.exe --hepsi                 Tüm uygulamaları kur
OtoKurulum-cli.exe --sec steam,discord     Yalnızca seçilenleri kur
OtoKurulum-cli.exe --liste                 Kurulu durumları listele
OtoKurulum-cli.exe --guvenlik              Kaynak/imza politikasını göster
OtoKurulum-cli.exe --kisayol-uygula        Kurulu uygulamalara kısayol/sabitleme/varsayılan tarayıcı uygula
OtoKurulum-cli.exe --sabitleme-kaldir      OtoKurulum'un görev çubuğu politikasını kaldır

Seçenekler:
  --wingetsiz       winget'i kullanma, doğrudan indir
  --yonetici-yok    UAC ile yeniden başlatmayı deneme
  --dogrulama-yok   imza/özet doğrulaması başarısız olsa da devam et (riskli)
  --sadece-indir    indir + doğrula, kurulumu çalıştırma
  --kisayolsuz      masaüstü kısayolu oluşturma
  --sabitlemesiz    görev çubuğuna sabitleme
  --varsayilan-yok  Firefox Developer Edition'ı varsayılan tarayıcı yapma
```

### Kurulum sonrası: kısayol, görev çubuğu, varsayılan tarayıcı

Her başarılı kurulumdan sonra (arayüzdeki üç onay kutusuyla kapatılabilir):

- **Masaüstü kısayolu:** Uygulamanın Başlat menüsü kısayolu masaüstüne kopyalanır
  (yoksa programın yolundan oluşturulur). Kullanıcı veya Ortak Masaüstü'nde aynı ad ya da
  aynı hedefle kısayol varsa yenisi eklenmez. Claude Code (CLI) için kısayol yapılmaz.
- **Görev çubuğuna sabitleme:** Windows 11, programların kendiliğinden sabitlemesini engeller
  (`taskbarpin` fiili ve IPinnedList yalnızca Explorer içinden çalışır — 25H2'de denendi).
  Bu yüzden Microsoft'un desteklediği **Başlangıç düzeni politikası** kullanılır:
  `%APPDATA%\OtoKurulum\GorevCubuguDuzeni.xml` yazılır ve
  `HKCU\Software\Policies\Microsoft\Windows\Explorer` altında `StartLayoutFile` +
  `LockedStartLayout` ayarlanır (yönetici gerekir). Uygulamalar mevcut sabitlemelerin **sonuna
  eklenir**; her öğede `PinGeneration="1"` olduğu için kullanıcı kaldırırsa geri gelmez.
  Zaten sabitli olanlar (User Pinned klasörü + `Taskband\Favorites` kaydı) atlanır.
  Sabitlemeler **oturum kapatıp açınca** görünür. Geri almak için: `--sabitleme-kaldir`.
- **Varsayılan tarayıcı:** Firefox Developer Edition, kendi `-silent -setDefaultBrowser`
  komutuyla varsayılan yapılır (Windows'un karma korumalı `UserChoice` / `UserChoiceLatest`
  kayıtlarını yalnızca Firefox doğru yazabilir). Yönetici olarak çalışan OtoKurulum, Firefox'u
  explorer üzerinden **normal kullanıcı yetkisiyle** başlatır; sonuç kayıt defterinden
  doğrulanır. Firefox kapalıysa açılan penceresiz örnek işi bitince kapatılır; açık olan
  Firefox'a dokunulmaz.

Örnek çıktı:

```text
ANAHTAR      UYGULAMA                   DURUM              KAYNAK
------------------------------------------------------------------------------
steam        Steam                      kurulu 2.10.91.91  winget
vscode       Visual Studio Code         kurulu 1.149.0     winget
discord      Discord                    kurulu 1.27.0      winget
nvidia       NVIDIA App                 kurulu değil       doğrudan indirme
```

Çıkış kodları: `0` başarılı · `1` kullanım/seçim hatası · `2` bazı paketler kurulamadı.

---

## 5. Nasıl çalışır? (teknik özet)

Her paket için sıra şudur (`src/Kurulum.cs`):

1. **winget** — `winget install --id <kimlik> --exact --source winget --silent
   --accept-package-agreements --accept-source-agreements --disable-interactivity`.
   Çıkış kodu `0` veya `0x8A15002B` ("güncelleme yok" = zaten kurulu) ise başarılı sayılır.
2. **Doğrudan indirme** — winget yoksa/başarısızsa adres çözülür
   (GitHub deposu tanımlı paketlerde `releases?per_page=30` üzerinden **en yeni** sürümün
   varlığı bulunur), dosya `%TEMP%\OtoKurulum` altına indirilir ve sessiz parametreyle çalıştırılır:

   | Uygulama | Sessiz parametre |
   |---|---|
   | Steam (NSIS) | `/S` |
   | VS Code (Inno) | `/VERYSILENT /NORESTART /MERGETASKS=!runcode` |
   | Firefox Developer Edition (NSIS) | `/S` |
   | Google Chrome | `/silent /install` |
   | OpenCode / Cline (NSIS) | `/S` |
   | Discord (Squirrel) | `--silent` |
   | NVIDIA App | `-s` |
   | Claude Code | *(yok — taşınabilir: dosya kopyalanır + PATH)* |

3. **Doğrulama** — kayıt defterindeki `Uninstall` kayıtları (DisplayName/DisplayVersion)
   ve bilinen `exe` yolları kontrol edilir; kurulum arka planda sürüyorsa en fazla 180 sn beklenir.

Kurulum çıkış kodları: `0` başarılı · `3010`/`1641` "başarılı ama yeniden başlatma gerekli" ·
diğer kodlar hata sayılır ve Türkçe açıklama yazılır (`2` NVIDIA'da genelde bekleyen yeniden
başlatma demektir, `1603` ölümcül kurulum hatası, `1618` başka bir kurulum sürüyor).
Ayrıca `%APPDATA%\OtoKurulum\kurulum.lock` kilidi sayesinde **iki pencere aynı anda kurulum
yapamaz**; indirmeler her süreç için ayrı geçici dosyaya yazılır, sonra kalıcı ada taşınır.

İlerleme yüzdesi paketlere eşit dilimlere bölünür; indirme sırasında gerçek MB/% bilgisi gösterilir.
winget'in ilerleme çubukları `\r` ile aynı satırı yeniden yazdığı için çıktı
`src/Surec.cs` içinde satır satır ayrıştırılır, ANSI/süs karakterleri ayıklanır.

---

## 6. Güvenilir kaynak doğrulaması

Doğrudan indirme yolunda **her dosya** kurulmadan önce üç katmanlı kontrolle doğrulanır
(`src/Guvenlik.cs`):

| # | Kontrol | Nasıl |
|---|---|---|
| 1 | **Alan adı beyaz listesi** | HTTPS zorunlu; yönlendirmeler sonrası ulaşılan **son** alan adı (`yanit.ResponseUri.Host`) izinli listede olmalı. Örn. `download.mozilla.org` → `download-installer.cdn.mozilla.net` kabul edilir, `kotu-site.example.com` reddedilir. |
| 2 | **SHA-256 özeti** | GitHub'dan indirilen dosyalarda GitHub API'nin yayınladığı `digest` ile; NVIDIA App'te sabit özetle (`d70cc78e…39576a`) karşılaştırılır. Uyuşmazsa kurulmaz. |
| 3 | **Authenticode dijital imza** | `WinVerifyTrust` ile tam doğrulama (özet + sertifika zinciri + zaman damgası) ve imzalayan adının beklenen yayıncıyla eşleşmesi. Dosya imzalandıktan sonra değiştirilmişse (`0x80096010`) reddedilir. |

### Paket bazlı politika

| Paket | İzinli alan adları | Beklenen imza sahibi | Sabit SHA-256 |
|---|---|---|---|
| steam | steamstatic.com, steampowered.com, akamaihd.net | `Valve Corp.` | — |
| vscode | visualstudio.com, microsoft.com | `Microsoft Corporation` | — |
| firefox | mozilla.org, mozilla.net, mozilla.com | `Mozilla Corporation` | — |
| opencode | github.com, githubusercontent.com, opencode.ai | `Anomaly Innovations` | GitHub `digest` |
| cline | github.com, githubusercontent.com | `Cline Bot Inc.` | GitHub `digest` |
| claudecode | claude.ai, anthropic.com | `Anthropic` (yoksa SHA-256 zorunlu) | `2d475c75…f62886` |
| claude | claude.ai, anthropic.com | `Anthropic` | `6d49474f…510ee6` |
| discord | discordapp.net, discordapp.com, discord.com | `Discord Inc.` | — |
| nvidia | nvidia.com | `NVIDIA Corporation` | `d70cc78e…39576a` |
| chrome | dl.google.com, google.com | `Google LLC` | — |

Politikayı görmek için:

```bat
OtoKurulum-cli.exe --guvenlik
```

Örnek günlük çıktısı (Firefox Developer Edition, gerçek testten):

```text
[  >> ] son alan adı: download-installer.cdn.mozilla.net — güvenilir listede.
[BILGI] SHA-256 (bilgi): 0f6e2c88f35e52097d64b1dd6145358611eb0c50dca8059c2c77899af4e23f32
[BILGI] Dijital imza: geçerli — Mozilla Corporation
[BILGI] Yayıncı doğrulandı (beklenen: Mozilla Corporation).
[BILGI] Sonuç: GÜVENİLİR — kaynak download-installer.cdn.mozilla.net, imza Geçerli, yayıncı Mozilla Corporation
```

**Doğrulama başarısız olursa dosya çalıştırılmaz**: paket "Hata" olarak işaretlenir, gerekçe
günlüğe yazılır ve elle indirme adresi (`WebSayfasi`) gösterilir.
Zorunlu olmayan durumlar için iki kaçış kapısı vardır: `--dogrulama-yok` (doğrulama başarısız olsa da
devam et — riskli) ve `--sadece-indir` (indir + doğrula, kurma).

> **winget yolu:** winget kurulum yaparken paket manifestindeki SHA-256 özetini kendisi doğrular
> (bu yüzden winget yolu her zaman tercih edilir). OtoKurulum ayrıca yalnızca `winget` kaynağını
> kullanır (`--source winget`) ve `msstore` gibi ek kaynaklara yönelmez.

---

## 7. Dosya yapısı

```text
OtoKurulum\
├─ baslat.bat              Arayüzü başlatır
├─ hepsini-kur.bat         Tüm uygulamaları sessizce kurar
├─ derle.bat               build.ps1'i çalıştırır
├─ build.ps1               csc.exe ile derleme (simge üretimi dahil)
├─ kisayol-olustur.ps1     Masaüstü kısayolu
├─ src\                    C# kaynakları
│  ├─ Program.cs           Giriş noktası (GUI / konsol ayrımı, --secim, --baslat)
│  ├─ AnaForm.cs           Koyu temalı arayüz
│  ├─ Paket.cs             Paket kataloğu (kimlikler, adresler, sessiz parametreler)
│  ├─ Kurulum.cs           Kurulum akışı (winget → indirme → doğrulama)
│  ├─ Winget.cs            winget sarmalayıcısı
│  ├─ Indirici.cs          GitHub sürüm çözümleme + ilerlemeli indirme
│  ├─ Algilama.cs          Kurulu uygulama algılama (kayıt defteri + dosya yolları)
│  ├─ Guvenlik.cs          Alan adı + SHA-256 + Authenticode imza doğrulaması
│  ├─ Sistem.cs            Bekleyen yeniden başlatma + tek kurulum kilidi (kurulum.lock)
│  ├─ Surec.cs             Süreç çalıştırma / çıktı ayrıştırma
│  ├─ Konsol.cs            --hepsi / --sec / --liste / --guvenlik kipi
│  ├─ Theme.cs, Logo.cs, IlerlemeCubugu.cs, Log.cs, Yonetici.cs
│  ├─ app.manifest         UAC bildirimi (requireAdministrator) — arayüze gömülür
│  └─ app.ico              Derleme sırasında üretilen simge
├─ tools\
│  ├─ MakeIcon.cs          .ico üretici
│  ├─ GuvenlikTest.cs      Doğrulama motoru testi (imza/hash/negatif senaryolar)
│  ├─ TasinabilirTest.cs   İmza politikası + PATH testleri (taşınabilir paketler)
│  ├─ PortableE2ETest.cs   Taşınabilir akış uçtan uca testi
│  ├─ manifest-kontrol.ps1 Exe'ye gömülen UAC bildirimini okur/doğrular
│  └─ ekran-al.ps1         Arayüz ekran görüntüsü (geliştirme yardımcısı)
├─ build\                  Derleme çıktıları (OtoKurulum.exe, OtoKurulum-cli.exe)
└─ linux\                  Linux sürümü (bkz. bölüm 12)
   ├─ ortak.sh             Ortak katalog, doğrulama, kısayol/dock/varsayılan tarayıcı
   ├─ otokurulum-gui.py    Tkinter tabanlı grafik arayüz
   ├─ otokurulum-gui.sh    GUI başlatıcı (Tkinter bağımlılığını denetler)
   ├─ gui-kur.sh           Uygulama menüsü + masaüstü kısayolu
   ├─ otokurulum.png       Linux pencere/masaüstü simgesi
   ├─ deb\otokurulum-deb.sh   Debian/Ubuntu (apt)
   └─ rpm\otokurulum-rpm.sh   Fedora/RHEL (dnf)
```

---

## 8. Derleme

Gereksinim: **Windows 10/11** + **.NET Framework 4.x** (Windows ile birlikte gelir).
NuGet, SDK veya harici paket gerekmez.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Çıktılar:

```text
build\OtoKurulum.exe        -> Grafik arayüz (çift tıkla) — requireAdministrator
build\OtoKurulum-cli.exe    -> Konsol sürümü (betikler için) — asInvoker
```

UAC bildirimini doğrulamak için:

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\manifest-kontrol.ps1
```

```text
=== OtoKurulum.exe ===
  <requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
=== OtoKurulum-cli.exe ===
  <requestedExecutionLevel level="asInvoker" uiAccess="false"/>
```

---

## 9. Günlük ve indirme konumları

| Ne | Yer |
|---|---|
| Günlük dosyası | `%APPDATA%\OtoKurulum\otokurulum.log` (2 MB'ta döner) |
| Kurulum kilidi | `%APPDATA%\OtoKurulum\kurulum.lock` (kurulum sürerken var, bitince silinir) |
| İndirilen kurulum dosyaları | `%TEMP%\OtoKurulum\` (doğrulanmış dosyalar bir sonraki kurulumda yeniden kullanılır, silmek serbest) |
| Masaüstü kısayolu | `kisayol-olustur.ps1` ile `OtoKurulum.lnk` |

---

## 10. Sorun giderme

| Belirti | Çözüm |
|---|---|
| Her açılışta UAC soruyor | İstenen davranış: arayüz `requireAdministrator` olarak derlendi. İstemezsen `build.ps1` içindeki `@guiFlags` (yani `/win32manifest`) ekini kaldırıp yeniden derle. |
| "Başka bir OtoKurulum kurulumu şu anda çalışıyor" | İki pencere aynı anda kurulum yapamaz (indirmeler çakışmasın diye). Açık olan kurulum bitene kadar bekle. |
| NVIDIA App "çıkış kodu 2" | Neredeyse her zaman **bekleyen yeniden başlatma** yüzündendir. Bilgisayarı yeniden başlat, sonra tekrar dene. Uygulama bunu kurulum başında günlükte uyarı olarak yazar. |
| "Güvenlik doğrulaması başarısız" / "KURULMADI" | Dosya beyaz listedeki alan adından gelmedi, SHA-256 uyuşmadı ya da imza geçersiz. Günlükte hangi kontrolün düştüğü yazar. Elle kurmak için günlükteki adresi kullan; gerçekten güveniyorsan `--dogrulama-yok` ile tekrar dene (riskli). |
| "Yayıncı beklenenden farklı" | Üretici sertifikasını değiştirmiş olabilir; `src\Paket.cs` içindeki `Imzacilar` listesini güncelle. |
| Discord indirilemiyor (SSL/bağlantı hatası) | `discord.com` bazı ISS'lerde DNS ile engellenir. EngelAsici/GoodbyeDPI gibi bir DPI atlatıcı açıkken tekrar dene; `--sec discord` çalışır. |
| `winget bulunamadı` uyarısı | Microsoft Store'dan "App Installer"ı güncelle ya da hiç dert etme: OtoKurulum doğrudan indirmeye geçer. |
| NVIDIA App kurulamadı | NVIDIA GPU + yönetici izni gerekir; kurulumu arayüzden (UAC onayı ile) çalıştır. |
| "Kurulum çıkış kodu 0 ama kayıt bulunamadı" | Kurulum arka planda bitiyor olabilir; birkaç dakika sonra `--liste` ile kontrol et. |
| Derlemede `csc.exe bulunamadı` | .NET Framework 4.x kurulu olmalı (Windows 10/11'de varsayılan olarak vardır). |
| Süreç "kilitli" hatası | Çalışan `OtoKurulum.exe` penceresini kapat, `derle.bat`'ı tekrar çalıştır. |

---

## 11. Doğrulanan senaryolar

- `--liste` ile Steam / VS Code / Firefox Developer Edition / OpenCode / Cline / Discord doğru algılandı (sürümlerle birlikte).
- Cline ve OpenCode için GitHub Releases API'sinden **en son** kurulum dosyası ve `digest` özeti çözüldü.
- Discord, winget üzerinden sessizce kuruldu ve kayıt defterinden doğrulandı.
- VS Code, `--wingetsiz` ile **doğrudan indirme** yoluyla kuruldu:
  269.9 MB indirildi → `/VERYSILENT` kurulum (çıkış kodu 0) → `v1.149.0` olarak algılandı.
- **Firefox Developer Edition** `--wingetsiz --sadece-indir` ile uçtan uca denendi:
  `download.mozilla.org` → `download-installer.cdn.mozilla.net` (beyaz listede) →
  SHA-256 hesaplandı → imza **geçerli: Mozilla Corporation** → sonuç **GÜVENİLİR**.
- Doğrulama motoru testleri (`tools/GuvenlikTest.cs`) — **tümü geçti**:
  - Valve / Mozilla / NVIDIA imzaları geçerli okundu,
  - yanlış alan adı reddedildi,
  - yanlış yayıncı adı reddedildi,
  - yanlış SHA-256 reddedildi,
  - **kurcalanmış dosya** (byte değiştirilmiş) `0x80096010` ile reddedildi.
- **Eşzamanlılık (gerçek log hatasından sonra eklendi):** NVIDIA indirmesi sürerken ikinci bir
  kurulum başlatıldı → kilit devreye girdi, "Başka bir OtoKurulum kurulumu şu anda çalışıyor"
  yazıldı ve çıkış kodu `2` ile durdu (dosya kilidi hatası artık oluşmuyor).
- **Önbellek:** aynı paket ikinci kez istendiğinde "daha önce indirilen dosya özeti doğrulandı,
  yeniden indirilmiyor (176.2 MB)" — 176 MB tekrar indirilmedi, imza/hash yine doğrulandı.
- **Yeniden başlatma uyarısı:** bu makinede `PendingFileRenameOperations` dolu olduğu için
  kurulum başında "Yeniden başlatma bekliyor..." uyarısı günlüğe yazıldı (NVIDIA'nın `2` hatasının nedeni).
- **Kapanma:** pencere kapatıldıktan sonra süreç görev yöneticisinde kalmıyor (test edildi).
- **Claude Code (taşınabilir akış)** — motorun kendisiyle uçtan uca test edildi
  (`tools/PortableE2ETest.cs`, küçük bir dosyayla aynı kod yolu):
  indirme → alan adı `claude.ai` ✔ → SHA-256 eşleşti → imza yok (izinli) → dosya hedefe kopyalandı
  (özet kaynakla aynı) → klasör **kullanıcı PATH'ine** eklendi → `basarili=True`.
- **İmza politikası testleri** (`tools/TasinabilirTest.cs`) — tümü geçti:
  imzasız + SHA-256 eşleşti → kabul · hash yanlış → red · imza zorunlu ama imzasız → red ·
  izinsiz alan adı → red · PATH ekleme idempotent (tek kayıt).
- **NVIDIA App (gerçek kurulum):** yeni yönetici manifesti ile 11:19'da kuruldu —
  indirme → GÜVENİLİR → `-s` → **"kurulum doğrulandı (v11.0.9.565)"** (33 sn).
- **Claude Code (gerçek kurulum, winget yolu):** 399.7 MB indirildi → "Command line alias added: claude"
  → `%LocalAppData%\Microsoft\WinGet\Links\claude.exe` oluştu; kayıt defterinde `Claude Code 2.1.334`
  olarak görünüyor (algılama buna göre güncellendi).
- **Claude Desktop (GUI):** `--sec claude --sadece-indir` ile uçtan uca denendi —
  272.1 MB indi, SHA-256 eşleşti, **dijital imza geçerli: Anthropic** → **GÜVENİLİR**.
- **`--sec claude` belirsizliği düzeltildi:** kısmi ad eşleşmesi yüzünden "Claude Code" seçiliyordu;
  arama artık **tam anahtar → tam ad → ad başlangıcı → içerir** sırasıyla çalışıyor.
- Arayüz koyu temada açıldı; tüm uygulamalar, sürümler, yüzde ilerlemesi ve günlük akışı çalışıyor.
## 12. Linux: DEB ve RPM kategorileri

Windows aracının yaptıklarının (uygulama kurulumu, masaüstü kısayolu, dock'a sabitleme,
Firefox Developer Edition'ı varsayılan tarayıcı yapma) Linux karşılığı `linux\` altındadır.
Derleme gerekmez; bash betikleridir. Masaüstü için Tkinter tabanlı GUI (`linux/otokurulum-gui.sh`),
konsol/otomasyon için aynı betiklerin `--sec`, `--hepsi`, `--liste` kipleri vardır.
Linux'ta ek olarak **LACT** (ekran kartı kontrolü) kurulabilir.

| Kategori | Dağıtımlar | Betik |
|---|---|---|
| **DEB** | Ubuntu, Debian, Linux Mint, Pop!_OS … | `linux/deb/otokurulum-deb.sh` |
| **RPM** | Fedora (RHEL/Rocky kısmen) | `linux/rpm/otokurulum-rpm.sh` |

```bash
cd OtoKurulum/linux
bash deb/otokurulum-deb.sh --hepsi            # tümünü kur (DEB)
bash rpm/otokurulum-rpm.sh --sec vscode,firefox
bash deb/otokurulum-deb.sh --liste            # kurulu durumları
bash deb/otokurulum-deb.sh --kuru --hepsi     # hiçbir şeyi değiştirmeden ne yapılacağını göster
bash deb/otokurulum-deb.sh --kisayol-uygula   # zaten kurulu olanlara kısayol/dock/varsayılan
```

Seçenekler Windows'takiyle aynıdır: `--kisayolsuz`, `--sabitlemesiz`, `--varsayilan-yok`.
Betik **normal kullanıcı** olarak çalıştırılır; gerektiğinde `sudo` sorar
(kısayol, dock ve varsayılan tarayıcı kullanıcıya ait ayarlardır).
Günlük: `~/.local/state/otokurulum/otokurulum.log`.

### Uygulama kaynakları

| Uygulama | DEB | RPM |
|---|---|---|
| Steam | `repo.steampowered.com` steam_latest.deb (+ i386) | RPM Fusion (Fedora) |
| VS Code | Microsoft APT deposu | Microsoft yum deposu |
| Firefox Dev Edition | Mozilla APT deposu (`firefox-devedition`) | Mozilla RPM deposu |
| OpenCode GUI | GitHub sürümü `.deb` | GitHub sürümü `.rpm` |
| Cline GUI | GitHub sürümü `.deb` | GitHub sürümü `.rpm` |
| Antigravity GUI | Google tarball → `/opt/antigravity` | aynı |
| Claude Code | resmî ikili → `~/.local/bin/claude` | aynı |
| Claude Desktop | Anthropic APT deposu (`claude-desktop`) | **yok** (atlanır) |
| Discord | discord.com `.deb` | RPM Fusion (Fedora) |
| NVIDIA | `ubuntu-drivers` / Debian `nvidia-driver` | `akmod-nvidia` (RPM Fusion) |
| Google Chrome | Google APT deposu (`google-chrome-stable`) | Google RPM deposu (`google-chrome-stable`) |
| LACT | GitHub sürümü `.deb` (`debian-13` / `ubuntu-2404`) | Fedora Copr (`ilyaz/LACT`) |

### Doğrulama (Windows'taki imza denetiminin karşılığı)

- Yalnızca **HTTPS**; yönlendirmeler de HTTPS olmak zorunda, son adres alan adı beyaz listesinde olmalı.
- Depo anahtarları kurulmadan önce **parmak izi** sabit değerle karşılaştırılır
  (Microsoft `BC52…29CF`, Mozilla `35BA…15A3` / `14F2…0353`, Anthropic `31DD…ACE`, Google `EB4C…4796`).
  Sonrasında paketleri apt/dnf kendi imza denetimiyle doğrular.
- GitHub `.deb`/`.rpm` dosyaları GitHub'ın yayımladığı **SHA-256** özetiyle,
  Antigravity tarball'ı ve Claude Code ikilisi sabit / manifest SHA-256 ile doğrulanır.
- Doğrulanamayan dosya kurulmaz.

### Kısayol, dock, varsayılan tarayıcı

- **Masaüstü kısayolu:** uygulamanın `.desktop` girdisi `xdg-user-dir DESKTOP` klasörüne kopyalanır,
  çalıştırılabilir ve güvenilir (`gio set … metadata::trusted true`) işaretlenir.
- **Dock'a sabitleme:** GNOME'un `org.gnome.shell favorite-apps` listesine eklenir
  (Ubuntu dock / Dash to Dock). KDE, XFCE vb. masaüstlerinde bu adım uyarıyla atlanır.
- **Varsayılan tarayıcı:** `xdg-settings set default-web-browser` + `xdg-mime` (http/https/html),
  ardından okunarak doğrulanır.

### Sınırlamalar

- Claude Desktop'ın yalnızca Debian/Ubuntu (beta) paketi var; RPM'de atlanır, yerine `claudecode` önerilir.
- RPM'de Steam, Discord ve NVIDIA için RPM Fusion yalnızca **Fedora**'da otomatik etkinleştirilir.
- Antigravity sürümü ve SHA-256'sı betikte sabittir; yeni sürümde `ortak.sh` güncellenmelidir.
- NVIDIA satırı Linux'ta NVIDIA App değil **sürücüdür**; NVIDIA kartı yoksa atlanır.
- LACT yalnızca `amd64` ve Debian 13+ / Ubuntu 24.04+ (DEB) veya Fedora (RPM) içindir;
  RHEL'de tam GUI paketi yoktur. NVIDIA'da proprietary sürücü + CUDA kitaplıkları gerekir.
- Linux GUI için Python 3 + Tkinter ve grafik bir oturum gerekir; başlatıcı eksik Tkinter'ı
  `python3-tk` / `python3-tkinter` paketiyle kurmayı dener.
