# Akamsi portable install for Windows: copies this folder to %LOCALAPPDATA%\Programs\Akamsi and adds Start Menu shortcuts.
# Pasang Akamsi versi portable: menyalin folder ini ke %LOCALAPPDATA%\Programs\Akamsi dan membuat pintasan Start Menu.
# Run / Jalankan:  powershell -ExecutionPolicy Bypass -File install.ps1
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Akamsi'
Write-Host "Installing Akamsi to $dest ..."
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item -Path (Join-Path $src '*') -Destination $dest -Recurse -Force
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'Akamsi'
New-Item -ItemType Directory -Force $menu | Out-Null
$shell = New-Object -ComObject WScript.Shell
foreach ($app in @(@('Akamsi', 'Akamsi.exe'), @('Akamsi Studio', 'AkamsiStudio.exe'))) {
    $lnk = $shell.CreateShortcut((Join-Path $menu ($app[0] + '.lnk')))
    $lnk.TargetPath = Join-Path $dest $app[1]
    $lnk.WorkingDirectory = $dest
    $lnk.Save()
}
Write-Host "Done. Start Akamsi from the Start Menu. / Selesai. Buka Akamsi dari Start Menu."
