using System;
using System.Collections.Generic;
using System.IO;

namespace OtoKurulum
{
    /// <summary>
    /// Seçilen paketleri sırayla kurar. Önce winget denenir; olmazsa
    /// doğrudan indirme + sessiz kurulum yedeği devreye girer.
    /// </summary>
    public sealed class Kurulum
    {
        private readonly List<Paket> _secili;
        private volatile bool _iptal;
        private int _basarili;
        private int _hatali;

        /// <summary>true ise yalnızca indirilip doğrulanır, kurulum çalıştırılmaz (--sadece-indir).</summary>
        public static bool SadeceIndir;

        /// <summary>(yüzde, açıklama) — ilerleme çubuğu ve durum metni için.</summary>
        public event Action<int, string> Ilerleme;

        /// <summary>Bir paketin durumu değiştiğinde tetiklenir.</summary>
        public event Action<Paket> PaketDegisti;

        public Kurulum(List<Paket> secili)
        {
            _secili = secili;
        }

        public bool IptalEdildi { get { return _iptal; } }
        public int BasariliSayisi { get { return _basarili; } }
        public int HataliSayisi { get { return _hatali; } }

        public void IptalEt()
        {
            _iptal = true;
            Log.Warn("İptal istendi; çalışan işlem durduruluyor...");
        }

        private bool IptalMi()
        {
            return _iptal;
        }

        /// <summary>Kurulumu çalıştırır (arka plan iş parçacığında çağrılmalıdır).</summary>
        public bool Baslat()
        {
            _basarili = 0;
            _hatali = 0;

            if (_secili.Count == 0) return false;

            // Aynı anda iki kurulum çalışmasın (indirme dosyaları çakışıyordu)
            string kilitMesaji;
            using (KurulumKilidi kilit = KurulumKilidi.Dene(out kilitMesaji))
            {
                if (kilit == null)
                {
                    Log.Error(kilitMesaji);
                    Log.Error("Kurulum başlatılmadı. Açık olan diğer OtoKurulum penceresini kontrol et.");
                    return false;
                }
                return BaslatIc();
            }
        }

        private bool BaslatIc()
        {
            Log.Baslik(string.Format("Kurulum başlıyor — {0} uygulama", _secili.Count));
            Log.Info("Yönetici yetkisi: {0}", Yonetici.Yetkili() ? "VAR" : "YOK");

            string yenidenBaslatma;
            bool bekleyenYenidenBaslatma = Sistem.BekleyenYenidenBaslatma(out yenidenBaslatma);
            if (bekleyenYenidenBaslatma)
            {
                Log.Warn("Yeniden başlatma bekliyor: {0}", yenidenBaslatma);
                Log.Warn("Bu durumda bazı kurulumlar (özellikle NVIDIA App) erken hata verebilir; " +
                         "kurulumdan sonra bilgisayarı yeniden başlatman önerilir.");
            }

            Winget.Kesfet();
            Algilama.Tara();

            for (int i = 0; i < _secili.Count; i++)
            {
                Paket p = _secili[i];

                if (_iptal)
                {
                    p.Durum = PaketDurumu.Iptal;
                    PaketBildir(p);
                    continue;
                }

                int taban = (int)Math.Round(100.0 * i / _secili.Count);
                int dilim = (int)Math.Round(100.0 / _secili.Count);

                IlerlemeBildir(taban, string.Format("{0} kuruluyor...", p.Ad));

                bool oldu = PaketKur(p, taban, dilim);

                if (_iptal && !oldu)
                {
                    p.Durum = PaketDurumu.Iptal;
                }
                else if (oldu)
                {
                    p.Durum = PaketDurumu.Basarili;
                    _basarili++;
                }
                else
                {
                    p.Durum = PaketDurumu.Hatali;
                    _hatali++;
                }

                PaketBildir(p);
                IlerlemeBildir(taban + dilim,
                    string.Format("{0} — {1}", p.Ad, oldu ? "tamamlandı" : "tamamlanamadı"));
            }

            Algilama.Tara();
            List<Paket> kurulanlar = new List<Paket>();
            for (int i = 0; i < _secili.Count; i++)
            {
                Paket p = _secili[i];
                if (p.Durum == PaketDurumu.Basarili)
                {
                    p.Durum = PaketDurumu.Kurulu;
                    kurulanlar.Add(p);
                }
                string surum;
                if (Algilama.KuruluMu(p, out surum)) p.Surum = surum;
                PaketBildir(p);
            }

            if (!SadeceIndir && !_iptal && kurulanlar.Count > 0)
            {
                IlerlemeBildir(99, "Kısayollar ve varsayılan uygulamalar ayarlanıyor...");
                SonIslemler(kurulanlar);
            }

            IlerlemeBildir(100, string.Format(
                "Bitti — {0} başarılı, {1} başarısız{2}", _basarili, _hatali,
                _iptal ? " (iptal edildi)" : ""));

            Log.Baslik(string.Format("Kurulum bitti — başarılı: {0}, başarısız: {1}", _basarili, _hatali));
            if (_hatali > 0 && bekleyenYenidenBaslatma)
                Log.Warn("Başarısız kurulum(lar) için bilgisayarı yeniden başlatıp yeniden denemen önerilir.");
            return _hatali == 0;
        }

        /// <summary>
        /// Kurulum sonrası işler: masaüstü kısayolu, görev çubuğu sabitlemesi ve
        /// (tarayıcılar için) varsayılan tarayıcı. Hatalar kurulumu başarısız saymaz.
        /// </summary>
        public static void SonIslemler(IList<Paket> paketler)
        {
            try
            {
                Kisayol.Uygula(paketler);
            }
            catch (Exception ex)
            {
                Log.Warn("Kısayollar oluşturulurken hata: {0}", ex.Message);
            }

            for (int i = 0; i < paketler.Count; i++)
            {
                if (!paketler[i].VarsayilanTarayici) continue;
                try
                {
                    Varsayilan.TarayiciYap(paketler[i]);
                }
                catch (Exception ex)
                {
                    Log.Warn("{0}: varsayılan tarayıcı ayarlanırken hata: {1}", paketler[i].Ad, ex.Message);
                }
            }
        }

        private bool PaketKur(Paket p, int taban, int dilim)
        {
            p.Durum = PaketDurumu.Kuruluyor;
            p.SonMesaj = "";
            PaketBildir(p);
            Log.Baslik(string.Format("{0} ({1})", p.Ad, p.Anahtar));

            // --- 1) winget -------------------------------------------------
            if (SadeceIndir)
            {
                Log.Info("{0}: --sadece-indir verildi; winget atlanıyor, doğrudan indirme kullanılacak.", p.Ad);
            }
            else if (Winget.Var && !string.IsNullOrEmpty(p.WingetId))
            {
                Log.Info("winget ile kurulum deneniyor: {0}", p.WingetId);
                int rc = Winget.Kur(p, IptalMi);

                if (Winget.BasariliKod(rc))
                {
                    Algilama.Bekle(p, 60, IptalMi);
                    if (!_iptal)
                    {
                        Log.Info("{0}: winget kurulumu tamamlandı.", p.Ad);
                        return true;
                    }
                    return false;
                }

                if (rc == -3)
                {
                    Log.Warn("{0}: kurulum iptal edildi.", p.Ad);
                    return false;
                }

                Log.Warn("{0}: winget başarısız (çıkış kodu {1}); doğrudan indirme denenecek.", p.Ad, rc);
            }
            else if (!Winget.Var)
            {
                Log.Warn("winget bulunamadı; {0} doğrudan indirilecek.", p.Ad);
            }
            else
            {
                Log.Info("{0} için winget paketi tanımlı değil; doğrudan indirme kullanılacak.", p.Ad);
            }

            // --- 2) doğrudan indirme ---------------------------------------
            Indirme indirme;
            try
            {
                int tabanIndirme = taban;
                indirme = Indirici.Indir(p, delegate (int y, string metin)
                {
                    int alt = tabanIndirme + (int)((double)y * dilim / 100.0 * 0.7);
                    IlerlemeBildir(Math.Min(99, alt), metin);
                }, IptalMi);
            }
            catch (OperationCanceledException)
            {
                Log.Warn("{0}: indirme iptal edildi.", p.Ad);
                p.SonMesaj = "İptal edildi";
                return false;
            }
            catch (Exception ex)
            {
                Log.Error("{0}: indirme başarısız — {1}", p.Ad, ex.Message);
                if (!string.IsNullOrEmpty(p.WebSayfasi))
                    Log.Info("{0} uygulamasını elle indirmek için: {1}", p.Ad, p.WebSayfasi);
                p.SonMesaj = "İndirilemedi";
                return false;
            }

            // --- 3) güvenilirlik: alan adı + SHA-256 + dijital imza --------
            IlerlemeBildir(taban + (int)(dilim * 0.75),
                string.Format("{0}: kaynak ve imza doğrulanıyor...", p.Ad));

            DogrulamaSonucu dogrulama = Guvenlik.Dogrula(p, indirme);

            if (!dogrulama.Tamam)
            {
                if (Guvenlik.Zorunlu)
                {
                    Log.Error("{0}: dosya güvenilir kaynaktan gelmediği veya imzası doğrulanamadığı için KURULMADI.", p.Ad);
                    if (!string.IsNullOrEmpty(p.WebSayfasi))
                        Log.Info("{0} uygulamasını elle indirmek için: {1}", p.Ad, p.WebSayfasi);
                    p.SonMesaj = "Güvenlik doğrulaması başarısız";
                    return false;
                }
                Log.Warn("{0}: doğrulama başarısız, ancak --dogrulama-yok verildiği için devam ediliyor.", p.Ad);
            }

            IlerlemeBildir(taban + (int)(dilim * 0.85), string.Format("{0} kuruluyor...", p.Ad));

            if (SadeceIndir)
            {
                Log.Info("{0}: dosya indirildi ve doğrulandı; --sadece-indir verildiği için kurulmadı.", p.Ad);
                Log.Info("{0}: kurulum dosyası: {1}", p.Ad, indirme.Dosya);
                return true;
            }

            // --- 4) taşınabilir paket: kopyala + PATH ----------------------
            if (p.Tur == PaketTuru.Tasinabilir)
                return TasinabilirKur(p, indirme.Dosya);

            int krc = Indirici.Kur(indirme.Dosya, p, IptalMi);
            if (krc == -3)
            {
                Log.Warn("{0}: kurulum iptal edildi.", p.Ad);
                p.SonMesaj = "İptal edildi";
                return false;
            }

            // 0 = başarılı, 3010/1641 = başarılı ama yeniden başlatma gerekiyor
            bool kurulumKoduBasarili = (krc == 0 || krc == 3010 || krc == 1641);
            if (krc == 3010 || krc == 1641)
                Log.Warn("{0}: kurulum başarılı, ancak YENİDEN BAŞLATMA gerekiyor (kod {1}).", p.Ad, krc);
            else if (!kurulumKoduBasarili)
                Log.Warn("{0}: kurulum çıkış kodu {1}{2}", p.Ad, krc, KurulumHatasi(krc));

            // Bekle() kayıt görünür görünmez döner; üst sınır yalnızca hiç algılanmayan durumda harcanır.
            // Başarılı kodda arka planda süren kurulumlar (Discord vb.) için 90 sn yeterli.
            Algilama.Bekle(p, kurulumKoduBasarili ? 90 : 180, IptalMi);
            string surum;
            bool kurulu = Algilama.KuruluMu(p, out surum);

            if (kurulu || kurulumKoduBasarili)
            {
                if (kurulu)
                    Log.Info("{0}: kurulum doğrulandı{1}.", p.Ad,
                        string.IsNullOrEmpty(surum) ? "" : " (v" + surum + ")");
                else
                    Log.Warn("{0}: kurulum çıkış kodu {1} (başarılı sayıldı), ancak kayıt defterinde kayıt bulunamadı.",
                        p.Ad, krc);
                IndirileniSil(indirme.Dosya);
                return true;
            }

            Log.Error("{0}: kurulum tamamlanamadı (çıkış kodu {1}).", p.Ad, krc);
            p.SonMesaj = "Kurulum başarısız";
            if (!string.IsNullOrEmpty(p.WebSayfasi))
                Log.Info("{0} uygulamasını elle kurmak için: {1}", p.Ad, p.WebSayfasi);
            return false;
        }

        /// <summary>Yaygın kurulum çıkış kodları için Türkçe açıklama.</summary>
        private static string KurulumHatasi(int kod)
        {
            switch (kod)
            {
                case 2:
                    return " — kurulum erken sonlandı. Bekleyen bir yeniden başlatma, başka bir kurulum " +
                           "veya eksik önkoşul bunu engelliyor olabilir (NVIDIA App'te sık görülür).";
                case 5:
                    return " — erişim reddedildi (yönetici izni gerekiyor).";
                case 1603:
                    return " — kurulum sırasında ölümcül hata (MSI 1603).";
                case 1618:
                    return " — başka bir kurulum sürüyor (1618); birkaç dakika sonra tekrar dene.";
                default:
                    return "";
            }
        }

        /// <summary>
        /// Tek dosyalık (taşınabilir) paketi hedef konuma kopyalar ve klasörünü
        /// kullanıcı PATH'ine ekler. Kurulum dosyası çalıştırılmaz.
        /// </summary>
        private bool TasinabilirKur(Paket p, string indirilenDosya)
        {
            if (string.IsNullOrEmpty(p.HedefYol))
            {
                Log.Error("{0}: taşınabilir paket için hedef yol tanımlı değil.", p.Ad);
                p.SonMesaj = "Hedef yol yok";
                return false;
            }

            string hedef = Environment.ExpandEnvironmentVariables(p.HedefYol);
            string klasor = Path.GetDirectoryName(hedef);

            Log.Info("{0}: {1} konumuna kopyalanıyor.", p.Ad, hedef);

            try
            {
                if (!string.IsNullOrEmpty(klasor) && !Directory.Exists(klasor))
                    Directory.CreateDirectory(klasor);

                File.Copy(indirilenDosya, hedef, true);
            }
            catch (Exception ex)
            {
                Log.Error("{0}: dosya kopyalanamadı — {1}", p.Ad, ex.Message);
                p.SonMesaj = "Kopyalanamadı";
                return false;
            }

            bool zatenVardi;
            if (Sistem.KullaniciYolunaEkle(klasor, out zatenVardi))
            {
                if (zatenVardi)
                    Log.Info("{0}: {1} zaten kullanıcı PATH'inde.", p.Ad, klasor);
                else
                    Log.Info("{0}: {1} kullanıcı PATH'ine eklendi (etkin olması için yeni terminal aç).",
                        p.Ad, klasor);
            }
            else
            {
                Log.Warn("{0}: klasör PATH'e eklenemedi; komutu tam yoluyla çalıştır: {1}", p.Ad, hedef);
            }

            if (File.Exists(hedef))
            {
                Log.Info("{0}: kurulum doğrulandı — yeni bir terminalde `{1}` komutunu kullanabilirsin.",
                    p.Ad, p.Anahtar == "claudecode" ? "claude" : Path.GetFileNameWithoutExtension(hedef));
                return true;
            }

            Log.Error("{0}: kopyalama sonrası dosya bulunamadı: {1}", p.Ad, hedef);
            p.SonMesaj = "Doğrulanamadı";
            return false;
        }

        /// <summary>Başarıyla kurulan paketin kurulum dosyasını geçici klasörden siler (disk tasarrufu).</summary>
        private static void IndirileniSil(string dosya)
        {
            try
            {
                if (!string.IsNullOrEmpty(dosya) && File.Exists(dosya)) File.Delete(dosya);
            }
            catch { }   // kilitliyse sonraki çalıştırmada üzerine yazılır
        }

        private void IlerlemeBildir(int yuzde, string metin)
        {
            Action<int, string> h = Ilerleme;
            if (h == null) return;
            try { h(Math.Max(0, Math.Min(100, yuzde)), metin); }
            catch { }
        }

        private void PaketBildir(Paket p)
        {
            Action<Paket> h = PaketDegisti;
            if (h == null) return;
            try { h(p); }
            catch { }
        }
    }
}
