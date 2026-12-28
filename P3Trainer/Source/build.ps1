param(
    [string]$OutDir = (Join-Path $PSScriptRoot 'build'),
    [switch]$CheckPanel,
    [string]$PreviewDir,
    [switch]$Plugin,
    [string]$Zig = 'zig.exe'
)

$ErrorActionPreference = 'Stop'
$out = (New-Item -ItemType Directory -Path $OutDir -Force).FullName
$cc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$icon = Join-Path $out 'Fleet.ico'
$makeIcon = Join-Path $out 'Icon.exe'
& $cc /nologo /optimize+ /target:exe /r:System.Drawing.dll "/out:$makeIcon" "$PSScriptRoot\Icon.cs"
if ($LASTEXITCODE) { throw 'Icon build failed' }
& $makeIcon $icon
if ($LASTEXITCODE) { throw 'Icon generation failed' }

$panel = @('/nologo', '/optimize+', '/codepage:65001', '/warnaserror+',
           '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', "/win32icon:$icon",
           "$PSScriptRoot\ControlPanel.cs", "$PSScriptRoot\PanelText.cs")
& $cc /target:winexe "/out:$out\P3Trainer.exe" @panel
if ($LASTEXITCODE) { throw 'Panel build failed' }
if ($CheckPanel -or $PreviewDir) {
    & $cc /target:exe /main:PanelTests "/out:$out\PanelTests.exe" @panel "$PSScriptRoot\PanelTests.cs"
    if ($LASTEXITCODE) { throw 'Panel test build failed' }
    if ($PreviewDir) { & "$out\PanelTests.exe" $PreviewDir }
    else { & "$out\PanelTests.exe" }
    if ($LASTEXITCODE) { throw 'Panel tests failed' }
}

if ($Plugin) {
    $exe = (Get-Command $Zig).Source
    $inc = Join-Path (Split-Path -Parent $exe) 'lib\libc\include\any-windows-any'
    $flags = @('-target','x86-windows-gnu','-Os','-shared','-nostdlib','-ffreestanding','-isystem',$inc,
               '-fno-stack-protector','-fno-sanitize=all','-fno-strict-aliasing','-mno-sse','-mno-sse2',
               '-mno-mmx','-Wall','-Wextra','-Werror','-s')
    & $exe cc @flags "$PSScriptRoot\trainer.c" "$PSScriptRoot\bridge.S" -lkernel32 -o "$out\P3Trainer.dll"
    if ($LASTEXITCODE) { throw 'Plugin build failed' }
    Copy-Item -LiteralPath "$out\P3Trainer.dll" -Destination "$out\P3Trainer.asi" -Force
}
Write-Output "Build output: $out"
