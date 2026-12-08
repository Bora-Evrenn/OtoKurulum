$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$kod = @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
public class PW {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static Bitmap Capture(IntPtr h) {
    RECT r; GetWindowRect(h, out r);
    Bitmap bmp = new Bitmap(r.Right - r.Left, r.Bottom - r.Top);
    using (Graphics g = Graphics.FromImage(bmp)) {
      IntPtr hdc = g.GetHdc();
      PrintWindow(h, hdc, 2);
      g.ReleaseHdc(hdc);
    }
    return bmp;
  }
}
'@
Add-Type -TypeDefinition $kod -ReferencedAssemblies System.Drawing

$exe = 'C:\Users\Bora\AppData\Local\Cline\OtoKurulum\build\OtoKurulum.exe'
$png = 'C:\Users\Bora\AppData\Local\Cline\OtoKurulum\ekran.png'

$p = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 7
$p.Refresh()
Write-Host ("alive={0} title='{1}'" -f (-not $p.HasExited), $p.MainWindowTitle)
if ($p.HasExited) { exit 1 }
$bmp = [PW]::Capture($p.MainWindowHandle)
$bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Host ('kaydedildi: ' + $png)
Stop-Process -Id $p.Id -Force
