# Makes artifacts\extension\Brollo.mcpb, which connects an AI assistant to Brollo.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$output = Join-Path $root 'artifacts\extension'
$zip = Join-Path $output 'Brollo.zip'

New-Item $output -ItemType Directory -Force | Out-Null
$files = 'manifest.json', 'server.js', 'tools.json', 'icon.png' | ForEach-Object { Join-Path $PSScriptRoot $_ }
Compress-Archive ($files + (Join-Path $root 'LICENSE')) $zip -Force
Move-Item $zip (Join-Path $output 'Brollo.mcpb') -Force
