param([string]$NsisPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sandboxRoot = Join-Path $root 'build\installer-test'
$installPath = Join-Path $sandboxRoot 'installed'
New-Item -ItemType Directory -Force -Path $sandboxRoot | Out-Null
$env:TEMP = Join-Path $sandboxRoot 'temp'
New-Item -ItemType Directory -Force -Path $env:TEMP | Out-Null
$env:TMP = $env:TEMP
$setup = Join-Path $sandboxRoot 'setup-test.exe'
$regKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\OraNotesInstallerTest'
$registryPath = "HKCU:\$regKey"
$linkName = 'OraNotesInstallerTest'
if (Test-Path $registryPath) { throw 'Previous test registry entry exists; review before rerunning.' }
& $NsisPath /INPUTCHARSET UTF8 /V2 "/DAPP_REGKEY=$regKey" "/DLINK_NAME=$linkName" '/DAPP_MUTEX=Local\OraNotes.InstallerTest' "/DSETUP_OUTPUT=$setup" "$root\installer\installer.nsi"
if ($LASTEXITCODE -ne 0) { throw 'Test installer compilation failed' }
function Run-Package([string]$file, [string]$arguments) {
    $info = [Diagnostics.ProcessStartInfo]::new($file, $arguments)
    $info.UseShellExecute = $false
    $info.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $p = [Diagnostics.Process]::Start($info)
    if (-not $p.WaitForExit(20000)) { throw "Package timed out: $file, PID $($p.Id)" }
    return $p.ExitCode
}
function Run-Setup {
    return (Run-Package $setup "/S /D=$installPath")
}
function Assert-Check($condition, $name) {
    if (-not $condition) { throw "FAILED: $name" }
    Write-Output "PASS $name"
}
$mutex = [Threading.Mutex]::new($false, 'Local\OraNotes.InstallerTest')
try { Assert-Check ((Run-Setup) -eq 2) 'running application blocks silent install' }
finally { $mutex.Dispose() }
Assert-Check ((Run-Setup) -eq 0) 'fresh install succeeds'
$exe = Join-Path $installPath 'OraNotes.exe'
$expected = (Get-FileHash "$root\dist\OraNotes.exe").Hash
Assert-Check ((Get-FileHash $exe).Hash -eq $expected) 'installed executable matches release'
$uninstallCommand = (Get-ItemProperty $registryPath).UninstallString
Assert-Check ($uninstallCommand -eq ('"' + $installPath + '\uninstall.exe"')) 'uninstall command correctly quoted'
$sentinel = Join-Path $installPath 'user-kept.txt'
Set-Content -LiteralPath $sentinel -Value 'User-owned file: must survive upgrade and uninstall.'
$lock = [IO.File]::Open($exe, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
try { Assert-Check ((Run-Setup) -eq 2) 'locked executable blocks replacement' }
finally { $lock.Dispose() }
Assert-Check ((Get-FileHash $exe).Hash -eq $expected) 'blocked upgrade preserves executable'
Set-ItemProperty -Path $registryPath -Name DesktopShortcut -Value 0
Assert-Check ((Run-Setup) -eq 0) 'in-place upgrade succeeds'
Assert-Check (Test-Path $sentinel) 'upgrade preserves unrelated files'
Assert-Check (-not (Test-Path (Join-Path ([Environment]::GetFolderPath('Desktop')) "$linkName.lnk"))) 'desktop preference retained across upgrade'
Assert-Check (-not (Test-Path (Join-Path $installPath '.oranotes-old.exe'))) 'successful commit cleans backup'
$uninstaller = Join-Path $sandboxRoot 'uninstall-test.exe'
Copy-Item -LiteralPath (Join-Path $installPath 'uninstall.exe') -Destination $uninstaller -Force
$exitCode = Run-Package $uninstaller "/S _?=$installPath"
Assert-Check ($exitCode -eq 0) 'uninstall succeeds'
Assert-Check (-not (Test-Path $exe)) 'uninstall removes application'
Assert-Check (-not (Test-Path $registryPath)) 'uninstall removes test registration'
Assert-Check (Test-Path $sentinel) 'uninstall preserves unrelated files'
Write-Output 'Installer regression checks passed (isolated registry and shortcuts).'
