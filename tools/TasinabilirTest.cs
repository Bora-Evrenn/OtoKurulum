using System;
using System.IO;
using OtoKurulum;

internal static class TasinabilirTest
{
    private static int _hata;

    private static void Main(string[] args)
    {
        string imzasizExe = args[0];
        string ozet = Guvenlik.Sha256(imzasizExe);

        Console.WriteLine("İmzasız test dosyası: " + imzasizExe);
        Console.WriteLine("SHA-256: " + ozet);
        string imzaci, durum;
        bool imza = Guvenlik.ImzaDogrula(imzasizExe, out imzaci, out durum);
        Console.WriteLine("İmza: geçerli=" + imza + " | " + durum);

        // --- 1) Taşınabilir paket: imza yok + hash doğru -> kabul ---
        Paket p = PaketYap(ozet, true);
        Kontrol(p, imzasizExe, "downloads.ornek.com", ozet, true,
            "imzasız + SHA-256 eşleşti -> KABUL");

        // --- 2) Hash yanlış -> red ---
        Kontrol(p, imzasizExe, "downloads.ornek.com",
            "0000000000000000000000000000000000000000000000000000000000000000", false,
            "SHA-256 uyuşmadı -> RED");

        // --- 3) ImzaGerekmez=false -> imza yoksa red ---
        Paket katı = PaketYap(ozet, false);
        Kontrol(katı, imzasizExe, "downloads.ornek.com", ozet, false,
            "imza zorunlu ama dosya imzasız -> RED");

        // --- 4) Yanlış alan adı -> red ---
        Kontrol(p, imzasizExe, "kotu-site.example.com", ozet, false,
            "alan adı izinli değil -> RED");

        // --- 5) PATH ekleme (ekle + tekrar ekle + geri al) ---
        string yolTest = Path.Combine(Path.GetTempPath(), "oto_path_test");
        Directory.CreateDirectory(yolTest);

        string onceki = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
        try
        {
            bool vardi;
            bool eklendi1 = Sistem.KullaniciYolunaEkle(yolTest, out vardi);
            bool eklendi2 = Sistem.KullaniciYolunaEkle(yolTest, out vardi);

            string simdiki = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? "";
            int sayi = 0;
            foreach (string parca in simdiki.Split(';'))
                if (string.Equals(parca.Trim().TrimEnd('\\'), yolTest, StringComparison.OrdinalIgnoreCase))
                    sayi++;

            bool gecti = eklendi1 && eklendi2 && sayi == 1;
            if (!gecti) _hata++;
            Console.WriteLine(string.Format("  [{0}] PATH: eklendi={1}, ikinciÇağrıZatenVar={2}, kayıtSayısı={3}",
                gecti ? "OK" : "HATA", eklendi1, eklendi2, sayi));
        }
        finally
        {
            try { Environment.SetEnvironmentVariable("Path", onceki, EnvironmentVariableTarget.User); }
            catch { }
            try { Directory.Delete(yolTest, true); } catch { }
            Console.WriteLine("  (kullanıcı PATH'i eski haline getirildi)");
        }

        Console.WriteLine();
        Console.WriteLine(_hata == 0 ? "TÜM TESTLER GEÇTİ" : ("BAŞARISIZ: " + _hata));
        Environment.Exit(_hata == 0 ? 0 : 1);
    }

    private static Paket PaketYap(string ozet, bool imzaGerekmez)
    {
        Paket p = new Paket();
        p.Anahtar = "ornekportable";
        p.Ad = "Ornek Tasinabilir Arac";
        p.Tur = PaketTuru.Tasinabilir;
        p.HedefYol = @"%UserProfile%\.local\bin\ornek.exe";
        p.GuvenilirAlanlar = new string[] { "ornek.com" };
        p.Imzacilar = new string[] { "Ornek Yayinci" };
        p.ImzaGerekmez = imzaGerekmez;
        p.Sha256 = ozet;
        return p;
    }

    private static void Kontrol(Paket p, string dosya, string alan, string beklenenHash,
        bool beklenenSonuc, string ad)
    {
        Indirme ind = new Indirme();
        ind.Dosya = dosya;
        ind.Alan = alan;
        ind.Sha256 = Guvenlik.Sha256(dosya);
        ind.BeklenenSha256 = beklenenHash;

        DogrulamaSonucu s = Guvenlik.Dogrula(p, ind);
        bool gecti = s.Tamam == beklenenSonuc;
        if (!gecti) _hata++;
        Console.WriteLine(string.Format("  [{0}] {1} -> Tamam={2}",
            gecti ? "OK" : "HATA", ad, s.Tamam));
    }
}
