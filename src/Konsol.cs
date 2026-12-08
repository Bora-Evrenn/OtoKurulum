using System;
using System.Collections.Generic;
using System.Text;

namespace OtoKurulum
{
    /// <summary>
    /// Komut satırı (sessiz) kip: --hepsi / --sec steam,discord / --liste.
    /// Otomatik kurulum betikleri ve .bat dosyaları için kullanılır.
    /// </summary>
    public static class Konsol
    {
        /// <summary>
        /// Komut satırı kipi mi isteniyor? Not: "--secim" burada YOK; arayüz kendini yönetici
        /// olarak yeniden başlatırken "--secim ... --baslat" kullanır ve arayüz açılmalıdır.
        /// </summary>
        public static bool IstekMi(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--hepsi" || a == "--sec" || a == "--liste" || a == "--guvenlik" ||
                    a == "--cli" || a == "--yardim" || a == "-h" || a == "/?" ||
                    a == "--kisayol-uygula" || a == "--sabitleme-kaldir")
                    return true;
            }
            return false;
        }

        /// <summary>Arayüz ve konsolun ortak seçenekleri (kısayol, sabitleme, varsayılan tarayıcı).</summary>
        public static void OrtakSecenekleriOku(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--kisayolsuz") Kisayol.Masaustu = false;
                else if (a == "--sabitlemesiz") Kisayol.GorevCubugu = false;
                else if (a == "--varsayilan-yok") Varsayilan.Etkin = false;
            }
        }

        public static int Calistir(string[] args)
        {
            Log.Message += delegate (string satir) { Console.WriteLine(satir); };

            bool bekle = false;
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], "--bekle", StringComparison.OrdinalIgnoreCase)) bekle = true;

            int kod = CalistirIc(args);

            // Yönetici olarak açılan yeni konsol penceresi sonuç okunmadan kapanmasın.
            if (bekle)
            {
                Console.WriteLine();
                Console.WriteLine("Kapatmak için bir tuşa basın...");
                try { Console.ReadKey(true); }
                catch { }
            }
            return kod;
        }

        private static int CalistirIc(string[] args)
        {
            Baslik();

            List<Paket> katalog = Paket.Katalog();
            List<Paket> secili = new List<Paket>();

            bool hepsi = false;
            bool liste = false;
            bool guvenlik = false;
            bool yukseltmeYok = false;
            bool kisayolUygula = false;
            bool sabitlemeKaldir = false;
            string secimMetni = null;

            OrtakSecenekleriOku(args);

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--hepsi") hepsi = true;
                else if (a == "--liste") liste = true;
                else if (a == "--guvenlik") guvenlik = true;
                else if (a == "--yonetici-yok") yukseltmeYok = true;
                else if (a == "--wingetsiz") Winget.DevreDisi = true;
                else if (a == "--dogrulama-yok") Guvenlik.Zorunlu = false;
                else if (a == "--sadece-indir") Kurulum.SadeceIndir = true;
                else if (a == "--kisayol-uygula") kisayolUygula = true;
                else if (a == "--sabitleme-kaldir") sabitlemeKaldir = true;
                else if ((a == "--sec" || a == "--secim") && i + 1 < args.Length) secimMetni = args[++i];
            }

            if (liste)
            {
                DurumTablosu(katalog);
                return 0;
            }

            if (guvenlik)
            {
                GuvenlikTablosu(katalog);
                return 0;
            }

            if (sabitlemeKaldir)
            {
                if (!yukseltmeYok && !Yonetici.Yetkili())
                    return Yukselt(args) ? 0 : 1;
                return Kisayol.PolitikayiKaldir() ? 0 : 1;
            }

            if (hepsi || (kisayolUygula && string.IsNullOrEmpty(secimMetni)))
            {
                secili.AddRange(katalog);
            }
            else if (!string.IsNullOrEmpty(secimMetni))
            {
                string[] parcalar = secimMetni.Split(new char[] { ',', ';', ' ' },
                    StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parcalar.Length; i++)
                {
                    Paket p = Bul(katalog, parcalar[i]);
                    if (p == null)
                    {
                        Console.WriteLine("Bilinmeyen uygulama: " + parcalar[i]);
                        Console.WriteLine("Geçerli anahtarlar: " + Anahtarlar(katalog));
                        return 1;
                    }
                    if (!secili.Contains(p)) secili.Add(p);
                }
            }
            else
            {
                Kullanim();
                DurumTablosu(katalog);
                return 0;
            }

            if (secili.Count == 0)
            {
                Console.WriteLine("Kurulacak uygulama seçilmedi.");
                return 1;
            }

            if (kisayolUygula)
                return KisayollariUygula(secili, args, yukseltmeYok);

            // Görev çubuğu sabitlemesi de (kullanıcı ilkesi) yönetici gerektirir.
            bool yoneticiGerekli = Yonetici.Gerekli(secili) || Kisayol.GorevCubugu;
            if (!yukseltmeYok && !Yonetici.Yetkili() && yoneticiGerekli)
            {
                if (Yukselt(args)) return 0;
                Console.WriteLine("Yükseltme yapılamadı; mevcut yetkiyle devam ediliyor.");
            }

            Console.WriteLine();
            Console.WriteLine("Kurulacak: " + Adlar(secili));
            Console.WriteLine();

            Kurulum kurulum = new Kurulum(secili);
            kurulum.Ilerleme += delegate (int yuzde, string metin)
            {
                Console.WriteLine("[{0,3}%] {1}", yuzde, metin);
            };

            bool basarili = kurulum.Baslat();

            Console.WriteLine();
            Console.WriteLine(string.Format("Sonuç: {0} başarılı, {1} başarısız.",
                kurulum.BasariliSayisi, kurulum.HataliSayisi));
            Console.WriteLine("Günlük dosyası: " + Log.LogFilePath);

            return basarili ? 0 : 2;
        }

        /// <summary>
        /// Kurulum yapmadan, zaten kurulu uygulamalar için masaüstü kısayolu, görev çubuğu
        /// sabitlemesi ve varsayılan tarayıcı ayarını uygular (--kisayol-uygula).
        /// </summary>
        private static int KisayollariUygula(List<Paket> secili, string[] args, bool yukseltmeYok)
        {
            if (!yukseltmeYok && !Yonetici.Yetkili() && Kisayol.GorevCubugu)
            {
                if (Yukselt(args)) return 0;
                Console.WriteLine("Yükseltme yapılamadı; görev çubuğu sabitlemesi atlanabilir.");
            }

            Algilama.DurumlariTazele(secili);
            List<Paket> kurulu = new List<Paket>();
            for (int i = 0; i < secili.Count; i++)
                if (secili[i].Durum == PaketDurumu.Kurulu) kurulu.Add(secili[i]);

            if (kurulu.Count == 0)
            {
                Console.WriteLine("Seçilenler arasında kurulu uygulama yok.");
                return 1;
            }

            Console.WriteLine("Kısayollar uygulanıyor: " + Adlar(kurulu));
            Kurulum.SonIslemler(kurulu);
            Console.WriteLine("Günlük dosyası: " + Log.LogFilePath);
            return 0;
        }

        /// <summary>
        /// Aynı parametrelerle yönetici olarak yeniden başlatır (UAC). Tüm bayraklar korunur;
        /// yeni pencere sonuç okunmadan kapanmasın diye --bekle eklenir.
        /// </summary>
        private static bool Yukselt(string[] args)
        {
            Console.WriteLine("Yönetici izni gerekiyor; UAC istemi gösteriliyor...");
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < args.Length; i++)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Tirnakla(args[i]));
            }
            sb.Append(" --yonetici-yok --bekle");
            return Yonetici.YenidenBaslat(sb.ToString());
        }

        /// <summary>Komut satırı parametresini Windows kurallarına göre tırnaklar.</summary>
        private static string Tirnakla(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new char[] { ' ', '\t', '"' }) < 0) return a;
            StringBuilder sb = new StringBuilder("\"");
            int ters = 0;
            foreach (char c in a)
            {
                if (c == '\\') { ters++; continue; }
                if (c == '"') { sb.Append('\\', ters * 2 + 1); sb.Append('"'); }
                else { sb.Append('\\', ters); sb.Append(c); }
                ters = 0;
            }
            sb.Append('\\', ters * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private static void Baslik()
        {
            Console.WriteLine("===============================================");
            Console.WriteLine("  OtoKurulum — toplu uygulama kurulumu");
            Console.WriteLine("===============================================");
        }

        private static void Kullanim()
        {
            Console.WriteLine();
            Console.WriteLine("Kullanım:");
            Console.WriteLine("  OtoKurulum-cli.exe --hepsi                 Tüm uygulamaları kur");
            Console.WriteLine("  OtoKurulum-cli.exe --sec steam,discord     Yalnızca seçilenleri kur");
            Console.WriteLine("  OtoKurulum-cli.exe --liste                 Kurulu durumları listele");
            Console.WriteLine("  OtoKurulum-cli.exe --guvenlik              Kaynak/imza politikasını göster");
            Console.WriteLine("  OtoKurulum-cli.exe --kisayol-uygula        Kurulu uygulamalara kısayol/sabitleme uygula");
            Console.WriteLine("  OtoKurulum-cli.exe --sabitleme-kaldir      OtoKurulum'un görev çubuğu politikasını kaldır");
            Console.WriteLine();
            Console.WriteLine("Seçenekler:");
            Console.WriteLine("  --wingetsiz       winget'i kullanma, doğrudan indir");
            Console.WriteLine("  --yonetici-yok    UAC ile yeniden başlatmayı deneme");
            Console.WriteLine("  --dogrulama-yok   imza/özet doğrulaması başarısız olsa da devam et (riskli)");
            Console.WriteLine("  --sadece-indir    indir + doğrula, kurulumu çalıştırma");
            Console.WriteLine("  --kisayolsuz      masaüstü kısayolu oluşturma");
            Console.WriteLine("  --sabitlemesiz    görev çubuğuna sabitleme");
            Console.WriteLine("  --varsayilan-yok  Firefox Developer Edition'ı varsayılan tarayıcı yapma");
            Console.WriteLine();
            Console.WriteLine("Anahtarlar: " + Anahtarlar(Paket.Katalog()));
            Console.WriteLine();
        }

        private static void DurumTablosu(List<Paket> katalog)
        {
            Algilama.DurumlariTazele(katalog);

            Console.WriteLine();
            Console.WriteLine(string.Format("{0,-12} {1,-26} {2,-18} {3}",
                "ANAHTAR", "UYGULAMA", "DURUM", "KAYNAK"));
            Console.WriteLine(new string('-', 78));

            for (int i = 0; i < katalog.Count; i++)
            {
                Paket p = katalog[i];
                string durum = p.Durum == PaketDurumu.Kurulu ? "kurulu " + p.Surum : "kurulu değil";
                string kaynak = string.IsNullOrEmpty(p.WingetId) ? "doğrudan indirme" : "winget";
                Console.WriteLine(string.Format("{0,-12} {1,-26} {2,-18} {3}",
                    p.Anahtar, Kisa(p.Ad, 26), Kisa(durum, 18), kaynak));
            }
            Console.WriteLine();
        }

        /// <summary>Her paketin kaynak/imza politikasını yazar (--guvenlik).</summary>
        private static void GuvenlikTablosu(List<Paket> katalog)
        {
            Console.WriteLine();
            Console.WriteLine("GÜVENİLİRLİK POLİTİKASI (her indirme sonrası uygulanır)");
            Console.WriteLine(new string('=', 78));

            for (int i = 0; i < katalog.Count; i++)
            {
                Paket p = katalog[i];
                Console.WriteLine();
                Console.WriteLine(string.Format("[{0}] {1}", p.Anahtar, p.Ad));
                Console.WriteLine("  Kaynak      : winget" + (string.IsNullOrEmpty(p.WingetId)
                    ? " YOK (doğrudan indirme)" : " -> " + p.WingetId));
                Console.WriteLine("  Tür         : " + (p.Tur == PaketTuru.Tasinabilir
                    ? "taşınabilir (tek dosya kopyalanır" +
                      (string.IsNullOrEmpty(p.HedefYol) ? ")" : " -> " + p.HedefYol + ")")
                    : "kurulum dosyası çalıştırılır"));
                Console.WriteLine("  İzinli alan : " + (p.GuvenilirAlanlar.Length == 0
                    ? "(tanımsız!)" : string.Join(", ", p.GuvenilirAlanlar)));
                Console.WriteLine("  Beklenen imza: " + (p.Imzacilar.Length == 0
                    ? "(yalnızca geçerli imza aranır)" : string.Join(" | ", p.Imzacilar)));
                Console.WriteLine("  SHA-256     : " + (string.IsNullOrEmpty(p.Sha256)
                    ? "GitHub özeti (varsa) / imza ile doğrulanır" : p.Sha256));
                Console.WriteLine("  İndirme adresi: " + (p.IndirmeUrl ?? "-"));
            }

            Console.WriteLine();
            Console.WriteLine("Doğrulama zorunlu: " + (Guvenlik.Zorunlu ? "EVET" : "HAYIR (--dogrulama-yok)"));
            Console.WriteLine("Doğrulanamayan dosyalar KURULMAZ. Kurallar yenilenen sürümler için");
            Console.WriteLine("alan adı + Authenticode imzasına dayanır (hash tek başına yeterli değildir).");
            Console.WriteLine();
        }

        private static string Kisa(string metin, int uzunluk)
        {
            if (metin == null) return "";
            if (metin.Length <= uzunluk) return metin;
            return metin.Substring(0, uzunluk - 1) + "…";
        }

        private static Paket Bul(List<Paket> katalog, string anahtar)
        {
            // 1) tam anahtar veya tam ad eşleşmesi
            for (int i = 0; i < katalog.Count; i++)
            {
                Paket p = katalog[i];
                if (string.Equals(p.Anahtar, anahtar, StringComparison.OrdinalIgnoreCase)) return p;
                if (string.Equals(p.Ad, anahtar, StringComparison.OrdinalIgnoreCase)) return p;
            }

            // 2) adı bu ifadeyle başlayan
            for (int i = 0; i < katalog.Count; i++)
            {
                Paket p = katalog[i];
                if (p.Ad.StartsWith(anahtar, StringComparison.OrdinalIgnoreCase)) return p;
            }

            // 3) adı bu ifadeyi içeren (en son çare)
            for (int i = 0; i < katalog.Count; i++)
            {
                Paket p = katalog[i];
                if (p.Ad.IndexOf(anahtar, StringComparison.OrdinalIgnoreCase) >= 0) return p;
            }

            return null;
        }

        private static string Anahtarlar(List<Paket> katalog)
        {
            string[] dizi = new string[katalog.Count];
            for (int i = 0; i < katalog.Count; i++) dizi[i] = katalog[i].Anahtar;
            return string.Join(",", dizi);
        }

        private static string Adlar(List<Paket> paketler)
        {
            string[] dizi = new string[paketler.Count];
            for (int i = 0; i < paketler.Count; i++) dizi[i] = paketler[i].Ad;
            return string.Join(", ", dizi);
        }
    }
}
