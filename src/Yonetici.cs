using System;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows.Forms;

namespace OtoKurulum
{
    /// <summary>Yönetici (UAC) yetkisi yardımcıları.</summary>
    public static class Yonetici
    {
        /// <summary>Süreç yükseltilmiş (yönetici) olarak mı çalışıyor?</summary>
        public static bool Yetkili()
        {
            try
            {
                using (WindowsIdentity kimlik = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal asil = new WindowsPrincipal(kimlik);
                    return asil.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Uygulamayı yönetici olarak yeniden başlatır (UAC istemi gösterilir).
        /// Başarılı olursa true döner; çağıran taraf mevcut süreci kapatmalıdır.
        /// </summary>
        public static bool YenidenBaslat(string argumanlar)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.Arguments = argumanlar;
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn("Yönetici olarak yeniden başlatılamadı: {0}", ex.Message);
                return false;
            }
        }

        /// <summary>Seçilen paketlerden en az biri yönetici gerektiriyor mu?</summary>
        public static bool Gerekli(System.Collections.Generic.IList<Paket> paketler)
        {
            if (paketler == null) return false;
            for (int i = 0; i < paketler.Count; i++)
                if (paketler[i].YoneticiGerekir) return true;
            return false;
        }
    }
}
