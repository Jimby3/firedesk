# Create or replace the FireDesk shortcut in the current user's Startup folder.
# Run on the PC. No elevation needed.
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:USERPROFILE 'firedesk-run'
$exe = Join-Path $dir 'FireDesk.Companion.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe. Publish the companion first." }
$lnk = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Startup\FireDesk.lnk'
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $dir
$s.Save()
Write-Output "Shortcut: $lnk"
Write-Output "Target: $exe"
