param(
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$srcDir = Join-Path $root "src"
$distDir = Join-Path $root "dist"
$iconPath = Join-Path $root "assets\icon.ico"
$outputExe = Join-Path $distDir "Tekla.exe"

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

# Generate icon if missing
if (-not (Test-Path $iconPath)) {
    & (Join-Path $PSScriptRoot "generate-icon.ps1") -OutputPath $iconPath
}

# Optional version override in AppInfo.cs for CI tags
$appInfoPath = Join-Path $srcDir "AppInfo.cs"
if ($Version -ne "") {
    $cleanVer = $Version.TrimStart("v", "V")
    $asmVer = if (($cleanVer -split '\.').Count -eq 3) { "$cleanVer.0" } else { $cleanVer }
    $content = Get-Content $appInfoPath -Raw -Encoding UTF8
    $content = $content -replace 'public const string Version = "[^"]+";', ('public const string Version = "' + $cleanVer + '";')
    $content = $content -replace 'AssemblyVersion\("[^"]+"\)', ('AssemblyVersion("' + $asmVer + '")')
    $content = $content -replace 'AssemblyFileVersion\("[^"]+"\)', ('AssemblyFileVersion("' + $asmVer + '")')
    Set-Content -Path $appInfoPath -Value $content -Encoding UTF8 -NoNewline
    Write-Host "Versao configurada para $cleanVer (Assembly $asmVer)"
}

$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $fw "WPF"
$csc = Join-Path $fw "csc.exe"

if (-not (Test-Path $csc)) {
    throw "Compilador .NET nativo do Windows nao encontrado em: $csc"
}

$sources = Get-ChildItem -Path $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/utf8output",
    "/out:$outputExe",
    "/win32icon:$iconPath",
    "/reference:$fw\System.dll",
    "/reference:$fw\System.Core.dll",
    "/reference:$fw\System.Drawing.dll",
    "/reference:$fw\System.Windows.Forms.dll",
    "/reference:$fw\System.Net.Http.dll",
    "/reference:$fw\System.Web.Extensions.dll",
    "/reference:$fw\System.Xaml.dll",
    "/reference:$wpf\WindowsBase.dll",
    "/reference:$wpf\PresentationCore.dll",
    "/reference:$wpf\PresentationFramework.dll"
) + $sources

Write-Host "Compilando Tekla.exe..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilacao do Tekla.exe (exit code $LASTEXITCODE)"
}

$info = Get-Item $outputExe
Write-Host ("Build concluido: {0} ({1:N1} KB)" -f $info.FullName, ($info.Length / 1024))
