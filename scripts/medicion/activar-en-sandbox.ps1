param(
    [Parameter(Mandatory = $true)][string]$Cli,
    [Parameter(Mandatory = $true)][string]$Sandbox,
    [Parameter(Mandatory = $true)][string]$Data,
    [string]$RealGame = 'C:\Program Files (x86)\Steam\steamapps\common\Left 4 Dead 2',
    [switch]$Rebuild
)
# Builds a sandbox copy of the game (text files copied, VPKs hard-linked) and times the CLI Versus activation.
# Never touches the real installation: everything happens under $Sandbox and $Data.
$ErrorActionPreference = 'Stop'
if ($Sandbox -like '*steamapps\common*') { throw 'El sandbox no puede estar dentro de steamapps\common.' }

function LinkOrCopy([string]$src, [string]$dst) {
    if (Test-Path $dst) { return }
    try { New-Item -ItemType HardLink -Path $dst -Target $src -ErrorAction Stop | Out-Null }
    catch { Copy-Item $src $dst }
}

if ($Rebuild -and (Test-Path $Sandbox)) { Remove-Item $Sandbox -Recurse -Force }
$gameDir = Join-Path $Sandbox 'left4dead2'
New-Item -ItemType Directory -Force -Path (Join-Path $gameDir 'addons\workshop'), (Join-Path $gameDir 'cfg') | Out-Null
Copy-Item (Join-Path $RealGame 'left4dead2\gameinfo.txt') (Join-Path $gameDir 'gameinfo.txt') -Force
Copy-Item (Join-Path $RealGame 'left4dead2\addonlist.txt') (Join-Path $gameDir 'addonlist.txt') -Force
# Stock paks (for the classifier's comparisons), base + update + DLC, hard-linked
foreach ($folder in 'left4dead2', 'update', 'left4dead2_dlc1', 'left4dead2_dlc2', 'left4dead2_dlc3') {
    $srcDir = Join-Path $RealGame $folder
    if (-not (Test-Path $srcDir)) { continue }
    $dstDir = Join-Path $Sandbox $folder
    New-Item -ItemType Directory -Force -Path $dstDir | Out-Null
    Get-ChildItem $srcDir -Filter 'pak01_*.vpk' -File | ForEach-Object { LinkOrCopy $_.FullName (Join-Path $dstDir $_.Name) }
}
$n = 0
foreach ($rel in 'left4dead2\addons', 'left4dead2\addons\workshop') {
    $srcDir = Join-Path $RealGame $rel
    $dstDir = Join-Path $Sandbox $rel
    Get-ChildItem $srcDir -File | Where-Object { $_.Extension -in '.vpk', '.jpg' } | ForEach-Object { LinkOrCopy $_.FullName (Join-Path $dstDir $_.Name); $n++ }
}
"sandbox listo: $n archivos enlazados en $Sandbox"

# The real game must stay untouched: fingerprint before and after.
$watch = @('left4dead2\gameinfo.txt', 'left4dead2\addonlist.txt', 'mods\pak01_dir.vpk') | ForEach-Object { Join-Path $RealGame $_ }
$before = $watch | Where-Object { Test-Path $_ } | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash + ' ' + (Get-Item $_).Length }

$env:L4D2_DIR = $Sandbox
$env:MODLOADER_DATA = $Data
New-Item -ItemType Directory -Force -Path $Data | Out-Null

function Timed([string]$label, [string[]]$cliArgs) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $out = & $Cli @cliArgs 2>&1
    $sw.Stop()
    $code = $LASTEXITCODE
    $summary = ($out | Where-Object { $_ -match 'Plan:|Cargados|Ruta de carga' }) -join ' | '
    "{0}: {1:N1}s (exit {2}) {3}" -f $label, $sw.Elapsed.TotalSeconds, $code, $summary
}

Timed 'escaneo-frio (library)' @('library') | ForEach-Object { $_ -replace '\(exit.*', '(solo lista)' }
Timed 'activar-compatibles' @('versus', '--activate-compatible')
$pak = Join-Path $Sandbox 'mods\pak01_dir.vpk'
if (Test-Path $pak) { "pak generado: {0:N0} bytes" -f (Get-Item $pak).Length }
Timed 'reactivar-mismo-set' @('versus', '--activate-compatible')
Timed 'desactivar' @('versus', '--deactivate')
Timed 'activar-de-nuevo' @('versus', '--activate-compatible')

$after = $watch | Where-Object { Test-Path $_ } | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash + ' ' + (Get-Item $_).Length }
if (Compare-Object $before $after) { 'ALERTA: el juego real cambio' } else { 'juego real intacto (SHA-256 igual antes y despues)' }
