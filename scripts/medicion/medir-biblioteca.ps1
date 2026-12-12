param(
    [Parameter(Mandatory = $true)][string]$Exe,
    # Folder with the libraries from generar-biblioteca.cs: game-100, game-500, game-1000...
    [Parameter(Mandatory = $true)][string]$Bibliotecas,
    [Parameter(Mandatory = $true)][string]$Salida,
    [int[]]$Tamanos = @(100, 500, 1000),
    [int]$Repeticiones = 3,
    [string]$Ventana = '1400x860'
)
# Proof of concept (DU19): the Library measured the same way on main (poc/medicion) and on the new skin.
# For each size: one warm-up run (fills the thumbnail cache), then $Repeticiones runs of «EITOX --perf»; the median of
# each measure goes to resumen.csv. Every run uses its own copy of the warmed-up data folder, so none depends on another.
# Close EITOX and other heavy programs first, and keep the same power plan between branches.
$ErrorActionPreference = 'Stop'
if (Get-Process EITOX -ErrorAction SilentlyContinue) { throw 'Cierra EITOX antes de medir: otra instancia cambia las cifras.' }
New-Item -ItemType Directory -Force -Path $Salida | Out-Null
$env:EITOX_SCREENSHOT_SIZE = $Ventana

function Invoke-Perf([string]$game, [string]$data, [string]$csv) {
    $env:L4D2_DIR = $game; $env:EITOX_DATA = $data; $env:MODLOADER_DATA = $data
    $p = Start-Process -FilePath $Exe -ArgumentList "--perf `"$csv`"" -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); throw "Sin respuesta en 5 min: $csv" }
    if (-not (Test-Path $csv)) { throw "La medida no escribió $csv (código $($p.ExitCode))." }
}

$rows = @()
foreach ($n in $Tamanos) {
    $game = Join-Path $Bibliotecas "game-$n"
    if (-not (Test-Path $game)) { throw "Falta $game (genéralo con scripts/pruebas/generar-biblioteca.cs)." }
    $warm = Join-Path $Salida "datos-$n"
    if (Test-Path $warm) { Remove-Item $warm -Recurse -Force }
    Invoke-Perf $game $warm (Join-Path $Salida "calentar-$n.csv")
    $runs = foreach ($r in 1..$Repeticiones) {
        $data = Join-Path $Salida "datos-$n-$r"
        if (Test-Path $data) { Remove-Item $data -Recurse -Force }
        Copy-Item $warm $data -Recurse
        $csv = Join-Path $Salida "medida-$n-$r.csv"
        Invoke-Perf $game $data $csv
        Remove-Item $data -Recurse -Force
        Import-Csv $csv
    }
    foreach ($g in $runs | Group-Object medida) {
        $values = @($g.Group | ForEach-Object { [double]::Parse($_.valor, [Globalization.CultureInfo]::InvariantCulture) } | Sort-Object)
        $median = $values[[int][math]::Floor(($values.Count - 1) / 2)]
        $rows += [pscustomobject]@{ mods = $n; medida = $g.Name; mediana = $median; unidad = $g.Group[0].unidad; valores = ($values -join ' ') }
    }
}
$rows | Export-Csv (Join-Path $Salida 'resumen.csv') -NoTypeInformation -Encoding UTF8
$rows | Format-Table -AutoSize
