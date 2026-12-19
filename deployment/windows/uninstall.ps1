# Removes a portable Akamsi install (saves in %LOCALAPPDATA%\SyubadubinStudios\Akamsi are kept).
# Menghapus Akamsi portable (simpanan di %LOCALAPPDATA%\SyubadubinStudios\Akamsi tetap disimpan).
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Akamsi'
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'Akamsi'
if (Test-Path $menu) { Remove-Item -Recurse -Force $menu }
if (Test-Path $dest) { Remove-Item -Recurse -Force $dest }
Write-Host "Akamsi removed. / Akamsi sudah dihapus."
