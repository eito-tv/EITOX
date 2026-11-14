param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$Data,
    [string]$Label = 'run',
    [int]$IdleSeconds = 8,
    [int]$SettleSeconds = 2
)
# Measures: time to main window, time until the library scan is logged, memory after idle. Closes the app afterwards.
$ErrorActionPreference = 'Stop'
$env:MODLOADER_DATA = $Data
New-Item -ItemType Directory -Force -Path $Data | Out-Null
$logDir = Join-Path $Data 'logs'
function CountScans {
    if (-not (Test-Path $logDir)) { return 0 }
    $n = 0
    Get-ChildItem $logDir -Filter *.jsonl -ErrorAction SilentlyContinue | ForEach-Object {
        $n += @(Select-String -Path $_.FullName -Pattern 'Biblioteca escaneada' -SimpleMatch -ErrorAction SilentlyContinue).Count
    }
    return $n
}
$before = CountScans
$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $Exe -PassThru
$tWindow = -1
while ($sw.Elapsed.TotalSeconds -lt 60) {
    $p.Refresh()
    if ($p.HasExited) { break }
    if ($p.MainWindowHandle -ne 0) { $tWindow = $sw.Elapsed.TotalSeconds; break }
    Start-Sleep -Milliseconds 25
}
$tLibrary = -1
while ($sw.Elapsed.TotalSeconds -lt 180) {
    if ((CountScans) -gt $before) { $tLibrary = $sw.Elapsed.TotalSeconds; break }
    Start-Sleep -Milliseconds 100
}
Start-Sleep -Seconds $SettleSeconds
$p.Refresh()
$cpuReady = $p.TotalProcessorTime.TotalSeconds
Start-Sleep -Seconds $IdleSeconds
$p.Refresh()
$ws = [math]::Round($p.WorkingSet64 / 1MB)
$priv = [math]::Round($p.PrivateMemorySize64 / 1MB)
$cpu = [math]::Round($p.TotalProcessorTime.TotalSeconds, 2)
$idle = [math]::Round($cpu - $cpuReady, 2)
$threads = $p.Threads.Count
$top = ($p.Threads | Sort-Object { $_.TotalProcessorTime.TotalMilliseconds } -Descending | Select-Object -First 4 | ForEach-Object { "{0}:{1:N1}s" -f $_.Id, $_.TotalProcessorTime.TotalSeconds }) -join ' '
if ($p.HasExited) { "ALERTA: el proceso terminó solo (código $($p.ExitCode))" }
else { $p.CloseMainWindow() | Out-Null; if (-not $p.WaitForExit(8000)) { $p.Kill() } }
"  hilos con más CPU: $top"
$tExit = [math]::Round($sw.Elapsed.TotalSeconds, 2)
"{0}: ventana={1:N2}s biblioteca={2:N2}s workingset={3}MB privada={4}MB cpu={5}s (en reposo {8}s de {9}s) hilos={6} total={7}s" -f $Label, $tWindow, $tLibrary, $ws, $priv, $cpu, $threads, $tExit, $idle, $IdleSeconds
