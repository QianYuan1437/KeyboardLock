param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $fw = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $out = 'build/KeyboardLock'
    New-Item -ItemType Directory -Force $out | Out-Null
    $archive = 'build/Interception.zip'
    if (!(Test-Path $archive)) {
        Invoke-WebRequest 'https://github.com/oblitum/Interception/releases/download/v1.0.1/Interception.zip' -OutFile $archive -UseBasicParsing
    }
    if ((Get-FileHash $archive).Hash -ne 'AD038963D6413055765128B0B931F6E765147C9916DBA79E65D872B261F9AF10') {
        throw 'Unexpected upstream archive hash'
    }
    Expand-Archive $archive -DestinationPath build/vendor -Force
    $vendor = 'build/vendor/Interception'
    Copy-Item "$vendor/library/x64/interception.dll" $out -Force
    Copy-Item "$vendor/licenses/non-commercial-usage/LGPL 3.0.txt" "$out/Interception-LGPL.txt" -Force
    Copy-Item LICENSE,THIRD_PARTY.md,licenses/GPL-3.0.txt $out -Force
    $refs = @('WindowsBase','PresentationFramework','PresentationCore') | ForEach-Object { "/r:$fw/WPF/$_.dll" }
    $flags = @('/nologo','/warnaserror+','/codepage:65001','/optimize+','/platform:x64','/r:System.Xaml.dll','/resource:src/Window.xaml,Window.xaml') + $refs
    $sources = @(Get-ChildItem src/*.cs | ForEach-Object FullName)
    & "$fw/csc.exe" @flags /target:winexe /win32icon:src/app.ico "/out:$out/KeyboardLock.exe" @sources
    if ($LASTEXITCODE) { throw 'Application build failed' }
    if ($Test) {
        & "$fw/csc.exe" @flags /main:Checks /out:build/Checks.exe @sources (Resolve-Path tests/Checks.cs).Path
        if ($LASTEXITCODE) { throw 'Test build failed' }
        Copy-Item "$out/interception.dll" build/interception.dll -Force
        & ./build/Checks.exe
        if ($LASTEXITCODE) { throw 'Test failed' }
    }
    Compress-Archive "$out/*" build/KeyboardLock-windows-x64.zip -Force
} finally { Pop-Location }
