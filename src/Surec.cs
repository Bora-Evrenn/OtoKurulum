using System;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace OtoKurulum
{
    /// <summary>
    /// Süreç çalıştırma yardımcısı: çıktıyı satır satır iletir, iptal edilebilir.
    /// winget ilerleme çubukları "\r" ile aynı satırı yeniden yazdığı için
    /// çıktı hem "\r" hem "\n" sınırlarında bölünür ve süs karakterleri ayıklanır.
    /// </summary>
    public static class Surec
    {
        private static readonly Regex Ansi = new Regex(@"\x1B\[[0-9;?]*[ -/]*[@-~]", RegexOptions.Compiled);
        private static readonly char[] SusChars = new char[] { '█', '▒', '░', '▓', '■', '▬', '\b', '\a', '\0', '▄', '▀' };

        public static int Calistir(string dosya, string argumanlar, string dizin,
                                   Action<string> satir, Func<bool> iptal, int zamanAsimiMs)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = dosya;
            psi.Arguments = argumanlar ?? "";
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;
            if (!string.IsNullOrEmpty(dizin)) psi.WorkingDirectory = dizin;

            using (Process p = new Process())
            {
                p.StartInfo = psi;
                try
                {
                    p.Start();
                }
                catch (Exception ex)
                {
                    // ör. winget kurulu değil: çağıran tarafa "başlatılamadı" kodu döner
                    Log.Ayrinti("{0} başlatılamadı: {1}", dosya, ex.Message);
                    return -1;
                }

                Thread tOut = new Thread(delegate ()
                {
                    try { Oku(p.StandardOutput, satir); }
                    catch { }
                });
                Thread tErr = new Thread(delegate ()
                {
                    try { Oku(p.StandardError, satir); }
                    catch { }
                });
                tOut.IsBackground = true;
                tErr.IsBackground = true;
                tOut.Start();
                tErr.Start();

                int gecen = 0;
                while (!p.WaitForExit(250))
                {
                    gecen += 250;
                    if (iptal != null && iptal())
                    {
                        Durdur(p);
                        return -3;
                    }
                    if (zamanAsimiMs > 0 && gecen > zamanAsimiMs)
                    {
                        Log.Warn("{0} zaman aşımına uğradı, sonlandırılıyor.", dosya);
                        Durdur(p);
                        return -2;
                    }
                }
                p.WaitForExit(); // çıkış kodunu ve çıktı akışlarının bitmesini garantile
                tOut.Join(3000);
                tErr.Join(3000);

                return p.ExitCode;
            }
        }

        /// <summary>
        /// Süreci alt süreçleriyle birlikte durdurur (winget/kurulumcu, asıl kurulumu
        /// alt süreçte yürütür; yalnızca üst süreci öldürmek kurulumu yetim bırakıyordu).
        /// </summary>
        private static void Durdur(Process p)
        {
            try
            {
                if (p.HasExited) return;
                ProcessStartInfo psi = new ProcessStartInfo("taskkill.exe",
                    "/PID " + p.Id + " /T /F");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process tk = Process.Start(psi))
                    tk.WaitForExit(10000);
            }
            catch { }

            try
            {
                if (!p.HasExited) p.Kill();
            }
            catch { }
        }

        private static void Oku(System.IO.StreamReader reader, Action<string> satir)
        {
            StringBuilder sb = new StringBuilder();
            int c;
            while ((c = reader.Read()) >= 0)
            {
                if (c == '\r' || c == '\n')
                {
                    if (sb.Length > 0)
                    {
                        Metin(sb.ToString(), satir);
                        sb.Length = 0;
                    }
                }
                else
                {
                    sb.Append((char)c);
                }
            }
            if (sb.Length > 0) Metin(sb.ToString(), satir);
        }

        /// <summary>Gürültüyü (ilerleme çubuğu, ANSI, süsleme) ayıklayıp satırı iletir.</summary>
        private static void Metin(string ham, Action<string> satir)
        {
            if (satir == null || string.IsNullOrEmpty(ham)) return;

            string s = Ansi.Replace(ham, "");
            if (s.IndexOfAny(SusChars) >= 0)
            {
                StringBuilder sb = new StringBuilder(s.Length);
                for (int i = 0; i < s.Length; i++)
                    if (Array.IndexOf(SusChars, s[i]) < 0) sb.Append(s[i]);
                s = sb.ToString();
            }
            s = s.Trim();

            if (s.Length < 2) return;

            bool sadeceSus = true;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch != '-' && ch != '\\' && ch != '|' && ch != '/' && ch != ' ' && ch != '.')
                {
                    sadeceSus = false;
                    break;
                }
            }
            if (sadeceSus) return;

            try { satir(s); }
            catch { }
        }
    }
}
