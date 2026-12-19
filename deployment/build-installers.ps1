# Windows convenience wrapper: runs deployment/build-installers.sh with Git Bash.
# Usage: powershell -ExecutionPolicy Bypass -File deployment\build-installers.ps1 [win-x64 linux-x64 osx-x64 osx-arm64]
$bash = @("$env:ProgramFiles\Git\bin\bash.exe", "${env:ProgramFiles(x86)}\Git\bin\bash.exe", (Get-Command bash.exe -ErrorAction SilentlyContinue).Source) |
    Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $bash) { Write-Error 'Git Bash not found. Install Git for Windows, or run build-installers.sh from WSL.'; exit 1 }
& $bash (Join-Path $PSScriptRoot 'build-installers.sh') @args
exit $LASTEXITCODE
