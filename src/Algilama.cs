using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace OtoKurulum
{
    /// <summary>
    /// Kurulu uygulamaları algılar: kayıt defterindeki (Uninstall) DisplayName
    /// kayıtları ve bilinen çalıştırılabilir dosya yolları üzerinden.
    /// </summary>
    public static class Algilama
    {
        private static readonly object Sync = new object();
        private static List<Kayit> _kayitlar;

        private sealed class Kayit
        {
            public string Ad;
            public string Surum;
        }

        /// <summary>Kayıt defterini yeniden tarar (hızlıdır, kurulum sonrası tekrar çağrılabilir).</summary>
        public static void Tara()
        {
            List<Kayit> liste = new List<Kayit>();
            Topla(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", liste);
            Topla(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", liste);
            Topla(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", liste);
            lock (Sync) { _kayitlar = liste; }
        }

        private static void Topla(RegistryKey kok, string yol, List<Kayit> liste)
        {
            try
            {
                using (RegistryKey k = kok.OpenSubKey(yol))
                {
                    if (k == null) return;
                    string[] altlar = k.GetSubKeyNames();
                    for (int i = 0; i < altlar.Length; i++)
                    {
                        try
                        {
                            using (RegistryKey s = k.OpenSubKey(altlar[i]))
                            {
                                if (s == null) continue;
                                object ad = s.GetValue("DisplayName");
                                if (ad == null) continue;
                                string adMetni = Convert.ToString(ad);
                                if (string.IsNullOrEmpty(adMetni)) continue;

                                Kayit r = new Kayit();
                                r.Ad = adMetni.Trim();
                                object surum = s.GetValue("DisplayVersion");
                                r.Surum = surum == null ? "" : Convert.ToString(surum).Trim();
                                liste.Add(r);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        public static bool KuruluMu(Paket p)
        {
            string surum;
            return KuruluMu(p, out surum);
        }

        public static bool KuruluMu(Paket p, out string surum)
        {
            surum = "";
            lock (Sync)
            {
                if (_kayitlar != null)
                {
                    for (int i = 0; i < _kayitlar.Count; i++)
                    {
                        Kayit r = _kayitlar[i];
                        for (int j = 0; j < p.KuruluAdlar.Length; j++)
                        {
                            try
                            {
                                if (Regex.IsMatch(r.Ad, p.KuruluAdlar[j], RegexOptions.IgnoreCase))
                                {
                                    surum = r.Surum;
                                    return true;
                                }
                            }
                            catch { }
                        }
                    }
                }
            }

            for (int i = 0; i < p.KuruluYollar.Length; i++)
            {
                try
                {
                    if (File.Exists(Environment.ExpandEnvironmentVariables(p.KuruluYollar[i])))
                        return true;
                }
                catch { }
            }

            return false;
        }

        /// <summary>Tüm paketlerin durumunu tazeler.</summary>
        public static void DurumlariTazele(IList<Paket> paketler)
        {
            Tara();
            for (int i = 0; i < paketler.Count; i++)
            {
                Paket p = paketler[i];
                string surum;
                if (KuruluMu(p, out surum))
                {
                    p.Surum = surum;
                    if (p.Durum != PaketDurumu.Basarili) p.Durum = PaketDurumu.Kurulu;
                }
                else
                {
                    p.Surum = "";
                    if (p.Durum != PaketDurumu.Basarili && p.Durum != PaketDurumu.Hatali)
                        p.Durum = PaketDurumu.KuruluDegil;
                }
            }
        }

        /// <summary>Kurulumun tamamlanmasını bekler (en fazla <paramref name="saniye"/> saniye).</summary>
        public static bool Bekle(Paket p, int saniye, Func<bool> iptal)
        {
            int gecen = 0;
            while (gecen < saniye * 1000)
            {
                if (iptal != null && iptal()) return false;
                Tara();
                if (KuruluMu(p)) return true;
                Thread.Sleep(2000);
                gecen += 2000;
            }
            Tara();
            return KuruluMu(p);
        }
    }
}
