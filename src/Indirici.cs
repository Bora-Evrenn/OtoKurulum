using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace OtoKurulum
{
    /// <summary>
    /// winget kullanılamadığında devreye giren doğrudan indirici.
    /// Sabit bağlantı yerine GitHub deposu tanımlıysa "en son sürüm" bulunur.
    /// </summary>
    public static class Indirici
    {
        private const string TarayiciUa = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) OtoKurulum/1.0";

        /// <summary>İndirme yapılmadan önce TLS 1.2/1.3 desteğini açar.</summary>
        static Indirici()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    ServicePointManager.SecurityProtocol | (SecurityProtocolType)3072;
            }
            catch { }
        }

        public static string IndirmeDizini
        {
            get
            {
                string dir = Path.Combine(Path.GetTempPath(), "OtoKurulum");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        /// <summary>Paketin kurulum dosyasını indirir; kaynak alan adı ve özet bilgisiyle birlikte döner.</summary>
        public static Indirme Indir(Paket p, Action<int, string> ilerleme, Func<bool> iptal)
        {
            GitHubVarlik hedef = AdresCoz(p);
            if (hedef == null || string.IsNullOrEmpty(hedef.Adres))
                throw new InvalidOperationException("İndirme adresi bulunamadı.");

            Uri adresUri;
            if (!Uri.TryCreate(hedef.Adres, UriKind.Absolute, out adresUri))
                throw new InvalidOperationException("Geçersiz indirme adresi: " + hedef.Adres);

            if (!string.Equals(adresUri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Yalnızca HTTPS üzerinden indirme yapılır: " + hedef.Adres);

            string dosya = Path.Combine(IndirmeDizini, DosyaAdi(p, hedef.Adres));

            // Sabit özeti bilinen pakette daha önce indirilmiş dosya doğruysa yeniden indirme
            if (!string.IsNullOrEmpty(hedef.Sha256) && File.Exists(dosya))
            {
                try
                {
                    string mevcutOzet = Guvenlik.Sha256(dosya);
                    if (string.Equals(mevcutOzet, hedef.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        Log.Info("{0}: daha önce indirilen dosya özeti doğrulandı, yeniden indirilmiyor ({1} MB).",
                            p.Ad, Mb(new FileInfo(dosya).Length));

                        Indirme hazir = new Indirme();
                        hazir.Dosya = dosya;
                        hazir.Adres = hedef.Adres;
                        hazir.Alan = adresUri.Host;
                        hazir.Sha256 = mevcutOzet;
                        hazir.BeklenenSha256 = hedef.Sha256;
                        return hazir;
                    }
                    Log.Ayrinti("Var olan dosyanın özeti beklenenden farklı; yeniden indirilecek.");
                }
                catch (Exception ex)
                {
                    Log.Ayrinti("Var olan dosya okunamadı ({0}); yeniden indirilecek.", ex.Message);
                }
            }

            // Her süreç kendi geçici dosyasına indirir (eşzamanlı çalışmada kilit çakışması olmaz)
            string gecici = dosya + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".indiriliyor";

            Indirme sonuc = new Indirme();
            sonuc.Adres = hedef.Adres;
            sonuc.Dosya = gecici;
            sonuc.BeklenenSha256 = hedef.Sha256;

            Log.Info("{0} indiriliyor: {1}", p.Ad, hedef.Adres);

            HttpWebRequest istek = (HttpWebRequest)WebRequest.Create(adresUri);
            istek.UserAgent = TarayiciUa;
            istek.Timeout = 60000;
            istek.ReadWriteTimeout = 120000;
            istek.AllowAutoRedirect = true;

            try
            {
                using (HttpWebResponse yanit = (HttpWebResponse)istek.GetResponse())
                {
                    sonuc.Alan = yanit.ResponseUri.Host;

                    // Yönlendirmeler sonrası ulaşılan alan adı beyaz listede olmalı
                    if (!Guvenlik.AlanGuvenilirMi(sonuc.Alan, p.GuvenilirAlanlar))
                        throw new InvalidOperationException(string.Format(
                            "İndirme güvenilir olmayan bir alan adına yönlendi: {0} " +
                            "(izinli: {1})", sonuc.Alan, string.Join(", ", p.GuvenilirAlanlar)));

                    Log.Ayrinti("son alan adı: {0} — güvenilir listede.", sonuc.Alan);

                    using (Stream akis = yanit.GetResponseStream())
                    using (FileStream fs = new FileStream(gecici, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        long toplam = yanit.ContentLength;
                        byte[] tampon = new byte[81920];
                        long alinan = 0;
                        int sonYuzde = -1;
                        int n;
                        DateTime sonBildirim = DateTime.MinValue;

                        while ((n = akis.Read(tampon, 0, tampon.Length)) > 0)
                        {
                            if (iptal != null && iptal())
                                throw new OperationCanceledException("İndirme iptal edildi.");

                            fs.Write(tampon, 0, n);
                            alinan += n;

                            int yuzde = toplam > 0 ? (int)(alinan * 100 / toplam) : -1;
                            bool zamanGeldi = (DateTime.Now - sonBildirim).TotalMilliseconds > 400;
                            if (ilerleme != null && (yuzde != sonYuzde || zamanGeldi))
                            {
                                string metin = toplam > 0
                                    ? string.Format("{0} indiriliyor — {1} / {2} MB (%{3})",
                                        p.Ad, Mb(alinan), Mb(toplam), yuzde)
                                    : string.Format("{0} indiriliyor — {1} MB", p.Ad, Mb(alinan));
                                ilerleme(yuzde < 0 ? 0 : yuzde, metin);
                                sonYuzde = yuzde;
                                sonBildirim = DateTime.Now;
                            }
                        }
                    }
                }
            }
            catch
            {
                try { if (File.Exists(gecici)) File.Delete(gecici); }
                catch { }
                throw;
            }

            long boyut = new FileInfo(gecici).Length;
            Log.Info("{0}: indirme tamamlandı ({1} MB).", p.Ad, Mb(boyut));

            // Kalıcı ada taşınır; başka bir süreç dosyayı kilitlediyse geçici adla devam edilir.
            string kullanilan = gecici;
            try
            {
                if (File.Exists(dosya)) File.Delete(dosya);
                File.Move(gecici, dosya);
                kullanilan = dosya;
            }
            catch (Exception ex)
            {
                Log.Ayrinti("Kalıcı ada taşınamadı ({0}); geçici dosya kullanılacak.", ex.Message);
            }

            sonuc.Dosya = kullanilan;
            sonuc.Sha256 = Guvenlik.Sha256(kullanilan);
            return sonuc;
        }

        /// <summary>İndirilen dosyayı sessiz parametrelerle çalıştırır.</summary>
        public static int Kur(string dosya, Paket p, Func<bool> iptal)
        {
            Log.Info("{0}: sessiz kurulum başlatılıyor ({1} {2})", p.Ad, Path.GetFileName(dosya), p.SessizArg);

            int rc = Surec.Calistir(dosya, p.SessizArg ?? "", Path.GetDirectoryName(dosya),
                delegate (string s) { Log.Ayrinti("   {0}", s); },
                iptal, 60 * 60 * 1000);

            Log.Ayrinti("kurulum çıkış kodu: {0}", rc);
            return rc;
        }

        private static string Mb(long bayt)
        {
            return (bayt / 1048576.0).ToString("0.0");
        }

        /// <summary>
        /// İndirme hedefini çözer: GitHub deposu tanımlıysa oradan en son sürüm
        /// (ve yayınlanan SHA-256 özeti), aksi halde sabit adres kullanılır.
        /// </summary>
        private static GitHubVarlik AdresCoz(Paket p)
        {
            if (!string.IsNullOrEmpty(p.GitHubRepo))
            {
                try
                {
                    GitHubVarlik varlik = GitHubBul(p);
                    if (varlik != null && !string.IsNullOrEmpty(varlik.Adres))
                    {
                        Log.Info("{0}: GitHub'dan en son sürüm bulundu.", p.Ad);
                        if (!string.IsNullOrEmpty(varlik.Sha256))
                            Log.Ayrinti("GitHub yayınlanan özet: {0}", varlik.Sha256);
                        return varlik;
                    }
                    Log.Warn("{0}: GitHub'da uygun sürüm bulunamadı, sabit bağlantı denenecek.", p.Ad);
                }
                catch (Exception ex)
                {
                    Log.Warn("{0}: GitHub sorgusu başarısız ({1}), sabit bağlantı denenecek.", p.Ad, ex.Message);
                }
            }

            GitHubVarlik sabit = new GitHubVarlik();
            sabit.Adres = p.IndirmeUrl;
            sabit.Sha256 = p.Sha256;   // varsa sabit özet
            return sabit;
        }

        private static string DosyaAdi(Paket p, string adres)
        {
            if (!string.IsNullOrEmpty(p.DosyaAdi)) return p.DosyaAdi;

            try
            {
                string yol = new Uri(adres).AbsolutePath;
                string ad = Path.GetFileName(yol);
                if (!string.IsNullOrEmpty(ad) && ad.IndexOf('.') > 0) return ad;
            }
            catch { }

            return p.Anahtar + "-setup.exe";
        }

        /// <summary>
        /// GitHub API ile en son (istenirse belirli etiket önekine uyan) sürümün varlığını bulur.
        /// Varlıkla birlikte GitHub'ın yayınladığı SHA-256 özetini ("digest") döndürür.
        /// </summary>
        private static GitHubVarlik GitHubBul(Paket p)
        {
            string api = "https://api.github.com/repos/" + p.GitHubRepo + "/releases?per_page=30";
            string json = MetinAl(api);
            if (string.IsNullOrEmpty(json)) return null;

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = 64 * 1024 * 1024;

            object[] surumler = js.Deserialize<object[]>(json);
            if (surumler == null) return null;

            for (int i = 0; i < surumler.Length; i++)
            {
                Dictionary<string, object> surum = surumler[i] as Dictionary<string, object>;
                if (surum == null) continue;

                object etiketObj;
                string etiket = surum.TryGetValue("tag_name", out etiketObj) ? Convert.ToString(etiketObj) : "";
                if (!string.IsNullOrEmpty(p.GitHubEtiketOneki) &&
                    !etiket.StartsWith(p.GitHubEtiketOneki, StringComparison.OrdinalIgnoreCase))
                    continue;

                object varliklarObj;
                if (!surum.TryGetValue("assets", out varliklarObj)) continue;
                object[] varliklar = varliklarObj as object[];
                if (varliklar == null) continue;

                for (int j = 0; j < varliklar.Length; j++)
                {
                    Dictionary<string, object> varlik = varliklar[j] as Dictionary<string, object>;
                    if (varlik == null) continue;

                    object adObj;
                    string ad = varlik.TryGetValue("name", out adObj) ? Convert.ToString(adObj) : "";
                    if (string.IsNullOrEmpty(ad)) continue;
                    if (!string.IsNullOrEmpty(p.GitHubVarlikSon) &&
                        !ad.EndsWith(p.GitHubVarlikSon, StringComparison.OrdinalIgnoreCase))
                        continue;

                    object urlObj;
                    if (!varlik.TryGetValue("browser_download_url", out urlObj)) continue;

                    GitHubVarlik sonuc = new GitHubVarlik();
                    sonuc.Adres = Convert.ToString(urlObj);

                    // GitHub varlık özeti: "sha256:<hex>"
                    object ozetObj;
                    if (varlik.TryGetValue("digest", out ozetObj) && ozetObj != null)
                    {
                        string ozet = Convert.ToString(ozetObj);
                        if (!string.IsNullOrEmpty(ozet))
                        {
                            int iki = ozet.IndexOf(':');
                            if (iki >= 0) ozet = ozet.Substring(iki + 1);
                            sonuc.Sha256 = ozet.Trim().ToLowerInvariant();
                        }
                    }

                    return sonuc;
                }
            }

            return null;
        }

        private static string MetinAl(string adres)
        {
            HttpWebRequest istek = (HttpWebRequest)WebRequest.Create(adres);
            istek.UserAgent = "OtoKurulum/1.0";
            istek.Accept = "application/vnd.github+json";
            istek.Timeout = 30000;
            istek.ReadWriteTimeout = 30000;

            using (HttpWebResponse yanit = (HttpWebResponse)istek.GetResponse())
            using (StreamReader okuyucu = new StreamReader(yanit.GetResponseStream(), Encoding.UTF8))
                return okuyucu.ReadToEnd();
        }
    }

    /// <summary>Çözülen indirme hedefi (adres + varsa yayınlanmış özet).</summary>
    public sealed class GitHubVarlik
    {
        public string Adres;
        public string Sha256;
    }

    /// <summary>Tamamlanan indirme: yerel dosya, son alan adı ve hesaplanan özet.</summary>
    public sealed class Indirme
    {
        public string Dosya;
        public string Adres;
        public string Alan;
        public string Sha256;
        public string BeklenenSha256;
    }
}
