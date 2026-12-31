param([string]$NsisPath, [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root
if (-not $SkipBuild) { & "$root\build.ps1" }
if (-not $NsisPath) {
    $localCompiler = Join-Path $root 'build\toolchain\nsis-3.13\Bin\makensis.exe'
    if (Test-Path -LiteralPath $localCompiler) { $NsisPath = $localCompiler }
    else { $NsisPath = (Get-Command makensis.exe -ErrorAction SilentlyContinue).Source }
}
if (-not $NsisPath -or -not (Test-Path -LiteralPath $NsisPath)) { throw '请安装 NSIS，或使用 -NsisPath 指定 makensis.exe。https://nsis.sourceforge.io/Download/' }
$compilerVersion = & $NsisPath /VERSION
Write-Output "NSIS compiler: $compilerVersion"
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo("$root\dist\OraNotes.exe").FileVersion
$shortVersion = ([version]$version).ToString(3)
@("!define APP_VERSION `"$shortVersion`"", "!define APP_FILEVERSION `"$version`"") | Set-Content -LiteralPath "$root\installer\version.nsh" -Encoding utf8
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /r:System.Drawing.dll /out:"$root\build\InstallerArt.exe" "$root\tools\InstallerArt.cs" "$root\src\BrandMark.cs"
if ($LASTEXITCODE -ne 0) { throw 'Installer artwork compilation failed' }
& "$root\build\InstallerArt.exe" "$root\assets\brand\installer-welcome.bmp" "$root\assets\brand\installer-header.bmp"
if ($LASTEXITCODE -ne 0) { throw 'Installer artwork rendering failed' }
& $NsisPath /INPUTCHARSET UTF8 /V3 "$root\installer\installer.nsi"
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
$package = "$root\dist\oranotes-$shortVersion-setup.exe"
$hash = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path $package -Leaf)" | Set-Content -LiteralPath "$package.sha256" -Encoding ascii
Get-Item -LiteralPath $package | Select-Object FullName,Length,LastWriteTime
