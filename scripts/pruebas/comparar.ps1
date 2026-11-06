<#
.SYNOPSIS
Compara dos fotos y muestra qué archivos se crearon, cambiaron o desaparecieron.
Código de salida 0 si son iguales y 1 si hay diferencias.

.EXAMPLE
.\scripts\pruebas\comparar.ps1 -Antes $env:EITOX_PRUEBAS_FOTOS\foto-...-inicial.json -Despues (.\scripts\pruebas\foto.ps1)
#>
param(
    [Parameter(Mandatory = $true)][string]$Antes,
    [Parameter(Mandatory = $true)][string]$Despues
)

. (Join-Path $PSScriptRoot 'comun.ps1')

$a = Read-Foto $Antes
$d = Read-Foto $Despues
if ($a.Juego -ne $d.Juego) { Write-Warning "Las fotos son de juegos distintos: '$($a.Juego)' y '$($d.Juego)'." }

function ConvertTo-Indice($foto) {
    $indice = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($e in @($foto.Archivos)) { if ($e) { $indice[$e.Ruta] = $e } }
    $indice
}

$ia = ConvertTo-Indice $a
$id = ConvertTo-Indice $d
$filas = New-Object System.Collections.Generic.List[object]
foreach ($ruta in (@($ia.Keys) + @($id.Keys) | Sort-Object -Unique)) {
    $x = $null; $y = $null
    [void]$ia.TryGetValue($ruta, [ref]$x)
    [void]$id.TryGetValue($ruta, [ref]$y)
    $estado = if (-not $x) { 'Creado' } elseif (-not $y) { 'Desaparecido' } elseif ($x.Sha256 -ne $y.Sha256) { 'Cambiado' } else { $null }
    if ($estado) {
        $filas.Add((New-Object PSObject -Property ([ordered]@{
            Estado  = $estado
            Ruta    = $ruta
            Antes   = $(if ($x) { $x.Tamano } else { '' })
            Despues = $(if ($y) { $y.Tamano } else { '' })
        })))
    }
}

Write-Host "Antes:   $($a.Fecha)  ($Antes)"
Write-Host "Después: $($d.Fecha)  ($Despues)"
if ($filas.Count -eq 0) {
    Write-Host 'Sin diferencias.'
    exit 0
}

$filas | Format-Table -AutoSize | Out-String -Width 400 | Write-Host
Write-Host ("{0} creado(s), {1} cambiado(s), {2} desaparecido(s)." -f
    @($filas | Where-Object Estado -eq 'Creado').Count, @($filas | Where-Object Estado -eq 'Cambiado').Count, @($filas | Where-Object Estado -eq 'Desaparecido').Count)
exit 1
