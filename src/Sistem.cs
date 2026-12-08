using System;
using System.IO;
using Microsoft.Win32;

namespace OtoKurulum
{
    /// <summary>Sistem durumu yardımcıları: bekleyen yeniden başlatma vb.</summary>
    public static class Sistem
    {
        /// <summary>
        /// Windows'ta yeniden başlatma bekliyor mu? (Bekleyen dosya kopyalama/silme işlemleri,
        /// CBS veya Windows Update bayrakları.) Bazı kurulumlar (özellikle NVIDIA) bu durumda
        /// erken hata verir.
        /// </summary>
        public static bool BekleyenYenidenBaslatma(out string neden)
        {
            neden = "";

            string[] anahtarlar = new string[]
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootInProgress"
            };

            for (int i = 0; i < anahtarlar.Length; i++)
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(anahtarlar[i]))
                    {
                        if (k != null)
                        {
                            neden = "Windows tarafında bekleyen yeniden başlatma (" + anahtarlar[i] + ")";
                            return true;
                        }
                    }
                }
                catch { }
            }

            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Session Manager"))
                {
                    if (k != null)
                    {
                        object bekleyen = k.GetValue("PendingFileRenameOperations");
                        string[] islemler = bekleyen as string[];
                        if (islemler != null && islemler.Length > 0)
                        {
                            neden = "Bekleyen dosya işlemleri (PendingFileRenameOperations)";
                            return true;
                        }
                    }
                }
            }
            catch { }

            return false;
        }

        // ------------------------------------------------------------ PATH

        /// <summary>
        /// Klasörü <b>kullanıcı</b> PATH değişkenine ekler (zaten varsa dokunmaz).
        /// Yeni açılan terminaller değişikliği görür; yönetici izni gerekmez.
        /// </summary>
        public static bool KullaniciYolunaEkle(string klasor, out bool zatenVardi)
        {
            zatenVardi = false;
            if (string.IsNullOrEmpty(klasor)) return false;

            string hedef = klasor.TrimEnd('\\');
            string mevcut = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
            if (mevcut == null) mevcut = "";

            string[] parcalar = mevcut.Split(';');
            for (int i = 0; i < parcalar.Length; i++)
            {
                string p = parcalar[i].Trim().TrimEnd('\\');
                if (p.Length == 0) continue;
                if (string.Equals(p, hedef, StringComparison.OrdinalIgnoreCase))
                {
                    zatenVardi = true;
                    return true;
                }
            }

            string yeni = mevcut.Trim().Length == 0
                ? hedef
                : mevcut.TrimEnd(';') + ";" + hedef;

            if (yeni.Length > 30000)
            {
                Log.Warn("Kullanıcı PATH değişkeni çok uzun; {0} eklenmedi.", hedef);
                return false;
            }

            try
            {
                Environment.SetEnvironmentVariable("Path", yeni, EnvironmentVariableTarget.User);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn("Kullanıcı PATH değişkeni güncellenemedi: {0}", ex.Message);
                return false;
            }
        }
    }

    /// <summary>
    /// Aynı anda iki kurulumun çalışmasını engelleyen kilit.
    /// İkinci örnek indirme dosyalarına çakışmadan önce durdurulur.
    /// </summary>
    public sealed class KurulumKilidi : IDisposable
    {
        private FileStream _akis;

        /// <summary>Kilidi almayı dener; alınamazsa null döner ve <paramref name="mesaj"/> açıklanır.</summary>
        public static KurulumKilidi Dene(out string mesaj)
        {
            mesaj = "";
            string yol = Path.Combine(Log.DataDirectory, "kurulum.lock");

            try
            {
                KurulumKilidi kilit = new KurulumKilidi();
                kilit._akis = new FileStream(yol, FileMode.Create, FileAccess.Write, FileShare.None);

                // Bilgi amaçlı: hangi süreç kilitli tutuyor
                byte[] veri = System.Text.Encoding.UTF8.GetBytes(
                    "pid=" + System.Diagnostics.Process.GetCurrentProcess().Id +
                    " baslangic=" + DateTime.Now.ToString("s"));
                kilit._akis.Write(veri, 0, veri.Length);
                kilit._akis.Flush();

                return kilit;
            }
            catch (IOException)
            {
                mesaj = "Başka bir OtoKurulum kurulumu şu anda çalışıyor. " +
                        "O kurulum bitmeden yeni bir kurulum başlatılamaz.";
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                mesaj = "Kurulum kilidi oluşturulamadı (yetki). Kilit dosyası: " + yol;
                return null;
            }
            catch (Exception ex)
            {
                mesaj = "Kurulum kilidi alınamadı: " + ex.Message;
                return null;
            }
        }

        public void Dispose()
        {
            try
            {
                if (_akis != null)
                {
                    _akis.Dispose();
                    _akis = null;
                }
            }
            catch { }

            try
            {
                string yol = Path.Combine(Log.DataDirectory, "kurulum.lock");
                if (File.Exists(yol)) File.Delete(yol);
            }
            catch { }
        }
    }
}
