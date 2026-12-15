# Gamepad Kumanda: gizlenen kumandayi yeniden baslatan yonetici gorevini kurar (yonetici olarak calistirilmali).
# Gizleme yalniz yeni acilan baglantilara etkili; Steam/Stremio gibi onceden acik programlar kumandayi ancak yeniden
# baslatilinca birakir. Gorev betigi yalniz yoneticinin yazabildigi Program Files altina kopyalanir.
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:ProgramFiles 'GamepadKumanda'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$worker = Join-Path $dir 'kumanda-yenile.ps1'
@'
# HidHide listesindeki (gizli) takili kumandalari yeniden baslatir.
$cli = Join-Path $env:ProgramFiles 'Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe'
if (-not (Test-Path $cli)) { exit 1 }
$list = $null | & $cli --dev-list
foreach ($line in $list) {
    if ($line -notmatch '^--dev-hide "(.+)"$') { continue }
    $id = $Matches[1]
    if ($id -notmatch '^USB\\VID_[0-9A-Fa-f]{4}&PID_[0-9A-Fa-f]{4}&MI_[0-9A-Fa-f]{2}\\[0-9A-Za-z&]+$') { continue }
    if (-not (Get-PnpDevice -InstanceId $id -PresentOnly -ErrorAction SilentlyContinue)) { continue }
    & pnputil.exe /restart-device "$id" | Out-Null
}
'@ | Set-Content -Path $worker -Encoding UTF8
$a = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument ('-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + $worker + '"')
$s = New-ScheduledTaskSettingsSet -ExecutionTimeLimit (New-TimeSpan -Minutes 2) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew
$p = New-ScheduledTaskPrincipal -UserId $env:USERNAME -RunLevel Highest -LogonType Interactive
Register-ScheduledTask -TaskName 'GamepadKumanda Kumanda Yenile' -Action $a -Settings $s -Principal $p -Force | Out-Null
Write-Host 'Gorev kuruldu.'
Start-Sleep 2
