<#
.SYNOPSIS
Toma una foto del estado del juego (mismo formato que la inicial de preparar.ps1). Solo lee el juego.

.EXAMPLE
.\scripts\pruebas\foto.ps1 -Nombre tras-montar
#>
param(
    # Por defecto L4D2_DIR y EITOX_PRUEBAS_FOTOS, que fija preparar.ps1.
    [string]$Juego = $env:L4D2_DIR,
    [string]$Fotos = $env:EITOX_PRUEBAS_FOTOS,
    # Se añade al nombre del archivo para reconocerla (p. ej. «tras-montar»).
    [string]$Nombre
)

. (Join-Path $PSScriptRoot 'comun.ps1')

$raiz = Resolve-RaizJuego $Juego
if ($Fotos -and (Test-Dentro $Fotos $raiz)) { throw "La carpeta de fotos no puede estar dentro del juego ('$raiz')." }
if ($Nombre -and $Nombre -notmatch '^[\w-]+$') { throw '-Nombre solo admite letras, números, «-» y «_».' }
$archivo = Save-Foto (New-Foto $raiz) $Fotos $Nombre
Write-Host "Foto guardada: $archivo"
$archivo
