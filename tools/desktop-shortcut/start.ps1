param([string]$Url = 'http://localhost:5210')

$ErrorActionPreference = 'Stop'
$Host.UI.RawUI.WindowTitle = 'Brollo (stops when you close the page)'
$project = Join-Path $PSScriptRoot '..\..\src\Brollo.Api'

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
    $app = Start-Process dotnet -NoNewWindow -PassThru -ArgumentList @(
        'run', '--project', "`"$project`"", '--configuration', 'Release', '--no-launch-profile', '--', '--Urls', $Url,
        '--Library:StopAfterPageCloses', '00:00:10')

    while (-not $app.HasExited -and -not (Test-Brollo)) {
        Start-Sleep -Milliseconds 500
    }

    if ($app.HasExited) {
        throw 'Brollo could not start. The reason is above.'
    }

    Start-Process $Url
    $app.WaitForExit()
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    Read-Host 'Press Enter to close this window'
}
