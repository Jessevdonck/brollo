param([string]$Folder = [Environment]::GetFolderPath('Desktop'))

$ErrorActionPreference = 'Stop'
$path = Join-Path $Folder 'Brollo.lnk'
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
$shortcut.TargetPath = Join-Path $PSHOME 'powershell.exe'
$shortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot 'start.ps1')`""
$shortcut.WorkingDirectory = $PSScriptRoot
$shortcut.IconLocation = (Resolve-Path (Join-Path $PSScriptRoot '..\installer\brollo.ico')).Path
$shortcut.WindowStyle = 1
$shortcut.Save()
Write-Host "Created $path"
