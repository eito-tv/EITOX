<#
.SYNOPSIS
Cronometra la activación del paquete Versus con los mods reales, contra un sandbox del juego.

.DESCRIPTION
Construye un sandbox (archivos de texto copiados; VPK y paks con enlaces duros) y mide la CLI.
Solo lee la instalación real: comprueba su SHA-256 antes y después.

Protecciones, todas antes de escribir nada:
- el sandbox y la carpeta de datos no pueden ser el juego real, contenerlo ni estar dentro de él;
- el sandbox no puede estar en steamapps\common;
- la carpeta de datos debe tener la marca que deja preparar.ps1 (y no ser los datos reales de EITOX);
- -Rebuild solo borra una carpeta con la marca que este guion deja al crear el sandbox.

Flujo: 1) este guion crea el sandbox y, si los datos no tienen marca, se detiene y dice qué hacer;
2) .\scripts\pruebas\preparar.ps1 -Juego <sandbox> en la misma ventana (fija EITOX_DATA);
3) este guion otra vez, que ya mide.

.EXAMPLE
.\scripts\medicion\activar-en-sandbox.ps1 -Cli .\build\bin\ModLoader.Cli\Release\net10.0\eitox-cli.exe -Sandbox D:\l4d2-sandbox
#>
param(
    [Parameter(Mandatory = $true)][string]$Cli,
    [Parameter(Mandatory = $true)][string]$Sandbox,
    # Carpeta de datos de prueba creada por preparar.ps1; por defecto la de EITOX_DATA de esta ventana.
    [string]$Data = $env:EITOX_DATA,
    [string]$RealGame = 'C:\Program Files (x86)\Steam\steamapps\common\Left 4 Dead 2',
    [switch]$Rebuild
)

. (Join-Path $PSScriptRoot '..\pruebas\comun.ps1')

# Marca propia del sandbox: sin ella, -Rebuild no borra nada.
$MarcaSandbox = '.eitox-sandbox-medicion'

$Sandbox = [IO.Path]::GetFullPath($Sandbox).TrimEnd('\')
$RealGame = [IO.Path]::GetFullPath($RealGame).TrimEnd('\')

function Test-Solapa([string]$Ruta, [string]$Juego) {
    # Igual, dentro o conteniendo: cualquiera de los tres pondría en juego la instalación real.
    (Test-Dentro $Ruta $Juego) -or (Test-Dentro $Juego $Ruta)
}

if (Test-Solapa $Sandbox $RealGame) {
    throw "El sandbox ('$Sandbox') coincide con el juego real ('$RealGame'), lo contiene o está dentro de él. No se toca nada."
}
if (($Sandbox + '\') -match '\\steamapps\\common\\') {
    throw "El sandbox ('$Sandbox') está dentro de steamapps\common: parece una instalación de Steam. No se toca nada."
}
if ($Data) {
    $Data = [IO.Path]::GetFullPath($Data).TrimEnd('\')
    if (Test-Solapa $Data $RealGame) { throw "La carpeta de datos ('$Data') coincide con el juego real, lo contiene o está dentro de él. No se toca nada." }
    foreach ($real in (Join-Path $env:LOCALAPPDATA 'EITOX'), (Join-Path $env:LOCALAPPDATA 'ModLoader')) {
        if ($Data -ieq [IO.Path]::GetFullPath($real).TrimEnd('\')) { throw "La carpeta de datos apunta a los datos reales de EITOX ('$real'). No se toca nada." }
    }
}

$existe = Test-Path -LiteralPath $Sandbox
$conMarca = Test-Path -LiteralPath (Join-Path $Sandbox $MarcaSandbox) -PathType Leaf
$vacia = -not $existe -or -not (Get-ChildItem -LiteralPath $Sandbox -Force | Select-Object -First 1)
if (-not $vacia -and -not $conMarca) {
    throw "'$Sandbox' ya existe, no está vacía y no la creó este guion (falta $MarcaSandbox). Elige otra carpeta: no se borra ni se escribe nada."
}
if ($Rebuild -and $existe) { Remove-Item -LiteralPath $Sandbox -Recurse -Force }

function LinkOrCopy([string]$src, [string]$dst) {
    if (Test-Path -LiteralPath $dst) { return }
    try { New-Item -ItemType HardLink -Path $dst -Target $src -ErrorAction Stop | Out-Null }
    catch { Copy-Item -LiteralPath $src $dst }
}

New-Item -ItemType Directory -Force -Path $Sandbox | Out-Null
[IO.File]::WriteAllText((Join-Path $Sandbox $MarcaSandbox), "Sandbox de medición creado por activar-en-sandbox.ps1 a partir de $RealGame`r`n")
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
$before = @($watch | Where-Object { Test-Path $_ } | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash + ' ' + (Get-Item $_).Length })

# Los datos deben ser de prueba (marca de preparar.ps1): sin ellos se para aquí, con el sandbox ya listo.
if (-not $Data -or -not (Test-Path -LiteralPath (Join-Path $Data $MarcaPruebas) -PathType Leaf)) {
    throw "Falta una carpeta de datos de prueba (con $MarcaPruebas, que crea preparar.ps1). El sandbox ya está listo: ejecuta en esta ventana .\scripts\pruebas\preparar.ps1 -Juego '$Sandbox' y vuelve a lanzar este guion."
}

# EITOX lee EITOX_DATA antes que MODLOADER_DATA: las dos con la misma carpeta, para que ninguna anterior gane.
$env:L4D2_DIR = $Sandbox
$env:EITOX_DATA = $Data
$env:MODLOADER_DATA = $Data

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

$after = @($watch | Where-Object { Test-Path $_ } | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash + ' ' + (Get-Item $_).Length })
if (Compare-Object $before $after) { 'ALERTA: el juego real cambió' } else { 'juego real intacto (SHA-256 igual antes y después)' }
