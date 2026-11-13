<#
.SYNOPSIS
Prepara una sesión de pruebas manuales de EITOX contra una COPIA del juego.

.DESCRIPTION
Crea una carpeta de sesión con «datos» (EITOX_DATA, la carpeta de datos de EITOX para la prueba) y «fotos».
Fija para esta ventana de PowerShell EITOX_DATA (y MODLOADER_DATA, igual, para versiones anteriores a 0.6.0-beta.1),
L4D2_DIR (la copia del juego) y EITOX_PRUEBAS_FOTOS,
toma la foto inicial y dice cómo lanzar EITOX (o lo lanza con -Lanzar). Solo lee el juego.

.EXAMPLE
.\scripts\pruebas\preparar.ps1 -Juego D:\L4D2-copia
.\scripts\pruebas\preparar.ps1 -Juego D:\L4D2-copia\left4dead2 -Lanzar
#>
param(
    [Parameter(Mandatory = $true)][string]$Juego,
    # Carpeta de la sesión; por defecto %TEMP%\eitox-pruebas\<fecha>. Debe ser nueva o estar vacía.
    [string]$Sesion,
    # EITOX.exe a lanzar; por defecto el compilado del repo o el instalado.
    [string]$Exe,
    [switch]$Lanzar,
    # Permite una ruta dentro de steamapps\common (la instalación real de Steam).
    [switch]$AceptoRiesgo
)

. (Join-Path $PSScriptRoot 'comun.ps1')

$raiz = Resolve-RaizJuego $Juego
if (($raiz + '\') -match '\\steamapps\\common\\' -and -not $AceptoRiesgo) {
    throw "'$raiz' está dentro de steamapps\common: parece la instalación real de Steam. Copia la carpeta del juego a otro sitio y usa la copia (o añade -AceptoRiesgo si de verdad es una copia)."
}

if (-not $Sesion) { $Sesion = Join-Path $env:TEMP ('eitox-pruebas\' + (Get-Date).ToString('yyyyMMdd-HHmmss')) }
$Sesion = [IO.Path]::GetFullPath($Sesion)
if (Test-Dentro $Sesion $raiz) { throw "La carpeta de la sesión no puede estar dentro del juego ('$raiz')." }
if ((Test-Path -LiteralPath $Sesion) -and (Get-ChildItem -LiteralPath $Sesion -Force | Select-Object -First 1)) {
    throw "'$Sesion' ya existe y no está vacía: elige otra con -Sesion."
}

$datos = Join-Path $Sesion 'datos'
$fotos = Join-Path $Sesion 'fotos'
New-Item -ItemType Directory -Path $datos, $fotos -Force | Out-Null
[IO.File]::WriteAllText((Join-Path $datos $MarcaPruebas), "Carpeta de datos de prueba creada por preparar.ps1 el $(Get-Date -Format s) para $raiz`r`n")

# Para esta ventana (y lo que se lance desde ella). L4D2_DIR evita que EITOX use la instalación de Steam.
# EITOX lee EITOX_DATA antes que MODLOADER_DATA: se fijan las dos con la misma carpeta para que ninguna anterior gane.
$env:EITOX_DATA = $datos
$env:MODLOADER_DATA = $datos
$env:L4D2_DIR = $raiz
$env:EITOX_PRUEBAS_FOTOS = $fotos

$foto = Save-Foto (New-Foto $raiz) $fotos 'inicial'

if (-not $Exe) {
    $repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
    $Exe = @(
        (Join-Path $repo 'build\bin\ModLoader.App\Release\net10.0-windows\EITOX.exe'),
        (Join-Path $repo 'build\bin\ModLoader.App\Debug\net10.0-windows\EITOX.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\EITOX\EITOX.exe'),
        (Join-Path ${env:ProgramFiles} 'EITOX\EITOX.exe')
    ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}

Write-Host ''
Write-Host "Juego (copia):     $raiz"
Write-Host "EITOX_DATA:        $datos"
Write-Host "Fotos:             $fotos"
Write-Host "Foto inicial:      $foto"
Write-Host ''
Write-Host 'Variables fijadas solo en esta ventana. Lanza EITOX desde aquí para que las herede:'
if ($Exe) { Write-Host "  & '$Exe'" } else { Write-Host '  (no encontré EITOX.exe: compila con «dotnet build -c Release» o usa -Exe <ruta>)' }
Write-Host 'Cierra antes cualquier EITOX abierto: solo se permite una instancia.'

if ($Lanzar) {
    if (-not $Exe) { throw 'No hay EITOX.exe que lanzar: usa -Exe <ruta>.' }
    Start-Process -FilePath $Exe
    Write-Host 'EITOX lanzado.'
}
