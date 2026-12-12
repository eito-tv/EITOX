param(
    # One or more EITOX.exe to compare (for example main and the new skin). They are measured alternately.
    [Parameter(Mandatory = $true)][string[]]$Exe,
    # A short name for each exe, in the same order (main, piel...). By default: exe1, exe2...
    [string[]]$Etiquetas,
    # Folder with the libraries from generar-biblioteca.cs: game-100, game-500, game-1000...
    [Parameter(Mandatory = $true)][string]$Bibliotecas,
    [Parameter(Mandatory = $true)][string]$Salida,
    [int[]]$Tamanos = @(100, 500, 1000),
    [int]$Repeticiones = 3,
    [string]$Ventana = '1400x860'
)
# Proof of concept (DU19): the Library measured the same way on main (poc/medicion) and on the new skin.
# The state of the PC drifts between sessions (the same main build gave 3,7 % and 5,9 % of CPU two hours apart), so the
# builds are measured in the same session and alternated: for each repetition, every exe once. Before that, one warm-up
# run per exe fills its thumbnail cache. Every measure uses its own copy of the warmed-up data folder. The median of each
# measure goes to resumen.csv. Close EITOX and other heavy programs first, and do not use the PC meanwhile.
$ErrorActionPreference = 'Stop'
if (Get-Process EITOX -ErrorAction SilentlyContinue) { throw 'Cierra EITOX antes de medir: otra instancia cambia las cifras.' }
# «powershell -File» passes a comma list as one string.
if ($Exe.Count -eq 1) { $Exe = $Exe[0] -split ',' }
if ($Etiquetas.Count -eq 1) { $Etiquetas = $Etiquetas[0] -split ',' }
if (-not $Etiquetas) { $Etiquetas = 1..$Exe.Count | ForEach-Object { "exe$_" } }
if ($Etiquetas.Count -ne $Exe.Count) { throw 'Hace falta una etiqueta por ejecutable.' }
New-Item -ItemType Directory -Force -Path $Salida | Out-Null
$env:EITOX_SCREENSHOT_SIZE = $Ventana

function Invoke-Perf([string]$exe, [string]$game, [string]$data, [string]$csv) {
    $env:L4D2_DIR = $game; $env:EITOX_DATA = $data; $env:MODLOADER_DATA = $data
    $p = Start-Process -FilePath $exe -ArgumentList "--perf `"$csv`"" -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); throw "Sin respuesta en 5 min: $csv" }
    if (-not (Test-Path $csv)) { throw "La medida no escribió $csv (código $($p.ExitCode))." }
}

$rows = @()
foreach ($n in $Tamanos) {
    $game = Join-Path $Bibliotecas "game-$n"
    if (-not (Test-Path $game)) { throw "Falta $game (genéralo con scripts/pruebas/generar-biblioteca.cs)." }
    $runs = @{}
    for ($e = 0; $e -lt $Exe.Count; $e++) {
        $warm = Join-Path $Salida "datos-$($Etiquetas[$e])-$n"
        if (Test-Path $warm) { Remove-Item $warm -Recurse -Force }
        Invoke-Perf $Exe[$e] $game $warm (Join-Path $Salida "calentar-$($Etiquetas[$e])-$n.csv")
        $runs[$e] = @()
    }
    foreach ($r in 1..$Repeticiones) {
        for ($e = 0; $e -lt $Exe.Count; $e++) {
            $label = $Etiquetas[$e]
            $data = Join-Path $Salida "datos-$label-$n-$r"
            if (Test-Path $data) { Remove-Item $data -Recurse -Force }
            Copy-Item (Join-Path $Salida "datos-$label-$n") $data -Recurse
            $csv = Join-Path $Salida "medida-$label-$n-$r.csv"
            Invoke-Perf $Exe[$e] $game $data $csv
            Remove-Item $data -Recurse -Force
            $runs[$e] += Import-Csv $csv
        }
    }
    for ($e = 0; $e -lt $Exe.Count; $e++) {
        foreach ($g in $runs[$e] | Group-Object medida) {
            $values = @($g.Group | ForEach-Object { [double]::Parse($_.valor, [Globalization.CultureInfo]::InvariantCulture) } | Sort-Object)
            $median = $values[[int][math]::Floor(($values.Count - 1) / 2)]
            $rows += [pscustomobject]@{ rama = $Etiquetas[$e]; mods = $n; medida = $g.Name; mediana = $median; unidad = $g.Group[0].unidad; valores = ($values -join ' ') }
        }
    }
}
$rows | Export-Csv (Join-Path $Salida 'resumen.csv') -NoTypeInformation -Encoding UTF8
$rows | Sort-Object mods, medida, rama | Format-Table rama, mods, medida, mediana, unidad, valores -AutoSize
