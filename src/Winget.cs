using System;
using System.IO;

namespace OtoKurulum
{
    /// <summary>winget (Windows Paket Yöneticisi) sarmalayıcısı.</summary>
    public static class Winget
    {
        /// <summary>winget bu makinede kullanılabilir mi?</summary>
        public static bool Var;

        /// <summary>winget sürüm metni, ör. "v1.11.510".</summary>
        public static string Surum = "";

        /// <summary>Kullanılan komut (tam yol veya "winget").</summary>
        public static string Yol = "winget";

        /// <summary>"Uygulanabilir güncelleme yok" (0x8A15002B) — zaten kurulu demektir.</summary>
        public const int ZatenKuruluKodu = unchecked((int)0x8A15002B);

        /// <summary>"Paket zaten kurulu" (0x8A150061) — başarılı sayılır.</summary>
        public const int PaketZatenKuruluKodu = unchecked((int)0x8A150061);

        /// <summary>true ise winget hiç kullanılmaz (--wingetsiz): her şey doğrudan indirilir.</summary>
        public static bool DevreDisi;

        private static bool _kesfedildi;
        private static readonly object Sync = new object();

        /// <summary>Çıkış kodu "kuruldu" ya da "zaten kurulu/güncel" anlamına mı geliyor?</summary>
        public static bool BasariliKod(int rc)
        {
            return rc == 0 || rc == ZatenKuruluKodu || rc == PaketZatenKuruluKodu;
        }

        /// <summary>
        /// winget'i bulur ve sürümünü okur. Sonuç önbelleğe alınır (her kurulumda
        /// "winget --version" yeniden çalıştırılmaz); <paramref name="zorla"/> ile yenilenir.
        /// </summary>
        public static bool Kesfet(bool zorla = false)
        {
            lock (Sync)
            {
                if (_kesfedildi && !zorla) return Var;
                KesfetIc();
                _kesfedildi = true;
                return Var;
            }
        }

        private static void KesfetIc()
        {
            Var = false;
            Surum = "";

            if (DevreDisi)
            {
                Log.Warn("winget devre dışı (--wingetsiz): tüm uygulamalar doğrudan indirilecek.");
                return;
            }

            string aday = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WindowsApps\winget.exe");

            Yol = File.Exists(aday) ? aday : "winget";

            string toplanan = "";
            int rc = Surec.Calistir(Yol, "--version", null,
                delegate (string s)
                {
                    if (toplanan.Length < 80) toplanan = (toplanan + " " + s).Trim();
                },
                null, 30000);

            if (rc == 0 && toplanan.Length > 0)
            {
                Var = true;
                Surum = toplanan;
                Log.Info("winget bulundu: {0} ({1})", Surum, Yol);
            }
            else
            {
                Log.Warn("winget bulunamadı; uygulamalar doğrudan indirilerek kurulacak.");
            }
        }

        /// <summary>
        /// Paketi winget ile sessizce kurar (kurulu ise günceller).
        /// Dönüş: süreç çıkış kodu (0 = başarılı).
        /// </summary>
        public static int Kur(Paket p, Func<bool> iptal)
        {
            if (DevreDisi) return -1;
            if (!Var || string.IsNullOrEmpty(p.WingetId)) return -1;

            string argumanlar = string.Format(
                "install --id \"{0}\" --exact --source winget --silent " +
                "--accept-package-agreements --accept-source-agreements --disable-interactivity",
                p.WingetId);

            Log.Ayrinti("winget {0}", argumanlar);

            int rc = Surec.Calistir(Yol, argumanlar, null,
                delegate (string s) { Log.Ayrinti("   {0}", s); },
                iptal, 45 * 60 * 1000);

            Log.Ayrinti("winget çıkış kodu: {0}", rc);
            return rc;
        }
    }
}
