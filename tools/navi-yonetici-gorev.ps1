# Navi yonetici modu (yonetici olarak calisir; degilse kendini UAC ile yeniden baslatir).
# Windows, yonetici olarak acilan programlara normal programin taklit fare/tusunu iletmez. Bu betik kurulu Navi'yi
# yalniz yoneticinin yazabildigi Program Files\Navi'ye kopyalar ve onu yonetici olarak baslatan "Navi Yonetici"
# gorevini kurar. Kurulu (normal) Navi acilinca bu gorevi calistirip kendisi kapanir.
#   -Kaynak <klasor>  kopyalanacak kurulum klasoru (varsayilan %LOCALAPPDATA%\Programs\Navi)
#   -Kaldir           gorevi siler, Navi kapaninca Program Files\Navi'yi siler
#   -Guncelle         yalniz gorev kuruluysa kopyayi yeniler (kur.cmd)
param([string]$Kaynak, [switch]$Kaldir, [switch]$Guncelle, [string]$Kullanici)
$ErrorActionPreference = 'Stop'
$name = 'Navi Yonetici'
$dir = Join-Path $env:ProgramFiles 'Navi'
$exe = Join-Path $dir 'Navi.exe'

if ($Guncelle -and -not (Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue)) { exit 0 }
if (-not $Kaynak) { $Kaynak = Join-Path $env:LOCALAPPDATA 'Programs\Navi' }
if (-not $Kullanici) { $Kullanici = "$env:USERDOMAIN\$env:USERNAME" }

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$PSCommandPath`"", '-Kaynak', "`"$Kaynak`"", '-Kullanici', "`"$Kullanici`"")
    if ($Kaldir) { $a += '-Kaldir' }
    $p = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList $a
    exit $p.ExitCode
}

function Get-Kopya { Get-Process -Name Navi -ErrorAction SilentlyContinue | Where-Object { $_.Path -and ($_.Path -ieq $exe) } }

if ($Kaldir) {
    Unregister-ScheduledTask -TaskName $name -Confirm:$false -ErrorAction SilentlyContinue
    # Yonetici kopyasi kendisi kapanir; 20 sn icinde kapanmazsa durdurulur
    for ($i = 0; $i -lt 40 -and (Get-Kopya); $i++) { Start-Sleep -Milliseconds 500 }
    Get-Kopya | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue
    exit 0
}

$src = Join-Path $Kaynak 'Navi.exe'
if (-not (Test-Path -LiteralPath $src)) { Write-Error "Kurulu Navi bulunamadi: $src"; exit 1 }
Get-Kopya | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500
if (Test-Path -LiteralPath $dir) { Remove-Item -Path (Join-Path $dir '*') -Recurse -Force }
New-Item -ItemType Directory -Force -Path $dir | Out-Null
Copy-Item -Path (Join-Path $Kaynak '*') -Destination $dir -Recurse -Force

$a = New-ScheduledTaskAction -Execute $exe -Argument '--tray' -WorkingDirectory $dir
# Sure siniri yok, normal oncelik (gorevlerin varsayilani dusuk oncelik: fare takilmasin)
$s = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -Priority 4 -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew
$p = New-ScheduledTaskPrincipal -UserId $Kullanici -RunLevel Highest -LogonType Interactive
Register-ScheduledTask -TaskName $name -Action $a -Settings $s -Principal $p -Force | Out-Null
exit 0
