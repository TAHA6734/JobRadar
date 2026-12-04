# Starts Worker, API and web dashboard in separate PowerShell windows. Never prints secret values.
Set-Location $PSScriptRoot

# 1. SQL Server reachability (connection string is not a secret; exception text is not printed)
$cs = (Get-Content 'src/JobRadar.Worker/appsettings.json' -Raw | ConvertFrom-Json).ConnectionStrings.JobRadarDb
try {
    $c = New-Object System.Data.SqlClient.SqlConnection(($cs + ';Connect Timeout=5'))
    $c.Open(); $c.Close()
} catch {
    Write-Host "SQL Server'a baglanilamadi (.\SQLEXPRESS02, veritabani JobRadarDb)." -ForegroundColor Red
    Write-Host "'SQL Server (SQLEXPRESS02)' servisinin calistigindan ve veritabaninin olustugundan emin olun, sonra tekrar deneyin." -ForegroundColor Red
    exit 1
}
Write-Host 'SQL Server baglantisi tamam.' -ForegroundColor Green

# 2. Gmail token age: only the one needed secret is kept; nothing from user-secrets is echoed
$tokenDir = $null
foreach ($line in (dotnet user-secrets list --project src/JobRadar.Worker 2>$null)) {
    if ($line -like 'Gmail:TokenDirectory =*') { $tokenDir = $line.Substring($line.IndexOf('=') + 1).Trim() }
}
$warn = "gmail-login gerekebilir: dotnet run --project src/JobRadar.Worker -- gmail-login"
if (-not $tokenDir -or -not (Test-Path -LiteralPath $tokenDir)) {
    Write-Host "UYARI: Gmail token klasoru bulunamadi; $warn" -ForegroundColor Yellow
} else {
    $f = Get-ChildItem -LiteralPath $tokenDir -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $f) { Write-Host "UYARI: Gmail token dosyasi yok; $warn" -ForegroundColor Yellow }
    else {
        $days = [int]((Get-Date) - $f.LastWriteTime).TotalDays
        if ($days -gt 6) { Write-Host "UYARI: Gmail token'i $days gunluk (test modunda 7 gunde dolar); $warn" -ForegroundColor Yellow }
        else { Write-Host "Gmail token yasi: $days gun." -ForegroundColor Green }
    }
}
$tokenDir = $null

# 3. Start the three processes in their own windows
function Start-Window($title, $command) {
    $p = Start-Process powershell -PassThru -WorkingDirectory $PSScriptRoot -ArgumentList '-NoExit', '-Command', "`$Host.UI.RawUI.WindowTitle='$title'; $command"
    $p.Id
}
$ids = @(
    (Start-Window 'JobRadar Worker' 'dotnet run --project src/JobRadar.Worker'),
    (Start-Window 'JobRadar API' 'dotnet run --project src/JobRadar.API'),
    (Start-Window 'JobRadar Web' 'Set-Location jobradar-web; npm run dev')
)
$ids | Set-Content -Path (Join-Path $PSScriptRoot '.jobradar-pids')
# 4. Wait (max 60 s) until the API answers; any HTTP response counts, only "no answer" keeps waiting
Write-Host 'API derleniyor, bekleniyor (en fazla 60 sn)...'
$ready = $false
for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
    try { Invoke-WebRequest -Uri 'http://localhost:5138/api/stats' -UseBasicParsing -TimeoutSec 2 | Out-Null; $ready = $true }
    catch { if ($_.Exception.Response) { $ready = $true } else { Start-Sleep -Seconds 1 } }
}
if ($ready) { Write-Host 'Hazir: http://localhost:5173' -ForegroundColor Green }
else { Write-Host "UYARI: API 60 sn icinde yanit vermedi; 'JobRadar API' penceresindeki hatalara bakin." -ForegroundColor Yellow }
Write-Host 'API: http://localhost:5138   Kapatmak icin: .\stop.ps1' -ForegroundColor Cyan
