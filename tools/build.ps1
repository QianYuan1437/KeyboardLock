param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $fw = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $out = 'build/KeyboardLock'
    New-Item -ItemType Directory -Force $out | Out-Null
    $finder = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    $vs = & $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (!$vs) { throw 'Install Visual Studio C++ Build Tools for x64 first.' }
    & ./tools/native.cmd $vs
    if ($LASTEXITCODE) { throw 'User-mode library build failed' }
    Copy-Item README.md,LICENSE,THIRD_PARTY.md,licenses/GPL-3.0.txt,licenses/Interception-LGPL.txt $out -Force
    Compress-Archive vendor/interception/*.c,vendor/interception/*.h,tools/native.cmd "$out/Interception-source.zip" -Force
    $refs = @('WindowsBase','PresentationFramework','PresentationCore') | ForEach-Object { "/r:$fw/WPF/$_.dll" }
    $flags = @('/nologo','/warnaserror+','/codepage:65001','/optimize+','/platform:x64','/r:System.Xaml.dll','/resource:src/Window.xaml,Window.xaml') + $refs
    $sources = @(Get-ChildItem src/*.cs | ForEach-Object FullName)
    & "$fw/csc.exe" @flags /target:winexe /win32icon:src/app.ico "/out:$out/KeyboardLock.exe" @sources
    if ($LASTEXITCODE) { throw 'Application build failed' }
    if ($Test) {
        & "$fw/csc.exe" @flags /main:Checks /out:build/Checks.exe @sources (Resolve-Path tests/Checks.cs).Path
        if ($LASTEXITCODE) { throw 'Test build failed' }
        Copy-Item "$out/KeyboardLock.Filter.dll" build/KeyboardLock.Filter.dll -Force
        & ./build/Checks.exe
        if ($LASTEXITCODE) { throw 'Test failed' }
    }
    $files = @('KeyboardLock.exe','KeyboardLock.Filter.dll','README.md','LICENSE','THIRD_PARTY.md','GPL-3.0.txt','Interception-LGPL.txt','Interception-source.zip')
    Compress-Archive ($files | ForEach-Object { Join-Path $out $_ }) build/KeyboardLock-windows-x64.zip -Force
} finally { Pop-Location }
