$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
$buildTemp = Join-Path $root 'build\temp'
New-Item -ItemType Directory -Force -Path $buildTemp | Out-Null
$env:TEMP = $buildTemp
$env:TMP = $buildTemp

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4.x) not found' }

New-Item -ItemType Directory -Force -Path "$root\build", "$root\dist", "$root\dist\licenses" | Out-Null
Copy-Item "$root\assets\licenses\*" "$root\dist\licenses\" -Force

# 1. 数据层与 LocalSend 协议单元测试
& $csc /nologo /target:exe /optimize+ /r:System.dll /r:System.Core.dll /r:System.Runtime.Serialization.dll `
    /out:"$root\build\TestCore.exe" "$root\src\Model.cs" "$root\src\LocalSend.cs" "$root\src\Update.cs" "$root\src\TestCore.cs"
if ($LASTEXITCODE -ne 0) { throw 'TestCore build failed' }
$testOutput = & "$root\build\TestCore.exe"
$testExit = $LASTEXITCODE
$testOutput | Select-Object -Last 1
if ($testExit -ne 0) { $testOutput | Select-Object -Last 40; throw 'Core tests failed' }

# 2. 从统一矢量源重建软件图标与品牌资产
& {
    & $csc /nologo /target:exe /optimize+ /r:System.dll /r:System.Drawing.dll /out:"$root\build\IconGen.exe" "$root\tools\IconGen.cs" "$root\tools\BrandAssets.cs" "$root\src\BrandMark.cs"
    if ($LASTEXITCODE -ne 0) { throw 'IconGen build failed' }
    & "$root\build\IconGen.exe" "$root\assets\oranotes.ico" "$root\assets\icon-preview.png"
    if ($LASTEXITCODE -ne 0) { throw 'IconGen run failed' }
}

# 3. 主程序（单 exe，内嵌图标与字体，无外部依赖）
$src = @('Model.cs', 'BrandMark.cs', 'Theme.cs', 'Native.cs', 'Controls.cs', 'LocalSend.cs', 'Update.cs', 'UpdateDialog.cs', 'EdgeBall.cs', 'Dialogs.cs', 'LocalSendDialogs.cs', 'WidgetForm.cs', 'Program.cs', 'AssemblyInfo.cs') |
    ForEach-Object { "$root\src\$_" }
& $csc /nologo /target:winexe /optimize+ /platform:anycpu `
    /win32manifest:"$root\src\app.manifest" `
    /win32icon:"$root\assets\oranotes.ico" `
    "/resource:$root\assets\oranotes.ico,oranotes.ico" `
    "/resource:$root\assets\InterDisplay-SemiBold.ttf,InterDisplay-SemiBold.ttf" `
    "/resource:$root\assets\JetBrainsMono.ttf,JetBrainsMono.ttf" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Runtime.Serialization.dll `
    /out:"$root\dist\OraNotes.exe" @src
if ($LASTEXITCODE -ne 0) { throw 'Main app build failed' }

Write-Output 'BUILD OK'
Get-Item "$root\dist\OraNotes.exe" | Select-Object Name, Length, LastWriteTime
