# Makes the installer for Windows in artifacts\installer. Example: build.ps1 -Version 0.1.0
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$project = Join-Path $root 'src\Brollo.Api'
$artifacts = Join-Path $root 'artifacts'
$app = Join-Path $artifacts 'app'
$output = Join-Path $artifacts 'installer'

# The LGPL build. The builds at the end of a month stay online for two years.
$ffmpegName = 'ffmpeg-n9.1-7-gb19b76de55-win64-lgpl-9.1'
$ffmpegUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/autobuild-2026-11-30-12-45/$ffmpegName.zip"
$ffmpegHash = 'b6542fbb6d391bab3c52f77210e2403b3804b90241c3099f8497d8f4ca772536'

# The Visual C++ runtime, from the package that Visual Studio installs. Without it, a new Windows can not load the models.
$runtimeUrl = 'https://download.visualstudio.microsoft.com/download/pr/3984a6ef-2ffc-4c07-962e-bf9e9b862819/24a1c8dba0376d9b008ac2ba430d13c06664fc6f163511fd7866485030e289af/Microsoft.VC.14.51.CRT.Redist.X64.base.vsix'
$runtimeHash = '24a1c8dba0376d9b008ac2ba430d13c06664fc6f163511fd7866485030e289af'

function Invoke-Tool([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Command $($Arguments[0]) failed."
    }
}

function Get-Download([string]$Url, [string]$Hash, [string]$Path) {
    if (-not (Test-Path $Path)) {
        Invoke-WebRequest $Url -OutFile $Path -UseBasicParsing
    }

    if ((Get-FileHash $Path -Algorithm SHA256).Hash -ne $Hash) {
        Remove-Item $Path
        throw "The download of $(Split-Path $Path -Leaf) is damaged. Try again."
    }
}

function Copy-License([string]$Source, [string]$Name) {
    Copy-Item $Source (Join-Path $app "licenses\$Name")
}

function Get-PackageFolder([string]$Name) {
    $packages = (Get-Content (Join-Path $project 'obj\project.assets.json') -Raw | ConvertFrom-Json).libraries
    $package = $packages.PSObject.Properties | Where-Object Name -like "$Name/*" | Select-Object -First 1
    if (-not $package) {
        throw "The package $Name is missing."
    }

    $packageRoot = (dotnet nuget locals global-packages --list) -replace '^global-packages: ', ''
    return Join-Path $packageRoot $package.Value.path
}

Remove-Item $app -Recurse -Force -ErrorAction SilentlyContinue
Invoke-Tool dotnet @(
    'publish', $project, '--configuration', 'Release', '--runtime', 'win-x64', '--self-contained',
    '--output', $app, '-p:IsDesktopApp=true', "-p:Version=$Version", '-p:DebugType=none')
Copy-Item (Join-Path $PSScriptRoot 'appsettings.Production.json') $app

# Whisper.net also copies the files for other systems.
Get-ChildItem (Join-Path $app 'runtimes'), (Join-Path $app 'runtimes\vulkan') -Directory |
    Where-Object Name -NotIn 'win-x64', 'vulkan' | Remove-Item -Recurse -Force

# Publishing leaves this file out, and the version in an older Windows can be too old for the GPU.
$directMl = Get-PackageFolder 'Microsoft.AI.DirectML'
Copy-Item (Join-Path $directMl 'bin\x64-win\DirectML.dll') $app

$cache = New-Item (Join-Path $artifacts 'cache') -ItemType Directory -Force
$ffmpegZip = Join-Path $cache "$ffmpegName.zip"
Get-Download $ffmpegUrl $ffmpegHash $ffmpegZip
$ffmpeg = Join-Path $cache $ffmpegName
if (-not (Test-Path $ffmpeg)) {
    Expand-Archive $ffmpegZip $cache
}

New-Item (Join-Path $app 'ffmpeg') -ItemType Directory | Out-Null
Copy-Item (Join-Path $ffmpeg 'bin\ffmpeg.exe') (Join-Path $app 'ffmpeg')

$runtimeZip = Join-Path $cache 'visual-c-runtime-14.51.zip'
Get-Download $runtimeUrl $runtimeHash $runtimeZip
$runtime = Join-Path $cache 'visual-c-runtime-14.51'
if (-not (Test-Path $runtime)) {
    Expand-Archive $runtimeZip $runtime
}

$redist = Join-Path $runtime 'Contents\VC\Redist\MSVC\14.51.36231\x64'
foreach ($name in 'msvcp140', 'msvcp140_1', 'vcruntime140', 'vcruntime140_1') {
    Copy-Item (Join-Path $redist "Microsoft.VC145.CRT\$name.dll") $app
}

Copy-Item (Join-Path $redist 'Microsoft.VC145.OpenMP\vcomp140.dll') $app

New-Item (Join-Path $app 'licenses') -ItemType Directory | Out-Null
Copy-Item (Join-Path $root 'LICENSE'), (Join-Path $root 'THIRD-PARTY-NOTICES.md') $app
Copy-Item (Join-Path $root 'licenses\*') (Join-Path $app 'licenses')
Copy-License (Join-Path $app 'wwwroot\3rdpartylicenses.txt') 'web-page.txt'
Copy-License (Join-Path $ffmpeg 'LICENSE.txt') 'FFmpeg.txt'
Set-Content (Join-Path $app 'licenses\FFmpeg source.txt') @"
ffmpeg.exe is $ffmpegName, unchanged from $ffmpegUrl
The source code is at https://github.com/FFmpeg/FFmpeg/tree/b19b76de55
The build scripts are at https://github.com/BtbN/FFmpeg-Builds/tree/autobuild-2026-11-30-12-45
"@
Copy-License (Join-Path (Get-PackageFolder 'Magick.NET-Q8-AnyCPU') 'Notice.txt') 'Magick.NET.txt'
Copy-License (Join-Path (Get-PackageFolder 'Whisper.net') 'LICENSE') 'Whisper.net.txt'
$onnx = Get-PackageFolder 'Microsoft.ML.OnnxRuntime.DirectML'
Copy-License (Join-Path $onnx 'LICENSE') 'ONNX Runtime.txt'
Copy-License (Join-Path $onnx 'ThirdPartyNotices.txt') 'ONNX Runtime notices.txt'
Copy-License (Join-Path $directMl 'LICENSE.txt') 'DirectML.txt'
Copy-License (Join-Path $directMl 'ThirdPartyNotices.txt') 'DirectML notices.txt'
$tokenizers = Get-PackageFolder 'Microsoft.ML.Tokenizers'
Copy-License (Join-Path $tokenizers 'LICENSE') 'Microsoft.ML.Tokenizers.txt'
Copy-License (Join-Path $tokenizers 'THIRD-PARTY-NOTICES.TXT') 'Microsoft.ML.Tokenizers notices.txt'
$dotnet = Split-Path (Get-Command dotnet).Source
Copy-License (Join-Path $dotnet 'LICENSE.txt') '.NET.txt'
Copy-License (Join-Path $dotnet 'ThirdPartyNotices.txt') '.NET notices.txt'

# "Brollo" is the folder with the indexes and names. The installer removes its own folder, so it needs another name.
Push-Location $root
try {
    Invoke-Tool dotnet @('tool', 'restore')
    Invoke-Tool dotnet @(
        'vpk', 'pack', '--packId', 'BrolloApp', '--packTitle', 'Brollo', '--packAuthors', 'Brollo',
        '--packVersion', $Version, '--packDir', $app, '--runtime', 'win-x64', '--mainExe', 'Brollo.Api.exe',
        '--icon', (Join-Path $PSScriptRoot 'brollo.ico'),
        '--outputDir', $output, '--noPortable')

    # The website uses the name with the version. The other name gives a link that always has the latest version.
    $setup = Join-Path $output 'Brollo-Setup.exe'
    Move-Item (Join-Path $output 'BrolloApp-win-Setup.exe') $setup -Force
    Copy-Item $setup (Join-Path $output "Brollo-Setup-$Version.exe")
}
finally {
    Pop-Location
}
