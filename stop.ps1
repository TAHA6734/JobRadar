# Stops the windows (and their dotnet/node children) started by start.ps1. Touches nothing else.
$pidFile = Join-Path $PSScriptRoot '.jobradar-pids'
if (-not (Test-Path $pidFile)) { Write-Host 'Calisan JobRadar sureci kaydi yok (.jobradar-pids bulunamadi).'; exit 0 }
foreach ($id in (Get-Content $pidFile)) {
    if ($id -match '^\d+$') { taskkill /PID $id /T /F 2>$null | Out-Null }
}
Remove-Item $pidFile
Write-Host 'JobRadar surecleri kapatildi.'
