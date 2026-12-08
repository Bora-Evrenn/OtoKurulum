$ErrorActionPreference = 'Stop'
$kod = @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public class ManifestOku {
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern IntPtr LoadLibraryExW(string dosya, IntPtr h, uint bayrak);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern IntPtr FindResourceW(IntPtr hModule, IntPtr ad, IntPtr tur);
  [DllImport("kernel32.dll")]
  public static extern uint SizeofResource(IntPtr hModule, IntPtr hRes);
  [DllImport("kernel32.dll")]
  public static extern IntPtr LoadResource(IntPtr hModule, IntPtr hRes);
  [DllImport("kernel32.dll")]
  public static extern IntPtr LockResource(IntPtr veri);
  [DllImport("kernel32.dll")]
  public static extern bool FreeLibrary(IntPtr hModule);

  public static string Oku(string dosya) {
    IntPtr h = LoadLibraryExW(dosya, IntPtr.Zero, 0x00000002); // LOAD_LIBRARY_AS_DATAFILE
    if (h == IntPtr.Zero) return "HATA: acilamadi (" + Marshal.GetLastWin32Error() + ")";
    try {
      IntPtr bilgi = FindResourceW(h, new IntPtr(1), new IntPtr(24));  // RT_MANIFEST = 24
      if (bilgi == IntPtr.Zero) return "RT_MANIFEST kaynagi YOK";
      uint boyut = SizeofResource(h, bilgi);
      IntPtr veri = LockResource(LoadResource(h, bilgi));
      if (veri == IntPtr.Zero || boyut == 0) return "kaynak okunamadi";
      byte[] tampon = new byte[boyut];
      Marshal.Copy(veri, tampon, 0, (int)boyut);
      return Encoding.UTF8.GetString(tampon);
    } finally { FreeLibrary(h); }
  }
}
'@
Add-Type -TypeDefinition $kod

foreach ($f in @('C:\Users\Bora\AppData\Local\Cline\OtoKurulum\build\OtoKurulum.exe',
                 'C:\Users\Bora\AppData\Local\Cline\OtoKurulum\build\OtoKurulum-cli.exe')) {
    Write-Host ("=== " + (Split-Path $f -Leaf) + " ===") -ForegroundColor Cyan
    $m = [ManifestOku]::Oku($f)
    if ($m -like 'HATA*' -or $m -eq 'RT_MANIFEST kaynagi YOK' -or $m -eq 'kaynak okunamadi') {
        Write-Host $m -ForegroundColor Yellow
    } else {
        $satirlar = ($m -split "`n") | Where-Object { $_ -match 'requestedExecutionLevel|assemblyIdentity|supportedOS|requireAdministrator|asInvoker' }
        $satirlar | ForEach-Object { Write-Host ("  " + $_.Trim()) }
    }
}
