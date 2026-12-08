using System;
using System.IO;
using OtoKurulum;

internal static class GuvenlikTest
{
    private static int _hata;

    private static void Main()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "imza_test");
        string steam = Path.Combine(tmp, "SteamSetup.exe");
        string firefox = Path.Combine(tmp, "FirefoxDevSetup.exe");
        string nvidia = Path.Combine(tmp, "NVIDIA_app.exe");

        Console.WriteLine("=== 1) Gerçek dosyaların imzası ===");
        ImzaYaz("SteamSetup.exe", steam);
        ImzaYaz("FirefoxDevSetup.exe", firefox);
        ImzaYaz("NVIDIA_app.exe", nvidia);

        Console.WriteLine();
        Console.WriteLine("=== 2) Paket politikasıyla tam doğrulama ===");
        Paket steamP = Bul("steam");
        Paket ffP = Bul("firefox");
        Paket nvP = Bul("nvidia");

        SteamKontrol(steamP, steam, "cdn.akamai.steamstatic.com", true, "steam: doğru alan + doğru imza");
        SteamKontrol(ffP, firefox, "download-installer.cdn.mozilla.net", true, "firefox: doğru alan + doğru imza");
        SteamKontrol(nvP, nvidia, "us.download.nvidia.com", true, "nvidia: doğru alan + hash + imza");

        Console.WriteLine();
        Console.WriteLine("=== 3) Negatif testler ===");
        SteamKontrol(steamP, steam, "kotu-site.example.com", false, "yanlış alan adı reddedilmeli");

        Paket yanlisImza = Bul("steam");
        yanlisImza.Imzacilar = new string[] { "Microsoft Corporation" };
        SteamKontrol(yanlisImza, steam, "cdn.akamai.steamstatic.com", false, "yanlış yayıncı reddedilmeli");

        Paket yanlisHash = Bul("nvidia");
        yanlisHash.Sha256 = "0000000000000000000000000000000000000000000000000000000000000000";
        SteamKontrol(yanlisHash, nvidia, "us.download.nvidia.com", false, "yanlış SHA-256 reddedilmeli");

        // Kurcalanmış dosya: geçerli imza ama içerik değiştirilmiş
        string bozuk = Path.Combine(tmp, "SteamSetup-bozuk.exe");
        byte[] veri = File.ReadAllBytes(steam);
        veri[veri.Length / 2] = (byte)(veri[veri.Length / 2] ^ 0xFF);
        File.WriteAllBytes(bozuk, veri);
        SteamKontrol(steamP, bozuk, "cdn.akamai.steamstatic.com", false, "kurcalanmış dosya reddedilmeli");

        Console.WriteLine();
        Console.WriteLine(_hata == 0 ? "TÜM TESTLER GEÇTİ" : ("BAŞARISIZ TEST SAYISI: " + _hata));
        Environment.Exit(_hata == 0 ? 0 : 1);
    }

    private static void ImzaYaz(string ad, string yol)
    {
        if (!File.Exists(yol)) { Console.WriteLine(ad + " -> dosya yok (atlandı)"); return; }
        string imzaci, durum;
        bool ok = Guvenlik.ImzaDogrula(yol, out imzaci, out durum);
        Console.WriteLine(string.Format("{0} -> geçerli={1} | {2} | {3}",
            ad, ok, durum, string.IsNullOrEmpty(imzaci) ? "-" : imzaci));
    }

    private static void SteamKontrol(Paket p, string dosya, string alan, bool beklenen, string ad)
    {
        if (!File.Exists(dosya)) { Console.WriteLine("  [ATLANDI] " + ad + " (dosya yok)"); return; }

        Indirme ind = new Indirme();
        ind.Dosya = dosya;
        ind.Alan = alan;
        ind.Sha256 = Guvenlik.Sha256(dosya);
        ind.BeklenenSha256 = p.Sha256;

        DogrulamaSonucu s = Guvenlik.Dogrula(p, ind);
        bool gecti = s.Tamam == beklenen;
        if (!gecti) _hata++;
        Console.WriteLine(string.Format("  [{0}] {1} -> Tamam={2} ({3})",
            gecti ? "OK" : "HATA", ad, s.Tamam, s.Ozet));
    }

    private static Paket Bul(string anahtar)
    {
        foreach (Paket p in Paket.Katalog())
            if (p.Anahtar == anahtar) return p;
        throw new Exception("paket yok: " + anahtar);
    }
}
