using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace OtoKurulum
{
    /// <summary>İndirme sonrası güvenilirlik kontrolünün sonucu.</summary>
    public sealed class DogrulamaSonucu
    {
        public bool AlanGuvenilir;
        public string Alan;

        public bool ImzaGecerli;
        public string Imzaci;
        public string ImzaDurumu;

        public bool HashKontrolEdildi;
        public bool HashEslesiyor;
        public string Sha256;
        public string BeklenenSha256;

        public bool ImzaciUyuyor;
        public string BeklenenImzaci;

        public bool Tamam;
        public string Ozet;
    }

    /// <summary>
    /// İndirilen kurulum dosyalarının güvenilirliğini doğrular:
    /// 1) Alan adı beyaz listesi (HTTPS yönlendirmeleri sonrası son alan adı),
    /// 2) SHA-256 özet (GitHub'ın yayınladığı "digest" veya sabit özet),
    /// 3) Authenticode dijital imza (WinVerifyTrust) + beklenen yayıncı adı.
    /// </summary>
    public static class Guvenlik
    {
        /// <summary>
        /// false yapılırsa doğrulama başarısız olsa da kuruluma devam edilir
        /// (yalnızca --dogrulama-yok ile; varsayılan: zorunlu).
        /// </summary>
        public static bool Zorunlu = true;

        // ---------------------------------------------------------- alan adı

        /// <summary>Alan adı, izinli alan adlarından biri (veya alt alanı) mi?</summary>
        public static bool AlanGuvenilirMi(string alan, string[] izinli)
        {
            if (string.IsNullOrEmpty(alan) || izinli == null || izinli.Length == 0) return false;

            string a = alan.Trim().ToLowerInvariant();
            for (int i = 0; i < izinli.Length; i++)
            {
                string iz = izinli[i].Trim().ToLowerInvariant();
                if (iz.Length == 0) continue;
                if (a == iz) return true;
                if (a.EndsWith("." + iz, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ sha256

        public static string Sha256(string dosya)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = new FileStream(dosya, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] ozet = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(ozet.Length * 2);
                for (int i = 0; i < ozet.Length; i++) sb.Append(ozet[i].ToString("x2"));
                return sb.ToString();
            }
        }

        // ---------------------------------------------------- dijital imza

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int WinVerifyTrust(IntPtr hwnd,
            [MarshalAs(UnmanagedType.LPStruct)] Guid eylemId, IntPtr veri);

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            public IntPtr pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pFile;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }

        private static readonly Guid EylemGenelDogrulama =
            new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2

        /// <summary>
        /// Dosyanın Authenticode imzasını doğrular (özet + sertifika zinciri + zaman damgası)
        /// ve imzalayan sertifikanın konusunu döndürür.
        /// </summary>
        public static bool ImzaDogrula(string dosya, out string imzaci, out string durum)
        {
            imzaci = "";
            durum = "";

            // 1) Dosyada gömülü imzalayan sertifikayı oku
            try
            {
                X509Certificate sertifika = X509Certificate.CreateFromSignedFile(dosya);
                if (sertifika == null)
                {
                    durum = "İmzasız";
                    return false;
                }
                imzaci = sertifika.Subject;
            }
            catch
            {
                durum = "İmzasız (dijital imza yok)";
                return false;
            }

            // 2) WinVerifyTrust ile tam doğrulama
            int kod = WinTrustDogrula(dosya);
            if (kod == 0)
            {
                durum = "Geçerli";
                return true;
            }

            if (kod == unchecked((int)0x80096010))
                durum = "Geçersiz — imzalandıktan sonra değiştirilmiş (0x80096010)";
            else if (kod == unchecked((int)0x800B0109))
                durum = "Geçersiz — güvenilmeyen kök sertifika (0x800B0109)";
            else if (kod == unchecked((int)0x800B0100))
                durum = "İmzasız (0x800B0100)";
            else
                durum = "Geçersiz (0x" + kod.ToString("X8") + ")";

            return false;
        }

        private static int WinTrustDogrula(string dosya)
        {
            IntPtr yolPtr = IntPtr.Zero;
            IntPtr dosyaPtr = IntPtr.Zero;
            IntPtr veriPtr = IntPtr.Zero;

            try
            {
                yolPtr = Marshal.StringToHGlobalUni(dosya);

                WINTRUST_FILE_INFO bilgi = new WINTRUST_FILE_INFO();
                bilgi.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO));
                bilgi.pcwszFilePath = yolPtr;

                dosyaPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
                Marshal.StructureToPtr(bilgi, dosyaPtr, false);

                WINTRUST_DATA veri = new WINTRUST_DATA();
                veri.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA));
                veri.dwUIChoice = 2;           // WTD_UI_NONE
                veri.fdwRevocationChecks = 0;  // WTD_REVOKE_NONE
                veri.dwUnionChoice = 1;        // WTD_CHOICE_FILE
                veri.pFile = dosyaPtr;
                veri.dwStateAction = 1;        // WTD_STATEACTION_VERIFY
                veri.dwProvFlags = 0x10;       // WTD_REVOCATION_CHECK_NONE

                veriPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_DATA)));
                Marshal.StructureToPtr(veri, veriPtr, false);

                int sonuc = WinVerifyTrust(IntPtr.Zero, EylemGenelDogrulama, veriPtr);

                try
                {
                    WINTRUST_DATA kapat =
                        (WINTRUST_DATA)Marshal.PtrToStructure(veriPtr, typeof(WINTRUST_DATA));
                    kapat.dwStateAction = 2;   // WTD_STATEACTION_CLOSE
                    Marshal.StructureToPtr(kapat, veriPtr, false);
                    WinVerifyTrust(IntPtr.Zero, EylemGenelDogrulama, veriPtr);
                }
                catch { }

                return sonuc;
            }
            finally
            {
                if (veriPtr != IntPtr.Zero) Marshal.FreeHGlobal(veriPtr);
                if (dosyaPtr != IntPtr.Zero) Marshal.FreeHGlobal(dosyaPtr);
                if (yolPtr != IntPtr.Zero) Marshal.FreeHGlobal(yolPtr);
            }
        }
        // ------------------------------------------------------ birleşik kontrol

        /// <summary>İmzalayan konusu, beklenen yayıncılardan birini içeriyor mu?</summary>
        public static bool ImzaciUyuyorMu(string konu, string[] beklenen)
        {
            if (beklenen == null || beklenen.Length == 0) return true; // yalnızca "geçerli imza" aranır
            if (string.IsNullOrEmpty(konu)) return false;

            for (int i = 0; i < beklenen.Length; i++)
            {
                string b = beklenen[i];
                if (string.IsNullOrEmpty(b)) continue;
                if (konu.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>
        /// Paket için alan adı + hash + imza kontrollerini yapar, sonucu günlüğe yazar.
        /// </summary>
        public static DogrulamaSonucu Dogrula(Paket p, Indirme indirme)
        {
            DogrulamaSonucu s = new DogrulamaSonucu();
            s.Alan = indirme.Alan;
            s.Sha256 = indirme.Sha256;
            s.BeklenenSha256 = indirme.BeklenenSha256;

            Log.Baslik(p.Ad + " — güvenilirlik kontrolü");

            // 1) Kaynak alan adı beyaz listesi
            s.AlanGuvenilir = AlanGuvenilirMi(indirme.Alan, p.GuvenilirAlanlar);
            if (s.AlanGuvenilir)
                Log.Info("Kaynak: {0} — güvenilir alan adı listesinde.", indirme.Alan);
            else
                Log.Error("Kaynak alan adı güvenilir listede değil: {0}", indirme.Alan);

            // 2) SHA-256 özeti
            if (!string.IsNullOrEmpty(s.BeklenenSha256))
            {
                s.HashKontrolEdildi = true;
                s.HashEslesiyor = string.Equals(s.BeklenenSha256, s.Sha256,
                    StringComparison.OrdinalIgnoreCase);

                if (s.HashEslesiyor)
                    Log.Info("SHA-256 eşleşti: {0}", s.Sha256);
                else
                    Log.Error("SHA-256 UYUŞMUYOR! beklenen: {0}, indirilen: {1}",
                        s.BeklenenSha256, s.Sha256);
            }
            else
            {
                Log.Info("SHA-256 (bilgi): {0}", s.Sha256);
                Log.Ayrinti("Bu paket için önceden yayınlanmış bir özet yok; imza kontrolü esas alınıyor.");
            }

            // 3) Authenticode imza
            string imzaci, durum;
            s.ImzaGecerli = ImzaDogrula(indirme.Dosya, out imzaci, out durum);
            s.Imzaci = imzaci;
            s.ImzaDurumu = durum;
            s.BeklenenImzaci = (p.Imzacilar != null && p.Imzacilar.Length > 0)
                ? string.Join(" | ", p.Imzacilar) : "";

            if (s.ImzaGecerli) Log.Info("Dijital imza: geçerli — {0}", Kisa(konus: imzaci));
            else if (p.ImzaGerekmez) Log.Warn("Dijital imza yok ({0}); bu pakette imza zorunlu değil.", durum);
            else Log.Error("Dijital imza doğrulanamadı: {0}", durum);

            s.ImzaciUyuyor = s.ImzaGecerli && ImzaciUyuyorMu(imzaci, p.Imzacilar);
            if (s.ImzaGecerli)
            {
                if (s.ImzaciUyuyor && !string.IsNullOrEmpty(s.BeklenenImzaci))
                    Log.Info("Yayıncı doğrulandı (beklenen: {0}).", s.BeklenenImzaci);
                else if (!s.ImzaciUyuyor)
                    Log.Error("Yayıncı beklenenden farklı! beklenen: {0}, imzalayan: {1}",
                        s.BeklenenImzaci, Kisa(konus: imzaci));
            }
            else if (p.ImzaGerekmez)
            {
                Log.Warn("Sabit SHA-256 doğrulaması esas alınıyor (imza yok).");
            }

            // İmza varsa yayıncı da eşleşmeli; imza yoksa ve paket izin veriyorsa
            // yalnızca sabit SHA-256 eşleşmesi yeterlidir.
            bool imzaKontroluGecti;
            if (s.ImzaGecerli) imzaKontroluGecti = s.ImzaciUyuyor;
            else if (p.ImzaGerekmez) imzaKontroluGecti = s.HashKontrolEdildi && s.HashEslesiyor;
            else imzaKontroluGecti = false;

            s.Tamam = s.AlanGuvenilir && imzaKontroluGecti
                      && (!s.HashKontrolEdildi || s.HashEslesiyor);

            s.Ozet = s.Tamam
                ? string.Format("kaynak {0}, imza {1}, yayıncı {2}", s.Alan, s.ImzaDurumu, Kisa(konus: s.Imzaci))
                : string.Format("kaynak={0} imza={1} yayıncıUyumu={2} hash={3}",
                    s.AlanGuvenilir, s.ImzaDurumu, s.ImzaciUyuyor,
                    s.HashKontrolEdildi ? (s.HashEslesiyor ? "eşleşti" : "uyuşmadı") : "kontrol edilmedi");

            if (s.Tamam) Log.Info("Sonuç: GÜVENİLİR — {0}", s.Ozet);
            else Log.Error("Sonuç: GÜVENİLİR DEĞİL — {0}", s.Ozet);

            return s;
        }

        /// <summary>Sertifika konusundan okunabilir yayıncı adı çıkarır.</summary>
        private static string Kisa(string konus)
        {
            if (string.IsNullOrEmpty(konus)) return "(bilinmiyor)";

            string[] parcalar = konus.Split(',');
            for (int i = 0; i < parcalar.Length; i++)
            {
                string p = parcalar[i].Trim();
                if (p.StartsWith("O=", StringComparison.OrdinalIgnoreCase))
                    return p.Substring(2).Trim();
            }
            return parcalar[0].Trim();
        }
    }
}
