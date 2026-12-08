using System;
using System.Collections.Generic;
using System.Net;
using System.Windows.Forms;

namespace OtoKurulum
{
    /// <summary>
    /// Giriş noktası. Parametresiz çalıştırıldığında arayüz açılır.
    /// <c>--secim "steam,discord" --baslat</c> verilirse seçim hazır gelir ve
    /// kurulum kendiliğinden başlar (yönetici olarak yeniden başlatmada kullanılır).
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                // TLS 1.2 (değer doğrudan yazıldı: eski derleyicilerde ad tanımlı olmayabilir)
                ServicePointManager.SecurityProtocol =
                    ServicePointManager.SecurityProtocol | (SecurityProtocolType)3072;
            }
            catch { }

            // Konsol (sessiz) kip
            if (Konsol.IstekMi(args))
                return Konsol.Calistir(args);

            Konsol.OrtakSecenekleriOku(args);   // --kisayolsuz / --sabitlemesiz / --varsayilan-yok

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            AnaForm form = new AnaForm(Secim(args), OtomatikBaslat(args));
            Application.Run(form);

            // Pencere kapandıktan sonra artık süreç kalmasın (yarıda kalan iş parçacıkları
            // veya gizli pencereler süreci ayakta tutmasın).
            Environment.Exit(0);
            return 0;
        }

        /// <summary>--secim / --sec parametresindeki anahtar listesini okur.</summary>
        private static List<string> Secim(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if ((a == "--secim" || a == "--sec") && i + 1 < args.Length)
                {
                    string[] parcalar = args[i + 1].Split(
                        new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    List<string> liste = new List<string>();
                    for (int j = 0; j < parcalar.Length; j++)
                        liste.Add(parcalar[j].ToLowerInvariant());
                    return liste;
                }
            }
            return null;
        }

        /// <summary>--baslat verildi mi?</summary>
        private static bool OtomatikBaslat(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], "--baslat", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
