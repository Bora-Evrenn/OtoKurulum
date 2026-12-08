# OtoKurulum - derleme betiği (.NET Framework / csc.exe)
# Kullanım: powershell -ExecutionPolicy Bypass -File .\build.ps1

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root "src"
$tools = Join-Path $root "tools"
$out  = Join-Path $root "build"

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "csc.exe bulunamadı. .NET Framework 4.x kurulu olmalı."
}

New-Item -ItemType Directory -Force -Path $out | Out-Null

$sources = Get-ChildItem -Path $src -Filter *.cs | ForEach-Object { $_.FullName }
if ($sources.Count -eq 0) { throw "Kaynak dosya bulunamadı: $src" }

$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll"
)

$common = @(
    "/nologo",
    "/optimize+",
    "/platform:anycpu",
    "/codepage:65001",
    "/warn:4",
    "/nowarn:1591"
)

Write-Host "Kaynak dosya sayısı: $($sources.Count)" -ForegroundColor Cyan

# ---------------------------------------------------------------- 1) Simge
$iconFile = Join-Path $src "app.ico"
if (-not (Test-Path $iconFile)) {
    Write-Host "Simge üretiliyor (src\app.ico) ..." -ForegroundColor Cyan
    $makeIcon = Join-Path $out "makeicon.exe"
    $iconSrc = @((Join-Path $src "Logo.cs"), (Join-Path $tools "MakeIcon.cs"))
    $iconOut = & $csc @common "/target:exe" "/out:$makeIcon" "/r:System.Drawing.dll" @iconSrc 2>&1
    if ($LASTEXITCODE -ne 0) {
        $iconOut | ForEach-Object { Write-Host $_ -ForegroundColor Yellow }
        Write-Host "Simge üretilemedi; simgesiz devam ediliyor." -ForegroundColor Yellow
    } else {
        & $makeIcon $iconFile | Out-Null
    }
}
if (Test-Path $iconFile) {
    $common += "/win32icon:$iconFile"
    Write-Host "Simge kullanılıyor: src\app.ico" -ForegroundColor Cyan
}

# UAC bildirimi: yalnızca arayüz exe'sine gömülür -> uygulama her zaman yönetici çalışır.
$manifestFile = Join-Path $src "app.manifest"
$guiFlags = @()
if (Test-Path $manifestFile) {
    $guiFlags += "/win32manifest:$manifestFile"
    Write-Host "UAC bildirimi gömülüyor: src\app.manifest (requireAdministrator)" -ForegroundColor Cyan
} else {
    Write-Host "UYARI: src\app.manifest yok; arayüz yönetici olarak zorlanmayacak." -ForegroundColor Yellow
}

# Kilitli (çalışan) bir exe varsa derleme öncesi yanına taşı.
function Clear-LockedOutput([string]$path) {
    if (-not (Test-Path $path)) { return }
    try {
        $fs = [System.IO.File]::Open($path, 'Open', 'ReadWrite', 'None')
        $fs.Close()
    } catch {
        $stamp = Get-Date -Format "yyyyMMdd-HHmmss"
        $newName = [System.IO.Path]::Combine(
            [System.IO.Path]::GetDirectoryName($path),
            [System.IO.Path]::GetFileNameWithoutExtension($path) + ".eski-" + $stamp + ".exe")
        try {
            Move-Item -LiteralPath $path -Destination $newName -Force -ErrorAction Stop
            Write-Host "  (kilitli dosya yana taşındı: $(Split-Path $newName -Leaf))" -ForegroundColor Yellow
        } catch {
            throw "Çıktı dosyası kilitli ve taşınamadı: $path. Çalışan OtoKurulum penceresini kapatın."
        }
    }
}

# ---------------------------------------------------------------- 2) Arayüz
Write-Host "Arayüz derleniyor (OtoKurulum.exe) ..." -ForegroundColor Cyan
Clear-LockedOutput (Join-Path $out "OtoKurulum.exe")
$guiOut = & $csc @common @guiFlags "/target:winexe" "/out:$out\OtoKurulum.exe" @refs @sources 2>&1
if ($LASTEXITCODE -ne 0) {
    $guiOut | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    throw "Arayüz derlemesi başarısız (kod $LASTEXITCODE)"
}
if ($guiOut) { $guiOut | ForEach-Object { Write-Host $_ -ForegroundColor Yellow } }

# ---------------------------------------------------------------- 3) Konsol
Write-Host "Konsol derleniyor (OtoKurulum-cli.exe) ..." -ForegroundColor Cyan
Clear-LockedOutput (Join-Path $out "OtoKurulum-cli.exe")
$cliOut = & $csc @common "/target:exe" "/out:$out\OtoKurulum-cli.exe" @refs @sources 2>&1
if ($LASTEXITCODE -ne 0) {
    $cliOut | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    throw "Konsol derlemesi başarısız (kod $LASTEXITCODE)"
}
if ($cliOut) { $cliOut | ForEach-Object { Write-Host $_ -ForegroundColor Yellow } }

Write-Host ""
Write-Host "Derleme tamamlandı:" -ForegroundColor Green
Get-ChildItem $out -Filter "OtoKurulum*.exe" | Select-Object Name, @{n="Boyut (KB)";e={[math]::Round($_.Length/1KB,1)}}, LastWriteTime | Format-Table -AutoSize
