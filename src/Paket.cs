using System;
using System.Collections.Generic;

namespace OtoKurulum
{
    /// <summary>Paketin kurulum türü.</summary>
    public enum PaketTuru
    {
        /// <summary>İndirilen kurulum dosyası sessiz parametrelerle çalıştırılır.</summary>
        Kurulumcu,

        /// <summary>
        /// Tek dosyalık program: doğrulanan dosya <see cref="Paket.HedefYol"/> konumuna
        /// kopyalanır ve klasörü kullanıcı PATH'ine eklenir.
        /// </summary>
        Tasinabilir
    }

    /// <summary>Bir paketin kurulum durumu.</summary>
    public enum PaketDurumu
    {
        Bilinmiyor,
        KuruluDegil,
        Kurulu,
        Kuruluyor,
        Basarili,
        Hatali,
        Iptal
    }

    /// <summary>
    /// Tek bir uygulamanın tanımı: winget kimliği, kurulu algılama kuralları,
    /// doğrudan indirme bağlantısı ve sessiz kurulum parametreleri.
    /// </summary>
    public sealed class Paket
    {
        /// <summary>Komut satırında kullanılan kısa ad (--sec steam,vscode).</summary>
        public string Anahtar;

        /// <summary>Görünen ad.</summary>
        public string Ad;

        /// <summary>Kısa açıklama.</summary>
        public string Aciklama;

        /// <summary>winget paket kimliği (yoksa null: yalnızca doğrudan indirme).</summary>
        public string WingetId;

        /// <summary>Kayıt defterindeki DisplayName ile eşleşen düzenli ifadeler.</summary>
        public string[] KuruluAdlar = new string[0];

        /// <summary>Kurulu sayılmak için yeterli olan dosya yolları (%VAR% genişletilir).</summary>
        public string[] KuruluYollar = new string[0];

        /// <summary>Doğrudan indirme adresi (sabit sürüm veya "latest" bağlantısı).</summary>
        public string IndirmeUrl;

        /// <summary>GitHub deposu (varsa "en son sürüm" buradan bulunur), ör. "cline/cline".</summary>
        public string GitHubRepo;

        /// <summary>GitHub sürüm etiketi öneki (ör. "desktop-v"); null ise ilk sürüm kullanılır.</summary>
        public string GitHubEtiketOneki;

        /// <summary>GitHub varlık (asset) adının sonu, ör. "_x64-setup.exe".</summary>
        public string GitHubVarlikSon;

        /// <summary>İndirilen kurulum dosyasına verilecek ad (boşsa adresten üretilir).</summary>
        public string DosyaAdi;

        /// <summary>Sessiz kurulum parametreleri (winget kullanılamazsa).</summary>
        public string SessizArg;

        /// <summary>
        /// İndirmenin yapılabileceği güvenilir alan adları (alt alan adları dahil).
        /// Yönlendirmeler sonrası ulaşılan son alan adı bu listede değilse indirme reddedilir.
        /// </summary>
        public string[] GuvenilirAlanlar = new string[0];

        /// <summary>
        /// Beklenen dijital imza sahipleri (sertifika konusunda geçmesi gereken ad).
        /// Boş bırakılırsa yalnızca "geçerli imza" aranır.
        /// </summary>
        public string[] Imzacilar = new string[0];

        /// <summary>Bilinen sabit SHA-256 özeti (varsa indirme sonrası karşılaştırılır).</summary>
        public string Sha256;

        /// <summary>Kurulum türü (varsayılan: kurulum dosyası çalıştırılır).</summary>
        public PaketTuru Tur = PaketTuru.Kurulumcu;

        /// <summary>
        /// Taşınabilir pakette dosyanın kopyalanacağı hedef yol (%VAR% genişletilir).
        /// Örn. <c>%UserProfile%\.local\bin\claude.exe</c>
        /// </summary>
        public string HedefYol;

        /// <summary>
        /// true ise dijital imza aranmaz; alan adı + SHA-256 doğrulaması yeterli sayılır.
        /// Yalnızca üreticinin imzalamadığı resmî taşınabilir araçlar için kullanılır;
        /// bu durumda sabit SHA-256 zorunludur.
        /// </summary>
        public bool ImzaGerekmez;

        /// <summary>Kurulum için yönetici yetkisi gerekli mi?</summary>
        public bool YoneticiGerekir;

        /// <summary>İndirme başarısız olursa kullanıcıya gösterilecek web adresi.</summary>
        public string WebSayfasi;

        // ---- kısayol / görev çubuğu / varsayılan uygulama ----

        /// <summary>
        /// Başlat menüsünde uygulamanın kısayolunu bulmak için ad kalıpları
        /// (.lnk dosya adı, uzantısız). Bulunan kısayol masaüstüne kopyalanır ve
        /// görev çubuğuna sabitlenir.
        /// </summary>
        public string[] KisayolAdlari = new string[0];

        /// <summary>
        /// Başlat menüsünde kısayol yoksa yenisini oluşturmak için programın olası
        /// yolları (%VAR% genişletilir; ilk bulunan kullanılır).
        /// </summary>
        public string[] ProgramYollari = new string[0];

        /// <summary>Oluşturulan kısayola verilecek parametreler (ör. Discord: --processStart).</summary>
        public string ProgramArg;

        /// <summary>true ise kısayol oluşturulmaz / sabitlenmez (ör. komut satırı araçları).</summary>
        public bool KisayolYok;

        /// <summary>true ise kurulumdan sonra varsayılan web tarayıcısı yapılır.</summary>
        public bool VarsayilanTarayici;

        // ---- çalışma zamanı durumu ----
        public PaketDurumu Durum;
        public string Surum;
        public string SonMesaj;

        public Paket()
        {
            Durum = PaketDurumu.Bilinmiyor;
            Surum = "";
            SonMesaj = "";
        }

        /// <summary>Listede gösterilen kısa durum metni.</summary>
        public string DurumMetni()
        {
            switch (Durum)
            {
                case PaketDurumu.Kurulu:
                    return string.IsNullOrEmpty(Surum) ? "Kurulu" : "Kurulu · " + Surum;
                case PaketDurumu.KuruluDegil:
                    return "Kurulu değil";
                case PaketDurumu.Kuruluyor:
                    return "Kuruluyor...";
                case PaketDurumu.Basarili:
                    return "Tamamlandı";
                case PaketDurumu.Hatali:
                    return "Hata";
                case PaketDurumu.Iptal:
                    return "İptal edildi";
                default:
                    return "Kontrol ediliyor...";
            }
        }

        /// <summary>Katalog: uygulamanın kurabileceği tüm paketler.</summary>
        public static List<Paket> Katalog()
        {
            List<Paket> liste = new List<Paket>();

            // 1) Steam -------------------------------------------------------
            liste.Add(new Paket
            {
                Anahtar = "steam",
                Ad = "Steam",
                Aciklama = "Oyun mağazası ve kütüphane yöneticisi",
                WingetId = "Valve.Steam",
                KuruluAdlar = new string[] { "^Steam$", "^Steam \\d" },
                KuruluYollar = new string[]
                {
                    "%ProgramFiles(x86)%\\Steam\\steam.exe",
                    "%ProgramFiles%\\Steam\\steam.exe"
                },
                IndirmeUrl = "https://cdn.akamai.steamstatic.com/client/installer/SteamSetup.exe",
                DosyaAdi = "SteamSetup.exe",
                SessizArg = "/S",
                GuvenilirAlanlar = new string[] { "steamstatic.com", "steampowered.com", "akamaihd.net" },
                Imzacilar = new string[] { "Valve Corp." },
                KisayolAdlari = new string[] { "^Steam$" },
                ProgramYollari = new string[]
                {
                    "%ProgramFiles(x86)%\\Steam\\steam.exe",
                    "%ProgramFiles%\\Steam\\steam.exe"
                },
                YoneticiGerekir = true,
                WebSayfasi = "https://store.steampowered.com/about/"
            });

            // 2) Visual Studio Code -----------------------------------------
            liste.Add(new Paket
            {
                Anahtar = "vscode",
                Ad = "Visual Studio Code",
                Aciklama = "Kod editörü (kullanıcı kurulumu)",
                WingetId = "Microsoft.VisualStudioCode",
                KuruluAdlar = new string[] { "^Microsoft Visual Studio Code" },
                KuruluYollar = new string[]
                {
                    "%LocalAppData%\\Programs\\Microsoft VS Code\\Code.exe",
                    "%ProgramFiles%\\Microsoft VS Code\\Code.exe"
                },
                IndirmeUrl = "https://update.code.visualstudio.com/latest/win32-x64-user/stable",
                DosyaAdi = "VSCodeUserSetup-x64.exe",
                SessizArg = "/VERYSILENT /NORESTART /MERGETASKS=!runcode",
                GuvenilirAlanlar = new string[] { "visualstudio.com", "microsoft.com" },
                Imzacilar = new string[] { "Microsoft Corporation" },
                KisayolAdlari = new string[] { "^Visual Studio Code$" },
                ProgramYollari = new string[]
                {
                    "%LocalAppData%\\Programs\\Microsoft VS Code\\Code.exe",
                    "%ProgramFiles%\\Microsoft VS Code\\Code.exe"
                },
                YoneticiGerekir = false,
                WebSayfasi = "https://code.visualstudio.com/download"
            });

            // 3) Firefox Developer Edition -----------------------------------
            liste.Add(new Paket
            {
                Anahtar = "firefox",
                Ad = "Firefox Developer Edition",
                Aciklama = "Web geliştiricileri için Firefox (DevTools, ayrı profil)",
                WingetId = "Mozilla.Firefox.DeveloperEdition",
                KuruluAdlar = new string[]
                {
                    "^Firefox Developer Edition",
                    "^Mozilla Firefox Developer Edition"
                },
                KuruluYollar = new string[]
                {
                    "%ProgramFiles%\\Firefox Developer Edition\\firefox.exe",
                    "%ProgramFiles(x86)%\\Firefox Developer Edition\\firefox.exe"
                },
                IndirmeUrl = "https://download.mozilla.org/?product=firefox-devedition-latest-ssl&os=win64&lang=en-US",
                DosyaAdi = "FirefoxDeveloperEditionSetup.exe",
                SessizArg = "/S",
                GuvenilirAlanlar = new string[] { "mozilla.org", "mozilla.net", "mozilla.com" },
                Imzacilar = new string[] { "Mozilla Corporation" },
                KisayolAdlari = new string[] { "^Firefox Developer Edition$" },
                ProgramYollari = new string[]
                {
                    "%ProgramFiles%\\Firefox Developer Edition\\firefox.exe",
                    "%ProgramFiles(x86)%\\Firefox Developer Edition\\firefox.exe"
                },
                VarsayilanTarayici = true,
                YoneticiGerekir = true,
                WebSayfasi = "https://www.mozilla.org/firefox/developer/"
            });

            // 4) OpenCode (masaüstü arayüz) ---------------------------------
            liste.Add(new Paket
            {
                Anahtar = "opencode",
                Ad = "OpenCode GUI",
                Aciklama = "Açık kaynak AI kodlama ajanı — masaüstü sürümü",
                WingetId = "Anomaly.OpenCode.Desktop",
                KuruluAdlar = new string[] { "^OpenCode" },
                KuruluYollar = new string[]
                {
                    "%LocalAppData%\\Programs\\ai.opencode.desktop\\OpenCode.exe"
                },
                IndirmeUrl = "https://opencode.ai/files/bin/2.4.5/opencode-desktop-win-x64.exe",
                DosyaAdi = "opencode-desktop-win-x64.exe",
                GitHubRepo = "anomalyco/opencode",
                GitHubVarlikSon = "opencode-desktop-win-x64.exe",
                SessizArg = "/S",
                GuvenilirAlanlar = new string[] { "github.com", "githubusercontent.com", "opencode.ai" },
                Imzacilar = new string[] { "Anomaly Innovations" },
                KisayolAdlari = new string[] { "^OpenCode$" },
                ProgramYollari = new string[]
                {
                    "%LocalAppData%\\Programs\\ai.opencode.desktop\\OpenCode.exe"
                },
                YoneticiGerekir = false,
                WebSayfasi = "https://opencode.ai/download"
            });

            // 5) Cline (masaüstü arayüz) ------------------------------------
            liste.Add(new Paket
            {
                Anahtar = "cline",
                Ad = "Cline GUI",
                Aciklama = "Cline kodlama ajanının masaüstü uygulaması",
                WingetId = "Cline.ClineDesktop",
                KuruluAdlar = new string[] { "^Cline$" },
                KuruluYollar = new string[]
                {
                    "%LocalAppData%\\Cline\\cline-app.exe"
                },
                IndirmeUrl = "https://github.com/cline/cline/releases/download/desktop-v0.0.51/Cline_0.0.51_x64-setup.exe",
                DosyaAdi = "Cline-setup.exe",
                GitHubRepo = "cline/cline",
                GitHubEtiketOneki = "desktop-v",
                GitHubVarlikSon = "_x64-setup.exe",
                SessizArg = "/S",
                GuvenilirAlanlar = new string[] { "github.com", "githubusercontent.com" },
                Imzacilar = new string[] { "Cline Bot Inc." },
                KisayolAdlari = new string[] { "^Cline$" },
                ProgramYollari = new string[] { "%LocalAppData%\\Cline\\cline-app.exe" },
                YoneticiGerekir = false,
                WebSayfasi = "https://cline.bot/desktop"
            });

            // 6) Antigravity (Google — ajan masaüstü uygulaması, IDE'den bağımsız) --
            // Not: "Antigravity IDE" (Google.AntigravityIDE) ayrı bir pakettir.
            liste.Add(new Paket
            {
                Anahtar = "antigravity",
                Ad = "Antigravity GUI",
                Aciklama = "Google'ın AI ajan masaüstü uygulaması (Antigravity 2.0)",
                WingetId = "Google.Antigravity",
                // electron-builder kaydı: "Antigravity 2.38.0" (IDE'nin "Antigravity IDE" kaydıyla karışmaz)
                KuruluAdlar = new string[] { "^Antigravity \\d" },
                KuruluYollar = new string[]
                {
                    "%LocalAppData%\\Programs\\Antigravity\\Antigravity.exe"
                },
                IndirmeUrl = "https://storage.googleapis.com/antigravity-public/antigravity-hub/2.38.0-4725664708952064/windows-x64/Antigravity-x64.exe",
                DosyaAdi = "Antigravity-x64.exe",
                SessizArg = "/S",
                GuvenilirAlanlar = new string[] { "storage.googleapis.com" },
                Imzacilar = new string[] { "Google LLC" },
                Sha256 = "4f083e3856f7f4741baa797a355bac443ba4207e9d4b87ec8fae424842098d5d",
                KisayolAdlari = new string[] { "^Antigravity$" },
                ProgramYollari = new string[]
                {
                    "%LocalAppData%\\Programs\\Antigravity\\Antigravity.exe"
                },
                YoneticiGerekir = false,
                WebSayfasi = "https://antigravity.google/download"
            });

            // 7) Claude Code (terminal ajanı — tek dosyalık taşınabilir araç) --
            liste.Add(new Paket
            {
                Anahtar = "claudecode",
                Ad = "Claude Code",
                Aciklama = "Anthropic'in terminal tabanlı AI kodlama ajanı (CLI)",
                WingetId = "Anthropic.ClaudeCode",
                Tur = PaketTuru.Tasinabilir,
                KuruluAdlar = new string[] { "^Claude Code$" },
                KuruluYollar = new string[]
                {
                    "%UserProfile%\\.local\\bin\\claude.exe",
                    "%LocalAppData%\\Microsoft\\WinGet\\Links\\claude.exe"
                },
                IndirmeUrl = "https://downloads.claude.ai/claude-code-releases/2.1.334/win32-x64/claude.exe",
                DosyaAdi = "claude-code-2.1.334.exe",
                HedefYol = "%UserProfile%\\.local\\bin\\claude.exe",
                SessizArg = null,
                GuvenilirAlanlar = new string[] { "claude.ai", "anthropic.com" },
                Imzacilar = new string[] { "Anthropic" },
                ImzaGerekmez = true,   // imza varsa yine doğrulanır; yoksa SHA-256 esas alınır
                KisayolYok = true,     // komut satırı aracı: masaüstü/görev çubuğu kısayolu yok
                Sha256 = "2d475c75332dfeb351a5b3596afdef2d9c9a221364b8c975c52bf350a3f62886",
                YoneticiGerekir = false,
                WebSayfasi = "https://code.claude.com/docs/en/setup"
            });

            // 8) Claude (masaüstü uygulaması — Claude Code GUI) --------------
            // Claude Code'un masaüstü/GUI deneyimi resmî Claude uygulamasında sunulur.
            liste.Add(new Paket
            {
                Anahtar = "claude",
                Ad = "Claude Desktop",
                Aciklama = "Claude Code'lu resmî masaüstü uygulaması (GUI)",
                WingetId = "Anthropic.Claude",
                KuruluAdlar = new string[] { "^Claude$", "^Claude Desktop" },
                KuruluYollar = new string[]
                {
                    "%LocalAppData%\\AnthropicClaude\\Update.exe",
                    "%LocalAppData%\\AnthropicClaude\\claude.exe",
                    "%LocalAppData%\\Programs\\Claude\\Claude.exe"
                },
                IndirmeUrl = "https://downloads.claude.ai/releases/win32/x64/18.19841.1/Claude-8de9990d09702d40816f7eba4cbf8cdb52d52f5b.exe",
                DosyaAdi = "ClaudeSetup.exe",
                SessizArg = "--silent",
                GuvenilirAlanlar = new string[] { "claude.ai", "anthropic.com" },
                Imzacilar = new string[] { "Anthropic" },
                Sha256 = "6d49474f17c8b6ce3ea6583ec70c5f2dfa0a4b0eaeb40d2120eecead92510ee6",
                KisayolAdlari = new string[] { "^Claude$" },
                ProgramYollari = new string[]
                {
                    "%LocalAppData%\\AnthropicClaude\\claude.exe",
                    "%LocalAppData%\\Programs\\Claude\\Claude.exe"
                },
                YoneticiGerekir = false,
                WebSayfasi = "https://claude.ai/download"
            });

            // 9) Discord ----------------------------------------------------
            liste.Add(new Paket
            {
                Anahtar = "discord",
                Ad = "Discord",
                Aciklama = "Sohbet, topluluk ve sesli görüşme",
                WingetId = "Discord.Discord",
                KuruluAdlar = new string[] { "^Discord$", "^Discord \\d" },
                KuruluYollar = new string[]
                {
                    "%LocalAppData%\\Discord\\Update.exe"
                },
                IndirmeUrl = "https://stable.dl2.discordapp.net/distro/app/stable/win/x64/1.0.9271/DiscordSetup.exe",
                DosyaAdi = "DiscordSetup.exe",
                SessizArg = "--silent",
                GuvenilirAlanlar = new string[] { "discordapp.net", "discordapp.com", "discord.com" },
                Imzacilar = new string[] { "Discord Inc." },
                KisayolAdlari = new string[] { "^Discord$" },
                ProgramYollari = new string[] { "%LocalAppData%\\Discord\\Update.exe" },
                ProgramArg = "--processStart Discord.exe",
                YoneticiGerekir = false,
                WebSayfasi = "https://discord.com/download"
            });

            // 10) NVIDIA App -------------------------------------------------
            // winget deposunda paketi yok; yalnızca doğrudan indirme kullanılır.
            liste.Add(new Paket
            {
                Anahtar = "nvidia",
                Ad = "NVIDIA App",
                Aciklama = "Ekran kartı sürücüsü ve oyun optimizasyonu (NVIDIA GPU)",
                WingetId = null,
                KuruluAdlar = new string[] { "^NVIDIA App" },
                KuruluYollar = new string[]
                {
                    "%ProgramFiles%\\NVIDIA Corporation\\NVIDIA App\\CEF\\NVIDIA App.exe",
                    "%ProgramFiles%\\NVIDIA Corporation\\NVIDIA App\\nvtray.exe"
                },
                IndirmeUrl = "https://us.download.nvidia.com/nvapp/client/11.0.9.565/NVIDIA_app_v11.0.9.565.exe",
                DosyaAdi = "NVIDIA_app.exe",
                SessizArg = "-s",
                GuvenilirAlanlar = new string[] { "nvidia.com" },
                Imzacilar = new string[] { "NVIDIA Corporation" },
                KisayolAdlari = new string[] { "^NVIDIA App$" },
                ProgramYollari = new string[]
                {
                    "%ProgramFiles%\\NVIDIA Corporation\\NVIDIA App\\CEF\\NVIDIA App.exe"
                },
                Sha256 = "d70cc78e9f4d89326dd106bdaeaa01c190b9354afa3136f6543c64743139576a",
                YoneticiGerekir = true,
                WebSayfasi = "https://www.nvidia.com/en-us/software/nvidia-app/"
            });

            // 11) Google Chrome ----------------------------------------------
            liste.Add(new Paket
            {
                Anahtar = "chrome",
                Ad = "Google Chrome",
                Aciklama = "Google'ın web tarayıcısı",
                WingetId = "Google.Chrome",
                KuruluAdlar = new string[] { "^Google Chrome$", "^Google Chrome \\d" },
                KuruluYollar = new string[]
                {
                    "%ProgramFiles%\\Google\\Chrome\\Application\\chrome.exe",
                    "%ProgramFiles(x86)%\\Google\\Chrome\\Application\\chrome.exe",
                    "%LocalAppData%\\Google\\Chrome\\Application\\chrome.exe"
                },
                IndirmeUrl = "https://dl.google.com/chrome/install/latest/chrome_installer.exe",
                DosyaAdi = "ChromeSetup.exe",
                SessizArg = "/silent /install",
                GuvenilirAlanlar = new string[] { "dl.google.com", "google.com", "gvt1.com" },
                Imzacilar = new string[] { "Google LLC" },
                KisayolAdlari = new string[] { "^Google Chrome$" },
                ProgramYollari = new string[]
                {
                    "%ProgramFiles%\\Google\\Chrome\\Application\\chrome.exe",
                    "%ProgramFiles(x86)%\\Google\\Chrome\\Application\\chrome.exe",
                    "%LocalAppData%\\Google\\Chrome\\Application\\chrome.exe"
                },
                YoneticiGerekir = true,
                WebSayfasi = "https://www.google.com/chrome/"
            });

            return liste;
        }
    }
}
