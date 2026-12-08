using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using OtoKurulum;

/// <summary>
/// Taşınabilir paket akışının uçtan uca testi: indirme -> doğrulama -> hedefe kopyalama -> PATH.
/// Gerçek Claude Code dosyası 400 MB olduğu için küçük bir dosya ile aynı kod yolu sınanır.
/// </summary>
internal static class PortableE2ETest
{
    private static void Main()
    {
        ServicePointManager.SecurityProtocol =
            ServicePointManager.SecurityProtocol | (SecurityProtocolType)3072;

        string testKlasor = Path.Combine(Path.GetTempPath(), "oto_portable_test");
        string hedef = Path.Combine(testKlasor, "testapp.exe");
        string kaynak = "https://claude.ai/favicon.ico";

        Console.WriteLine("1) Ön indirme (özeti sabitlemek için): " + kaynak);
        string gecici = Path.Combine(Path.GetTempPath(), "oto_onindirme.bin");
        using (WebClient wc = new WebClient())
        {
            wc.Headers.Add("User-Agent", "OtoKurulum-Test/1.0");
            wc.DownloadFile(kaynak, gecici);
        }
        string ozet = Guvenlik.Sha256(gecici);
        Console.WriteLine("   SHA-256: " + ozet + "  (" + new FileInfo(gecici).Length + " bayt)");

        Paket p = new Paket();
        p.Anahtar = "testportable";
        p.Ad = "Taşınabilir Test";
        p.Aciklama = "motor testi";
        p.Tur = PaketTuru.Tasinabilir;
        p.IndirmeUrl = kaynak;
        p.DosyaAdi = "test-portable-dosya.bin";
        p.HedefYol = hedef;
        p.GuvenilirAlanlar = new string[] { "claude.ai" };
        p.Imzacilar = new string[] { "Anthropic" };
        p.ImzaGerekmez = true;
        p.Sha256 = ozet;

        string oncekiPath = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
        int kod = 1;

        try
        {
            Console.WriteLine("2) Kurulum motoru çalıştırılıyor (taşınabilir akış)...");
            Kurulum kurulum = new Kurulum(new List<Paket>(new Paket[] { p }));
            kurulum.Ilerleme += delegate (int y, string m)
            {
                if (y >= 70) Console.WriteLine("   [%" + y + "] " + m);
            };
            bool basarili = kurulum.Baslat();

            Console.WriteLine("3) Sonuç: basarili=" + basarili + ", durum=" + p.DurumMetni());

            bool dosyaVar = File.Exists(hedef);
            string pathSimdiki = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? "";
            bool pathVar = false;
            foreach (string parca in pathSimdiki.Split(';'))
                if (string.Equals(parca.Trim().TrimEnd('\\'), testKlasor, StringComparison.OrdinalIgnoreCase))
                    pathVar = true;

            long boyut = dosyaVar ? new FileInfo(hedef).Length : 0;
            string hedefOzet = dosyaVar ? Guvenlik.Sha256(hedef) : "-";

            Console.WriteLine("   hedef dosya: " + (dosyaVar ? "VAR (" + boyut + " bayt)" : "YOK"));
            Console.WriteLine("   kopya özeti: " + hedefOzet + (hedefOzet == ozet ? "  (kaynakla aynı)" : "  (FARKLI!)"));
            Console.WriteLine("   PATH kaydı : " + (pathVar ? "EKLENDİ" : "EKLENMEDİ"));

            bool tamam = basarili && dosyaVar && hedefOzet == ozet && pathVar;
            Console.WriteLine(tamam ? "TAŞINABİLİR AKIŞ TESTİ GEÇTİ" : "TEST BAŞARISIZ");
            kod = tamam ? 0 : 1;
        }
        finally
        {
            // Ortamı eski haline getir
            try { Environment.SetEnvironmentVariable("Path", oncekiPath, EnvironmentVariableTarget.User); } catch { }
            try { if (File.Exists(gecici)) File.Delete(gecici); } catch { }
            try { if (Directory.Exists(testKlasor)) Directory.Delete(testKlasor, true); } catch { }
            Console.WriteLine("   (PATH ve geçici dosyalar geri alındı)");
        }

        Environment.Exit(kod);
    }
}
