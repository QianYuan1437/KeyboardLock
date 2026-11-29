# Download the pinned upstream installer for the disposable VM tests.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force build | Out-Null
    $archive = 'build/Interception.zip'
    if (!(Test-Path $archive)) {
        Invoke-WebRequest 'https://github.com/oblitum/Interception/releases/download/v1.0.1/Interception.zip' -OutFile $archive -UseBasicParsing
    }
    if ((Get-FileHash $archive).Hash -ne 'AD038963D6413055765128B0B931F6E765147C9916DBA79E65D872B261F9AF10') {
        throw 'Unexpected upstream archive hash'
    }
    Expand-Archive $archive -DestinationPath build/vendor -Force
} finally { Pop-Location }
