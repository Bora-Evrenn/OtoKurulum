using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace OtoKurulum
{
    /// <summary>
    /// Kurulan uygulamalar için masaüstü kısayolu oluşturur ve görev çubuğuna sabitler.
    ///
    /// Görev çubuğu: Windows 11 programların kendi kendine sabitlemesini engeller
    /// ("taskbarpin" fiili ve IPinnedList yalnızca Explorer içinden çalışır). Microsoft'un
    /// desteklediği yol "Başlangıç düzeni" (Start Layout) politikasıdır: düzen XML'indeki
    /// uygulamalar kullanıcının mevcut sabitlemelerinin SONUNA eklenir. Her öğeye
    /// PinGeneration="1" verilir; kullanıcı daha sonra kaldırırsa geri eklenmez.
    /// Düzen oturum açılışında (bazı sürümlerde Explorer yeniden başlayınca) uygulanır.
    /// </summary>
    public static class Kisayol
    {
        /// <summary>Masaüstü kısayolu oluşturulsun mu? (--kisayolsuz ile kapatılır)</summary>
        public static bool Masaustu = true;

        /// <summary>Görev çubuğuna sabitlensin mi? (--sabitlemesiz ile kapatılır)</summary>
        public static bool GorevCubugu = true;

        private const string PolitikaYolu = @"Software\Policies\Microsoft\Windows\Explorer";
        private const string NsDuzen = "http://schemas.microsoft.com/Start/2014/LayoutModification";
        private const string NsVarsayilan = "http://schemas.microsoft.com/Start/2014/FullDefaultLayout";
        private const string NsBaslat = "http://schemas.microsoft.com/Start/2014/StartLayout";
        private const string NsGorev = "http://schemas.microsoft.com/Start/2014/TaskbarLayout";

        [ThreadStatic] private static object _wsh;

        /// <summary>OtoKurulum'un yönettiği görev çubuğu düzen dosyası.</summary>
        public static string DuzenDosyasi
        {
            get { return Path.Combine(Log.DataDirectory, "GorevCubuguDuzeni.xml"); }
        }

        // ================================================================ ana akış

        /// <summary>
        /// Paketler için masaüstü kısayolu + görev çubuğu sabitlemesi yapar.
        /// Herhangi bir iş parçacığından çağrılabilir (COM işleri STA'da yapılır).
        /// </summary>
        public static void Uygula(IList<Paket> paketler)
        {
            if (!Masaustu && !GorevCubugu) return;

            List<Paket> uygun = new List<Paket>();
            for (int i = 0; i < paketler.Count; i++)
                if (!paketler[i].KisayolYok) uygun.Add(paketler[i]);
            if (uygun.Count == 0) return;

            StaCalistir(delegate { UygulaIc(uygun); });
        }

        private static void UygulaIc(List<Paket> paketler)
        {
            Log.Baslik("Masaüstü kısayolları ve görev çubuğu");

            List<string> baslatKisayollari = BaslatMenusuKisayollari();

            KisayolKumesi masaustu = new KisayolKumesi();
            masaustu.Ekle(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            masaustu.Ekle(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));

            KisayolKumesi sabitli = new KisayolKumesi();
            sabitli.Ekle(SabitlenenlerKlasoru);
            string taskband = TaskbandMetni();

            List<string> sabitlenecek = new List<string>();

            for (int i = 0; i < paketler.Count; i++)
            {
                Paket p = paketler[i];
                string hedef;
                string lnk;
                try
                {
                    lnk = KisayolBul(p, baslatKisayollari, out hedef);
                }
                catch (Exception ex)
                {
                    Log.Warn("{0}: kısayol aranırken hata — {1}", p.Ad, ex.Message);
                    continue;
                }

                if (lnk == null)
                {
                    Log.Warn("{0}: program dosyası bulunamadı; kısayol oluşturulamadı.", p.Ad);
                    continue;
                }

                if (Masaustu) MasaustuneEkle(p, lnk, hedef, masaustu);

                if (GorevCubugu)
                {
                    if (sabitli.IceriyorMu(lnk, hedef) || TaskbandIceriyorMu(taskband, Path.GetFileName(lnk)))
                        Log.Info("{0}: görev çubuğunda zaten sabitli.", p.Ad);
                    else
                        sabitlenecek.Add(lnk);
                }
            }

            if (GorevCubugu && sabitlenecek.Count > 0)
                GorevCubugunaSabitle(sabitlenecek);
        }

        // ============================================================== masaüstü

        private static void MasaustuneEkle(Paket p, string lnk, string hedef, KisayolKumesi masaustu)
        {
            if (masaustu.IceriyorMu(lnk, hedef))
            {
                Log.Info("{0}: masaüstü kısayolu zaten var.", p.Ad);
                return;
            }

            string klasor = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(klasor) || !Directory.Exists(klasor))
            {
                Log.Warn("{0}: masaüstü klasörü bulunamadı.", p.Ad);
                return;
            }

            string yeni = Path.Combine(klasor, Path.GetFileName(lnk));
            try
            {
                File.Copy(lnk, yeni, true);
                masaustu.EkleDosya(yeni, hedef);
                Log.Info("{0}: masaüstü kısayolu oluşturuldu ({1}).", p.Ad, Path.GetFileName(yeni));
            }
            catch (Exception ex)
            {
                Log.Warn("{0}: masaüstü kısayolu oluşturulamadı — {1}", p.Ad, ex.Message);
            }
        }

        // ========================================================= görev çubuğu

        private static string SabitlenenlerKlasoru
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            }
        }

        /// <summary>
        /// Explorer'ın sabitlenenler kaydı (Taskband\Favorites). Bazı uygulamalar (ör. Steam)
        /// "User Pinned" klasörü dışından sabitlenir; adları yalnızca bu kayıtta görünür.
        /// İkili veri UTF-16 metin olarak (iki hizalamada) çözülür.
        /// </summary>
        private static string TaskbandMetni()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband"))
                {
                    byte[] veri = k == null ? null : k.GetValue("Favorites") as byte[];
                    if (veri == null || veri.Length < 2) return "";
                    return Encoding.Unicode.GetString(veri) + "\n" +
                           Encoding.Unicode.GetString(veri, 1, veri.Length - 1);
                }
            }
            catch
            {
                return "";
            }
        }

        private static bool TaskbandIceriyorMu(string taskband, string lnkAdi)
        {
            return !string.IsNullOrEmpty(taskband) && !string.IsNullOrEmpty(lnkAdi) &&
                   taskband.IndexOf(lnkAdi, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void GorevCubugunaSabitle(List<string> yeniKisayollar)
        {
            // Politika (HKCU\Software\Policies) yalnızca yönetici yazabilir; yazılamayacaksa
            // düzen dosyasına da dokunulmaz (yarım kalmış durum oluşmasın).
            if (!Yonetici.Yetkili())
            {
                Log.Warn("Görev çubuğuna sabitlemek için yönetici izni gerekiyor; sabitleme atlandı.");
                return;
            }

            // Düzen birikimlidir: daha önce politika ile sabitlenenler listeden çıkarılırsa
            // Windows onları kaldırır; bu yüzden eski girdiler korunur.
            List<string> liste = DuzenOku();
            List<string> eklenen = new List<string>();

            for (int i = 0; i < yeniKisayollar.Count; i++)
            {
                if (ListedeMi(liste, yeniKisayollar[i])) continue;
                liste.Add(yeniKisayollar[i]);
                eklenen.Add(Path.GetFileNameWithoutExtension(yeniKisayollar[i]));
            }

            // Kaldırılmış uygulamaların kısayolları listeden düşer.
            liste.RemoveAll(delegate (string s) { return !File.Exists(s); });

            if (eklenen.Count == 0 && PolitikaEtkinMi())
            {
                Log.Info("Görev çubuğu düzeni zaten güncel.");
                return;
            }

            try
            {
                DuzenYaz(liste);
            }
            catch (Exception ex)
            {
                Log.Warn("Görev çubuğu düzen dosyası yazılamadı: {0}", ex.Message);
                return;
            }

            if (!PolitikaYaz())
                return;

            PolitikayiYenile();

            if (eklenen.Count > 0)
                Log.Info("Görev çubuğuna sabitlenecek: {0}", string.Join(", ", eklenen.ToArray()));
            Log.Info("Sabitlemeler Windows oturumu kapatılıp açıldığında (veya Explorer yeniden " +
                     "başladığında) görünür. Kaldırmak istersen simgeye sağ tıklayıp \"Görev çubuğundan " +
                     "kaldır\" de; geri eklenmez.");
        }

        private static bool ListedeMi(List<string> liste, string yol)
        {
            for (int i = 0; i < liste.Count; i++)
                if (string.Equals(liste[i], yol, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Düzen dosyasındaki DesktopApplicationLinkPath girdilerini okur.</summary>
        private static List<string> DuzenOku()
        {
            List<string> liste = new List<string>();
            string dosya = DuzenDosyasi;
            if (!File.Exists(dosya)) return liste;

            try
            {
                XmlDocument xml = new XmlDocument();
                xml.Load(dosya);
                XmlNamespaceManager ns = new XmlNamespaceManager(xml.NameTable);
                ns.AddNamespace("taskbar", NsGorev);
                XmlNodeList dugumler = xml.SelectNodes("//taskbar:DesktopApp", ns);
                for (int i = 0; i < dugumler.Count; i++)
                {
                    XmlAttribute a = dugumler[i].Attributes["DesktopApplicationLinkPath"];
                    if (a != null && a.Value.Length > 0 && !ListedeMi(liste, a.Value)) liste.Add(a.Value);
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Eski görev çubuğu düzeni okunamadı ({0}); yeniden oluşturulacak.", ex.Message);
            }
            return liste;
        }

        private static void DuzenYaz(List<string> kisayollar)
        {
            XmlWriterSettings ayar = new XmlWriterSettings();
            ayar.Indent = true;
            ayar.Encoding = new UTF8Encoding(false);

            string gecici = DuzenDosyasi + ".yeni";
            using (XmlWriter w = XmlWriter.Create(gecici, ayar))
            {
                w.WriteStartDocument();
                w.WriteStartElement("LayoutModificationTemplate", NsDuzen);
                w.WriteAttributeString("xmlns", "defaultlayout", null, NsVarsayilan);
                w.WriteAttributeString("xmlns", "start", null, NsBaslat);
                w.WriteAttributeString("xmlns", "taskbar", null, NsGorev);
                w.WriteAttributeString("Version", "1");

                w.WriteStartElement("CustomTaskbarLayoutCollection", NsDuzen);   // ekleme kipi
                w.WriteStartElement("defaultlayout", "TaskbarLayout", NsVarsayilan);
                w.WriteStartElement("taskbar", "TaskbarPinList", NsGorev);

                for (int i = 0; i < kisayollar.Count; i++)
                {
                    w.WriteStartElement("taskbar", "DesktopApp", NsGorev);
                    w.WriteAttributeString("DesktopApplicationLinkPath", kisayollar[i]);
                    w.WriteAttributeString("PinGeneration", "1");
                    w.WriteEndElement();
                }

                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteEndDocument();
            }

            if (File.Exists(DuzenDosyasi)) File.Delete(DuzenDosyasi);
            File.Move(gecici, DuzenDosyasi);
        }

        private static bool PolitikaEtkinMi()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(PolitikaYolu))
                {
                    if (k == null) return false;
                    string yol = Convert.ToString(k.GetValue("StartLayoutFile", ""));
                    return string.Equals(yol, DuzenDosyasi, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Kullanıcı "Başlangıç düzeni" politikasını düzen dosyasına yönlendirir
        /// (grup ilkesindeki "Start Layout" ayarının kayıt defteri karşılığı).
        /// </summary>
        private static bool PolitikaYaz()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(PolitikaYolu))
                {
                    string mevcut = Convert.ToString(k.GetValue("StartLayoutFile", ""));
                    if (mevcut.Length > 0 &&
                        !string.Equals(mevcut, DuzenDosyasi, StringComparison.OrdinalIgnoreCase))
                    {
                        Log.Warn("Başka bir görev çubuğu düzeni politikası tanımlı ({0}); " +
                                 "üzerine yazılmadı. Sabitleme atlandı.", mevcut);
                        return false;
                    }

                    k.SetValue("StartLayoutFile", DuzenDosyasi, RegistryValueKind.ExpandString);
                    k.SetValue("LockedStartLayout", 1, RegistryValueKind.DWord);
                }
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                Log.Warn("Görev çubuğuna sabitlemek için yönetici izni gerekiyor; sabitleme atlandı.");
                return false;
            }
            catch (Exception ex)
            {
                Log.Warn("Görev çubuğu politikası yazılamadı: {0}", ex.Message);
                return false;
            }
        }

        /// <summary>
        /// OtoKurulum'un görev çubuğu politikasını ve düzen dosyasını kaldırır
        /// (--sabitleme-kaldir). Mevcut simgeler yerinde kalır.
        /// </summary>
        public static bool PolitikayiKaldir()
        {
            bool tamam = true;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(PolitikaYolu, true))
                {
                    if (k != null)
                    {
                        string mevcut = Convert.ToString(k.GetValue("StartLayoutFile", ""));
                        if (string.Equals(mevcut, DuzenDosyasi, StringComparison.OrdinalIgnoreCase))
                        {
                            k.DeleteValue("StartLayoutFile", false);
                            k.DeleteValue("LockedStartLayout", false);
                            Log.Info("Görev çubuğu düzeni politikası kaldırıldı.");
                        }
                        else if (mevcut.Length > 0)
                        {
                            Log.Info("Tanımlı düzen politikası OtoKurulum'a ait değil; dokunulmadı.");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Politika kaldırılamadı (yönetici gerekli olabilir): {0}", ex.Message);
                tamam = false;
            }

            try
            {
                if (File.Exists(DuzenDosyasi)) File.Delete(DuzenDosyasi);
            }
            catch { }

            PolitikayiYenile();
            return tamam;
        }

        [DllImport("userenv.dll", SetLastError = true)]
        private static extern bool RefreshPolicyEx(bool bMachine, uint dwOptions);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam,
            string lParam, uint flags, uint timeout, out UIntPtr result);

        /// <summary>Kullanıcı ilkesini yeniler ve kabuğa ayar değişikliğini bildirir.</summary>
        private static void PolitikayiYenile()
        {
            try { RefreshPolicyEx(false, 1); }   // RP_FORCE
            catch { }

            try
            {
                UIntPtr sonuc;
                SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, UIntPtr.Zero, "Policy",
                    0x0002, 3000, out sonuc);       // HWND_BROADCAST, WM_SETTINGCHANGE, SMTO_ABORTIFHUNG
            }
            catch { }
        }

        // ============================================================ kısayol bulma

        /// <summary>
        /// Uygulamanın Başlat menüsü kısayolunu bulur; yoksa programın yolundan
        /// kullanıcının Başlat menüsünde yenisini oluşturur. Bulunamazsa null.
        /// </summary>
        private static string KisayolBul(Paket p, List<string> baslatKisayollari, out string hedef)
        {
            hedef = "";

            for (int r = 0; r < p.KisayolAdlari.Length; r++)
            {
                Regex kalip = new Regex(p.KisayolAdlari[r], RegexOptions.IgnoreCase);
                for (int i = 0; i < baslatKisayollari.Count; i++)
                {
                    string lnk = baslatKisayollari[i];
                    if (!kalip.IsMatch(Path.GetFileNameWithoutExtension(lnk))) continue;

                    string t = HedefOku(lnk);
                    if (t.Length > 0 && File.Exists(t))
                    {
                        hedef = t;
                        return lnk;
                    }
                }
            }

            string exe = null;
            for (int i = 0; i < p.ProgramYollari.Length; i++)
            {
                string aday = Environment.ExpandEnvironmentVariables(p.ProgramYollari[i]);
                if (File.Exists(aday)) { exe = aday; break; }
            }
            if (exe == null) return null;

            string klasor = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            if (!Directory.Exists(klasor)) Directory.CreateDirectory(klasor);

            string yeni = Path.Combine(klasor, GorunenAd(p) + ".lnk");
            if (!Olustur(yeni, exe, p.ProgramArg, p.Aciklama))
                return null;

            Log.Info("{0}: Başlat menüsü kısayolu oluşturuldu.", p.Ad);
            hedef = exe;
            return yeni;
        }

        /// <summary>Kısayol dosyası için ad: ilk ad kalıbından (^Steam$ → Steam), yoksa paket adı.</summary>
        private static string GorunenAd(Paket p)
        {
            string ad = p.KisayolAdlari.Length > 0
                ? Regex.Replace(p.KisayolAdlari[0], @"[\^\$\\]", "")
                : p.Ad;
            foreach (char c in Path.GetInvalidFileNameChars()) ad = ad.Replace(c.ToString(), "");
            return ad.Trim().Length > 0 ? ad.Trim() : p.Anahtar;
        }

        private static List<string> BaslatMenusuKisayollari()
        {
            List<string> liste = new List<string>();
            KisayollariTopla(Environment.GetFolderPath(Environment.SpecialFolder.Programs), liste, 0);
            KisayollariTopla(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), liste, 0);
            return liste;
        }

        private static void KisayollariTopla(string klasor, List<string> liste, int derinlik)
        {
            if (string.IsNullOrEmpty(klasor) || derinlik > 4) return;
            try
            {
                if (!Directory.Exists(klasor)) return;
                liste.AddRange(Directory.GetFiles(klasor, "*.lnk"));
                string[] altlar = Directory.GetDirectories(klasor);
                for (int i = 0; i < altlar.Length; i++) KisayollariTopla(altlar[i], liste, derinlik + 1);
            }
            catch { }   // erişilemeyen klasörler atlanır
        }

        // ================================================================== COM

        /// <summary>Kısayolun hedef dosyasını okur (okunamazsa boş metin).</summary>
        public static string HedefOku(string lnk)
        {
            object sc = null;
            try
            {
                sc = Cagir(Wsh(), "CreateShortcut", lnk);
                return Convert.ToString(Ozellik(sc, "TargetPath")) ?? "";
            }
            catch
            {
                return "";
            }
            finally
            {
                if (sc != null) Marshal.ReleaseComObject(sc);
            }
        }

        /// <summary>Yeni bir .lnk kısayolu oluşturur (STA iş parçacığında çağrılmalı).</summary>
        public static bool Olustur(string lnk, string hedef, string arg, string aciklama)
        {
            object sc = null;
            try
            {
                sc = Cagir(Wsh(), "CreateShortcut", lnk);
                Ata(sc, "TargetPath", hedef);
                Ata(sc, "Arguments", arg ?? "");
                Ata(sc, "WorkingDirectory", Path.GetDirectoryName(hedef));
                Ata(sc, "IconLocation", hedef + ",0");
                if (!string.IsNullOrEmpty(aciklama)) Ata(sc, "Description", aciklama);
                Cagir(sc, "Save");
                return File.Exists(lnk);
            }
            catch (Exception ex)
            {
                Log.Warn("Kısayol oluşturulamadı ({0}): {1}", Path.GetFileName(lnk), ex.Message);
                return false;
            }
            finally
            {
                if (sc != null) Marshal.ReleaseComObject(sc);
            }
        }

        private static object Wsh()
        {
            if (_wsh == null)
                _wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            return _wsh;
        }

        private static object Cagir(object o, string ad, params object[] arg)
        {
            return o.GetType().InvokeMember(ad, BindingFlags.InvokeMethod, null, o, arg);
        }

        private static object Ozellik(object o, string ad)
        {
            return o.GetType().InvokeMember(ad, BindingFlags.GetProperty, null, o, null);
        }

        private static void Ata(object o, string ad, object deger)
        {
            o.GetType().InvokeMember(ad, BindingFlags.SetProperty, null, o, new object[] { deger });
        }

        /// <summary>İşi ayrı bir STA iş parçacığında çalıştırıp bitmesini bekler.</summary>
        public static void StaCalistir(Action is_)
        {
            Exception hata = null;
            Thread t = new Thread(delegate ()
            {
                try { is_(); }
                catch (Exception ex) { hata = ex; }
                finally
                {
                    if (_wsh != null)
                    {
                        try { Marshal.ReleaseComObject(_wsh); }
                        catch { }
                        _wsh = null;
                    }
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            t.Join();
            if (hata != null) Log.Warn("Kısayol işlemi sırasında hata: {0}", hata.Message);
        }

        /// <summary>Bir klasördeki kısayolların ad ve hedef kümesi (yineleme denetimi).</summary>
        private sealed class KisayolKumesi
        {
            private readonly Dictionary<string, bool> _adlar =
                new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, bool> _hedefler =
                new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            public void Ekle(string klasor)
            {
                if (string.IsNullOrEmpty(klasor)) return;
                try
                {
                    if (!Directory.Exists(klasor)) return;
                    string[] dosyalar = Directory.GetFiles(klasor, "*.lnk");
                    for (int i = 0; i < dosyalar.Length; i++)
                        EkleDosya(dosyalar[i], HedefOku(dosyalar[i]));
                }
                catch { }
            }

            public void EkleDosya(string lnk, string hedef)
            {
                _adlar[Path.GetFileName(lnk)] = true;
                string h = Normal(hedef);
                if (h.Length > 0) _hedefler[h] = true;
            }

            public bool IceriyorMu(string lnk, string hedef)
            {
                if (_adlar.ContainsKey(Path.GetFileName(lnk))) return true;
                string h = Normal(hedef);
                return h.Length > 0 && _hedefler.ContainsKey(h);
            }

            private static string Normal(string yol)
            {
                if (string.IsNullOrEmpty(yol)) return "";
                try { return Path.GetFullPath(yol).TrimEnd('\\'); }
                catch { return yol; }
            }
        }
    }
}
