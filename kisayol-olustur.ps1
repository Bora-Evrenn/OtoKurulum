# OtoKurulum - masaustu kisayolu olusturma
# Kullanim: powershell -ExecutionPolicy Bypass -File .\kisayol-olustur.ps1

$ErrorActionPreference = "Stop"

$root    = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe     = Join-Path $root "build\OtoKurulum.exe"
$workDir = Join-Path $root "build"
$desktop = [Environment]::GetFolderPath("Desktop")

if (-not (Test-Path $exe)) {
    throw "OtoKurulum.exe bulunamadi. Once .\derle.bat calistirin."
}
if ([string]::IsNullOrEmpty($desktop) -or -not (Test-Path $desktop)) {
    throw "Masaustu klasoru bulunamadi."
}

$shell = New-Object -ComObject WScript.Shell

$lnkPath = Join-Path $desktop "OtoKurulum.lnk"
$lnk = $shell.CreateShortcut($lnkPath)
$lnk.TargetPath       = $exe
$lnk.WorkingDirectory = $workDir
$lnk.IconLocation     = "$exe,0"
$lnk.Description      = "OtoKurulum - toplu uygulama kurulumu (Steam, VS Code, Firefox Dev Edition, OpenCode, Cline, Claude, Discord, NVIDIA App)"
$lnk.WindowStyle      = 1
$lnk.Save()

Write-Host "Olusturuldu: $lnkPath" -ForegroundColor Green
Get-ChildItem $desktop -Filter "OtoKurulum*.lnk" | Select-Object Name, LastWriteTime | Format-Table -AutoSize
