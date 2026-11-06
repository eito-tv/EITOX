# Funciones compartidas por los scripts de pruebas manuales (se cargan con «. $PSScriptRoot\comun.ps1»).
# Compatibles con Windows PowerShell 5.1 y PowerShell 7. Solo leen el juego.

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

# Marca que deja preparar.ps1 en la carpeta de datos de prueba: danar.ps1 no toca ninguna carpeta sin ella.
$MarcaPruebas = '.eitox-pruebas'

# Lo que EITOX puede cambiar en el juego, relativo a la raíz (la carpeta que contiene left4dead2).
$ArchivosFoto = @('left4dead2\gameinfo.txt', 'left4dead2\addonlist.txt', 'left4dead2\cfg\autoexec.cfg')
# mods (raíz) es donde EITOX monta el pak; modloader_mount, la carpeta antigua que limpia; correction, la visión que Diagnóstico repone.
$CarpetasFoto = @('mods', 'modloader_mount', 'left4dead2\sprays', 'left4dead2\materials\vgui\logos', 'left4dead2\materials\correction')
# Donde EITOX instala y quita addons: solo el primer nivel de cada una y sin SHA-256, porque son VPK grandes.
# shortcut: un VPK reescrito con el mismo tamaño y la misma fecha no se ve; si hiciera falta, hashéalos como el resto.
$CarpetasAddons = @('left4dead2\addons', 'left4dead2\addons\workshop')

function Resolve-RaizJuego([string]$Ruta) {
    # Acepta la raíz del juego (contiene left4dead2\gameinfo.txt) o la propia carpeta left4dead2.
    if (-not $Ruta) { throw 'Falta la ruta del juego: usa -Juego o ejecuta antes preparar.ps1 (fija L4D2_DIR).' }
    $completa = [IO.Path]::GetFullPath($Ruta).TrimEnd('\')
    if (Test-Path -LiteralPath (Join-Path $completa 'left4dead2\gameinfo.txt') -PathType Leaf) { return $completa }
    if ((Split-Path $completa -Leaf) -ieq 'left4dead2' -and (Test-Path -LiteralPath (Join-Path $completa 'gameinfo.txt') -PathType Leaf)) {
        return (Split-Path $completa -Parent)
    }
    throw "No parece una copia de Left 4 Dead 2: falta left4dead2\gameinfo.txt en '$completa'."
}

function Get-Entrada([string]$Raiz, [IO.FileInfo]$Archivo, [switch]$SinHash) {
    New-Object PSObject -Property ([ordered]@{
        Ruta   = $Archivo.FullName.Substring($Raiz.Length + 1)
        Tamano = $Archivo.Length
        # Sin hash, la huella es tamaño y fecha de modificación; comparar.ps1 solo mira si cambia.
        Sha256 = $(if ($SinHash) { "sin-hash:$($Archivo.Length):$($Archivo.LastWriteTimeUtc.Ticks)" } else { (Get-FileHash -LiteralPath $Archivo.FullName -Algorithm SHA256).Hash })
    })
}

function New-Foto([string]$Raiz) {
    $entradas = New-Object System.Collections.Generic.List[object]
    foreach ($rel in $ArchivosFoto) {
        $ruta = Join-Path $Raiz $rel
        if (Test-Path -LiteralPath $ruta -PathType Leaf) { $entradas.Add((Get-Entrada $Raiz (Get-Item -LiteralPath $ruta))) }
    }
    foreach ($rel in $CarpetasFoto) {
        $ruta = Join-Path $Raiz $rel
        if (Test-Path -LiteralPath $ruta -PathType Container) {
            foreach ($a in Get-ChildItem -LiteralPath $ruta -Recurse -File -Force) { $entradas.Add((Get-Entrada $Raiz $a)) }
        }
    }
    foreach ($rel in $CarpetasAddons) {
        $ruta = Join-Path $Raiz $rel
        if (Test-Path -LiteralPath $ruta -PathType Container) {
            foreach ($a in Get-ChildItem -LiteralPath $ruta -File -Force) { $entradas.Add((Get-Entrada $Raiz $a -SinHash)) }
        }
    }
    New-Object PSObject -Property ([ordered]@{
        Fecha    = (Get-Date).ToString('yyyy-MM-ddTHH:mm:ss.fffzzz')
        Juego    = $Raiz
        Archivos = @($entradas | Sort-Object Ruta)
    })
}

function Save-Foto($Foto, [string]$Carpeta, [string]$Nombre) {
    if (-not $Carpeta) { throw 'Falta la carpeta de fotos: usa -Fotos o ejecuta antes preparar.ps1 (fija EITOX_PRUEBAS_FOTOS).' }
    New-Item -ItemType Directory -Path $Carpeta -Force | Out-Null
    $sello = (Get-Date).ToString('yyyyMMdd-HHmmss-fff')
    $archivo = Join-Path $Carpeta ("foto-$sello" + $(if ($Nombre) { "-$Nombre" } else { '' }) + '.json')
    # UTF-8 sin BOM, igual en 5.1 y en 7.
    [IO.File]::WriteAllText($archivo, ($Foto | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
    $archivo
}

function Read-Foto([string]$Archivo) {
    $foto = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $Archivo).ProviderPath) | ConvertFrom-Json
    if (-not ($foto.PSObject.Properties.Name -contains 'Archivos')) { throw "'$Archivo' no es una foto de estas pruebas." }
    $foto
}

function Test-Dentro([string]$Ruta, [string]$Carpeta) {
    $r = [IO.Path]::GetFullPath($Ruta).TrimEnd('\') + '\'
    $c = [IO.Path]::GetFullPath($Carpeta).TrimEnd('\') + '\'
    $r.StartsWith($c, [StringComparison]::OrdinalIgnoreCase)
}
