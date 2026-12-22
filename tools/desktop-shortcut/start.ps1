param([string]$Url = 'http://localhost:5210')

$ErrorActionPreference = 'Stop'
$Host.UI.RawUI.WindowTitle = 'Brollo'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..\..\src\Brollo.Api')).Path

function Test-Brollo {
    try {
        $library = Invoke-RestMethod "$Url/api/library" -TimeoutSec 5
        return $null -ne $library.knownFolders
    }
    catch {
        return $false
    }
}

if (Test-Brollo) {
    Start-Process $Url
    exit
}

try {
    if (-not (Test-Path (Join-Path $project 'wwwroot\index.html'))) {
        throw 'The search page is missing. The README explains how to build it.'
    }

    Write-Host 'Starting Brollo. The browser opens when it is ready.'

    # Release, so a debug build in Visual Studio does not get in the way.
    dotnet build $project --configuration Release --verbosity quiet
    if ($LASTEXITCODE -ne 0) {
        throw 'Brollo could not be built. The reason is above.'
    }

    # Brollo keeps running without this window, and has an icon next to the clock.
    Start-Process (Join-Path $project 'bin\Release\net10.0\Brollo.Api.exe') -WorkingDirectory $project `
        -WindowStyle Hidden -ArgumentList '--Urls', $Url, '--Library:IsDesktopApp', 'true'
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    Read-Host 'Press Enter to close this window'
}
