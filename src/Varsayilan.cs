using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace OtoKurulum
{
    /// <summary>
    /// Varsayılan web tarayıcısını ayarlar.
    ///
    /// Windows 10/11, UserChoice kayıtlarını karma (hash) ile korur; dışarıdan doğrudan
    /// yazılan değerler yok sayılır. Firefox ise kendi "-setDefaultBrowser" komutuyla
    /// UserChoice ve Windows 11'deki yeni UserChoiceLatest kayıtlarını doğru şekilde
    /// yazabilir. Bu sınıf Firefox'u (kullanıcı yetkisiyle) bu komutla çalıştırır ve
    /// sonucu kayıt defterinden doğrular.
    /// </summary>
    public static class Varsayilan
    {
        /// <summary>false ise tarayıcı varsayılan yapılmaz (--varsayilan-yok).</summary>
        public static bool Etkin = true;

        private const string UrlAnahtari =
            @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https";

        /// <summary>Paket bir tarayıcıysa onu varsayılan tarayıcı yapar.</summary>
        public static bool TarayiciYap(Paket p)
        {
            if (!Etkin || p == null || !p.VarsayilanTarayici) return false;

            Log.Baslik(p.Ad + " — varsayılan tarayıcı");

            string exe = null;
            for (int i = 0; i < p.ProgramYollari.Length; i++)
            {
                string aday = Environment.ExpandEnvironmentVariables(p.ProgramYollari[i]);
                if (File.Exists(aday)) { exe = aday; break; }
            }
            if (exe == null)
            {
                Log.Warn("{0}: firefox.exe bulunamadı; varsayılan tarayıcı ayarlanamadı.", p.Ad);
                return false;
            }

            string kimlik = FirefoxKimligi(exe);   // ör. CA9422711AE1A81C
            if (string.IsNullOrEmpty(kimlik))
                Log.Ayrinti("Firefox kurulum kimliği bulunamadı; herhangi bir Firefox ProgId'si kabul edilecek.");

            if (VarsayilanMi(kimlik))
            {
                Log.Info("{0} zaten varsayılan tarayıcı.", p.Ad);
                return true;
            }

            bool onceCalisiyordu = CalisanSurecler(exe).Count > 0;
            DateTime baslangic = DateTime.Now;

            Log.Info("{0} varsayılan tarayıcı yapılıyor...", p.Ad);
            if (!Yetkisiz.Baslat(exe, "-silent -setDefaultBrowser"))
            {
                Log.Warn("{0}: Firefox başlatılamadı.", p.Ad);
                return false;
            }

            bool oldu = false;
            for (int i = 0; i < 40 && !oldu; i++)   // en fazla ~20 sn
            {
                Thread.Sleep(500);
                oldu = VarsayilanMi(kimlik);
            }

            // Firefox kapalıyken -silent ile penceresiz bir örnek açılır; işi bitince kapatılır.
            // Kullanıcının zaten açık olan Firefox'una asla dokunulmaz.
            if (!onceCalisiyordu)
            {
                Thread.Sleep(1500);
                GizliOrnekleriKapat(exe, baslangic);
            }

            if (oldu)
            {
                Log.Info("{0} artık varsayılan tarayıcı.", p.Ad);
                return true;
            }

            Log.Warn("{0} varsayılan tarayıcı yapılamadı. Elle ayarlamak için: Ayarlar > Uygulamalar > " +
                     "Varsayılan uygulamalar > {0} > \"Varsayılan olarak ayarla\".", p.Ad);
            return false;
        }

        /// <summary>
        /// https bağlantılarının varsayılan ProgId'si bu Firefox kurulumuna mı ait?
        /// Windows 11'de UserChoiceLatest varsa o esas alınır.
        /// </summary>
        public static bool VarsayilanMi(string kimlik)
        {
            string progId = ProgIdOku(UrlAnahtari + @"\UserChoiceLatest\ProgId");
            if (string.IsNullOrEmpty(progId))
                progId = ProgIdOku(UrlAnahtari + @"\UserChoice");
            if (string.IsNullOrEmpty(progId)) return false;

            if (!string.IsNullOrEmpty(kimlik))
                return string.Equals(progId, "FirefoxURL-" + kimlik, StringComparison.OrdinalIgnoreCase);
            return progId.StartsWith("FirefoxURL", StringComparison.OrdinalIgnoreCase);
        }

        private static string ProgIdOku(string yol)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(yol))
                    return k == null ? "" : Convert.ToString(k.GetValue("ProgId", ""));
            }
            catch
            {
                return "";
            }
        }

        /// <summary>
        /// Firefox her kurulum klasörü için bir kimlik (yol karması) kullanır:
        /// StartMenuInternet\Firefox-&lt;KİMLİK&gt;. Komut satırı bu exe'yi gösteren kayıt aranır.
        /// </summary>
        private static string FirefoxKimligi(string exe)
        {
            RegistryKey[] kokler = { Registry.CurrentUser, Registry.LocalMachine };
            for (int r = 0; r < kokler.Length; r++)
            {
                try
                {
                    using (RegistryKey k = kokler[r].OpenSubKey(@"SOFTWARE\Clients\StartMenuInternet"))
                    {
                        if (k == null) continue;
                        foreach (string ad in k.GetSubKeyNames())
                        {
                            if (!ad.StartsWith("Firefox-", StringComparison.OrdinalIgnoreCase)) continue;
                            using (RegistryKey komut = k.OpenSubKey(ad + @"\shell\open\command"))
                            {
                                string deger = komut == null ? "" : Convert.ToString(komut.GetValue(""));
                                if (deger.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0)
                                    return ad.Substring("Firefox-".Length);
                            }
                        }
                    }
                }
                catch { }
            }
            return null;
        }

        private static List<Process> CalisanSurecler(string exe)
        {
            List<Process> liste = new List<Process>();
            foreach (Process pr in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                try
                {
                    if (string.Equals(pr.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase))
                    {
                        liste.Add(pr);
                        continue;
                    }
                }
                catch { }
                pr.Dispose();
            }
            return liste;
        }

        /// <summary>Bizim başlattığımız, penceresi olmayan Firefox süreçlerini kapatır.</summary>
        private static void GizliOrnekleriKapat(string exe, DateTime sonra)
        {
            List<Process> surecler = CalisanSurecler(exe);
            try
            {
                for (int i = 0; i < surecler.Count; i++)
                {
                    try
                    {
                        if (surecler[i].MainWindowHandle != IntPtr.Zero) return;   // kullanıcı açtı
                    }
                    catch { }
                }

                for (int i = 0; i < surecler.Count; i++)
                {
                    try
                    {
                        if (surecler[i].StartTime >= sonra.AddSeconds(-2) && !surecler[i].HasExited)
                            surecler[i].Kill();
                    }
                    catch { }
                }
            }
            finally
            {
                for (int i = 0; i < surecler.Count; i++) surecler[i].Dispose();
            }
        }
    }

    /// <summary>
    /// Yönetici olarak çalışan OtoKurulum'dan bir programı normal kullanıcı yetkisiyle başlatır.
    /// Yöntem: geçici bir kısayol oluşturulur ve explorer.exe'ye verilir; explorer bu isteği
    /// oturumdaki (yükseltilmemiş) kabuk örneğine devreder.
    /// </summary>
    public static class Yetkisiz
    {
        public static bool Baslat(string exe, string arg)
        {
            if (!Yonetici.Yetkili() || Process.GetProcessesByName("explorer").Length == 0)
                return Dogrudan(exe, arg);

            string lnk = Path.Combine(Indirici.IndirmeDizini,
                "yetkisiz-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".lnk");

            bool olustu = false;
            Kisayol.StaCalistir(delegate { olustu = Kisayol.Olustur(lnk, exe, arg, null); });
            if (!olustu) return Dogrudan(exe, arg);

            try
            {
                using (Process.Start("explorer.exe", "\"" + lnk + "\"")) { }
                Log.Ayrinti("{0} kullanıcı yetkisiyle başlatıldı (explorer üzerinden).", Path.GetFileName(exe));

                // Kısayol explorer tarafından okunduktan sonra silinir.
                ThreadPool.QueueUserWorkItem(delegate
                {
                    Thread.Sleep(15000);
                    try { File.Delete(lnk); }
                    catch { }
                });
                return true;
            }
            catch (Exception ex)
            {
                Log.Ayrinti("explorer ile başlatılamadı ({0}); doğrudan başlatılıyor.", ex.Message);
                try { File.Delete(lnk); }
                catch { }
                return Dogrudan(exe, arg);
            }
        }

        private static bool Dogrudan(string exe, string arg)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, arg);
                psi.UseShellExecute = false;
                psi.WorkingDirectory = Path.GetDirectoryName(exe);
                using (Process.Start(psi)) { }
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn("{0} başlatılamadı: {1}", Path.GetFileName(exe), ex.Message);
                return false;
            }
        }
    }
}
