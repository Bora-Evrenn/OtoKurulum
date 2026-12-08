using System;
using System.IO;
using System.Text;

namespace OtoKurulum
{
    /// <summary>
    /// Basit iş parçacığı güvenli günlükleyici. Hem arayüze (Message olayı)
    /// hem de %APPDATA%\OtoKurulum\otokurulum.log dosyasına yazar.
    /// </summary>
    public static class Log
    {
        private static readonly object Sync = new object();
        private static string _logFile;

        /// <summary>Her yeni satırda tetiklenir (arayüz abone olur).</summary>
        public static event Action<string> Message;

        /// <summary>Ayrıntılı (winget çıktısı) günlükleme açık mı?</summary>
        public static bool Verbose = true;

        private static string _dataDir;

        public static string DataDirectory
        {
            get
            {
                string dir = _dataDir;
                if (dir != null) return dir;
                dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "OtoKurulum");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                _dataDir = dir;
                return dir;
            }
        }

        /// <summary>
        /// Güvenli biçimlendirme: argüman yoksa metin olduğu gibi kullanılır
        /// (ör. hata iletisindeki "{" karakteri FormatException fırlatmaz).
        /// </summary>
        private static string Bicimle(string format, object[] args)
        {
            if (format == null) return "";
            if (args == null || args.Length == 0) return format;
            try { return string.Format(format, args); }
            catch (FormatException) { return format + " " + string.Join(" | ", Array.ConvertAll(args, Convert.ToString)); }
        }

        public static string LogFilePath
        {
            get
            {
                if (_logFile == null) _logFile = Path.Combine(DataDirectory, "otokurulum.log");
                return _logFile;
            }
        }

        public static void Info(string format, params object[] args)
        {
            Write("BILGI", Bicimle(format, args));
        }

        public static void Warn(string format, params object[] args)
        {
            Write("UYARI", Bicimle(format, args));
        }

        public static void Error(string format, params object[] args)
        {
            Write("HATA ", Bicimle(format, args));
        }

        public static void Baslik(string text)
        {
            Write("=====", text);
        }

        /// <summary>winget / kurulum çıktısı: ayrıntılı kip kapalıysa yalnızca dosyaya yazar.</summary>
        public static void Ayrinti(string format, params object[] args)
        {
            string text = Bicimle(format, args);
            if (Verbose) Write("  >> ", text);
            else WriteDosya("  >> ", text);
        }

        private static void Write(string level, string text)
        {
            string line = WriteDosya(level, text);

            Action<string> handler = Message;
            if (handler != null)
            {
                try { handler(line); }
                catch { }
            }
        }

        private static string WriteDosya(string level, string text)
        {
            string line = string.Format("{0:yyyy-MM-dd HH:mm:ss} [{1}] {2}", DateTime.Now, level, text);

            lock (Sync)
            {
                try
                {
                    FileInfo fi = new FileInfo(LogFilePath);
                    if (!fi.Exists || fi.Length > 2 * 1024 * 1024)
                        File.WriteAllText(LogFilePath, line + Environment.NewLine, Encoding.UTF8);
                    else
                        File.AppendAllText(LogFilePath, line + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // Günlük yazılamıyorsa sessizce devam et.
                }
            }
            return line;
        }
    }
}
