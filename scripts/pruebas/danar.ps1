<#
.SYNOPSIS
Daña a propósito un archivo de la carpeta de datos de PRUEBA, para las pruebas de robustez. Cierra EITOX antes.

.DESCRIPTION
Solo actúa dentro de la carpeta de datos de la sesión (EITOX_DATA, o MODLOADER_DATA si no está fijada: el mismo orden
que usa EITOX), y solo si preparar.ps1 la marcó como carpeta de prueba. Antes de dañar, guarda una copia en
<carpeta de datos>\_copias-pruebas\.
  ownership  config\ownership.json con JSON roto (#26)
  library    library\library.json con JSON roto (#26)
  paquete    profiles\<paquete>.json con JSON roto (H-6); -Paquete elige cuál, si no el primero
  interrumpida  deja la última operación terminada (p. ej. un montaje) como Pending, para que EITOX la ofrezca revertir
                al abrir. Simula el corte, no lo reproduce: la operación terminó entera y su respaldo está completo.
  respaldo   aparta el respaldo de la operación interrumpida (journal Pending) para que no se pueda revertir (H-2)

.EXAMPLE
.\scripts\pruebas\danar.ps1 -Que ownership
#>
param(
    [Parameter(Mandatory = $true)][ValidateSet('ownership', 'library', 'paquete', 'interrumpida', 'respaldo')][string]$Que,
    # Nombre del archivo del paquete en profiles\ (sin .json), para -Que paquete.
    [string]$Paquete
)

. (Join-Path $PSScriptRoot 'comun.ps1')

# La misma carpeta que abrirá EITOX: EITOX_DATA gana sobre MODLOADER_DATA (DataFolderMigration.Resolve).
$datos = if ($env:EITOX_DATA) { $env:EITOX_DATA } else { $env:MODLOADER_DATA }
if (-not $datos) { throw 'EITOX_DATA no está fijada: ejecuta antes preparar.ps1 en esta ventana.' }
$datos = [IO.Path]::GetFullPath($datos).TrimEnd('\')
# Datos reales: %LOCALAPPDATA%\EITOX y la carpeta de antes de 0.6.0-beta.1, %LOCALAPPDATA%\ModLoader.
foreach ($real in (Join-Path $env:LOCALAPPDATA 'EITOX'), (Join-Path $env:LOCALAPPDATA 'ModLoader')) {
    if ($datos -ieq [IO.Path]::GetFullPath($real).TrimEnd('\')) { throw "La carpeta de datos de la sesión apunta a los datos reales de EITOX ('$real'). No se toca." }
}
if (-not (Test-Path -LiteralPath (Join-Path $datos $MarcaPruebas) -PathType Leaf)) {
    throw "'$datos' no es una carpeta de datos de prueba (falta $MarcaPruebas, que crea preparar.ps1). No se toca."
}

$copias = Join-Path $datos '_copias-pruebas'
$sello = (Get-Date).ToString('yyyyMMdd-HHmmss')

function Assert-Dentro([string]$Ruta) {
    if (-not (Test-Dentro $Ruta $datos)) { throw "'$Ruta' está fuera de la carpeta de datos de la sesión. No se toca." }
}

function Set-JsonRoto([string]$Archivo) {
    Assert-Dentro $Archivo
    if (Test-Path -LiteralPath $Archivo -PathType Leaf) {
        New-Item -ItemType Directory -Path $copias -Force | Out-Null
        $copia = Join-Path $copias ("$sello-" + (Split-Path $Archivo -Leaf))
        Copy-Item -LiteralPath $Archivo -Destination $copia
        Write-Host "Copia guardada: $copia"
    } else {
        New-Item -ItemType Directory -Path (Split-Path $Archivo -Parent) -Force | Out-Null
        Write-Host "No existía; se crea ya dañado: $Archivo"
    }
    [IO.File]::WriteAllText($Archivo, '{ "dañado a propósito por danar.ps1": ', (New-Object Text.UTF8Encoding $false))
    Write-Host "Dañado: $Archivo"
}

switch ($Que) {
    'ownership' { Set-JsonRoto (Join-Path $datos 'config\ownership.json') }
    'library' { Set-JsonRoto (Join-Path $datos 'library\library.json') }
    'paquete' {
        $todos = @(Get-ChildItem -LiteralPath (Join-Path $datos 'profiles') -Filter '*.json' -File -ErrorAction SilentlyContinue | Sort-Object Name)
        if ($todos.Count -eq 0) { throw 'No hay paquetes guardados en profiles\: crea uno en EITOX primero.' }
        $elegido = if ($Paquete) { $todos | Where-Object { $_.BaseName -ieq $Paquete } | Select-Object -First 1 } else { $todos[0] }
        if (-not $elegido) { throw "No existe profiles\$Paquete.json. Hay: $(($todos | ForEach-Object BaseName) -join ', ')" }
        Set-JsonRoto $elegido.FullName
    }
    'interrumpida' {
        # Solo la última operación: revertir una anterior desharía encima de lo que vino después.
        $registros = @(Get-ChildItem -LiteralPath (Join-Path $datos 'journal') -Filter '*.json' -File -ErrorAction SilentlyContinue | ForEach-Object {
            $texto = [IO.File]::ReadAllText($_.FullName)
            # La fecha se lee del texto: PowerShell 7 convierte las fechas al leer JSON y pierde la zona.
            $inicio = [regex]::Match($texto, '"StartedAt"\s*:\s*"([^"]+)"').Groups[1].Value
            New-Object PSObject -Property @{
                Archivo  = $_.FullName
                Texto    = $texto
                Inicio   = [DateTimeOffset]::Parse($inicio, [Globalization.CultureInfo]::InvariantCulture)
                Registro = ($texto | ConvertFrom-Json)
            }
        } | Sort-Object Inicio)
        if ($registros.Count -eq 0) { throw 'No hay operaciones en journal\: monta el paquete en EITOX, ciérralo y repite.' }
        $ultima = $registros[-1]
        $r = $ultima.Registro
        if ($r.State -ne 'Committed') {
            throw "La última operación («$($r.Name)») está $($r.State); hace falta una terminada (Committed). Haz un montaje en EITOX, ciérralo y repite."
        }
        $set = Join-Path $datos ('backups\' + $r.BackupSetId)
        Assert-Dentro $set
        Assert-Dentro $ultima.Archivo
        if (-not (Test-Path -LiteralPath (Join-Path $set 'manifest.json') -PathType Leaf)) {
            throw "«$($r.Name)» ya no tiene su respaldo ($set): EITOX no podría revertirla."
        }
        New-Item -ItemType Directory -Path $copias -Force | Out-Null
        $copia = Join-Path $copias ("$sello-" + (Split-Path $ultima.Archivo -Leaf))
        Copy-Item -LiteralPath $ultima.Archivo -Destination $copia
        Write-Host "Copia guardada: $copia"
        # Se cambia solo el estado, en el texto, para no tocar el resto del registro.
        $nuevo = [regex]::Replace($ultima.Texto, '("State"\s*:\s*)"Committed"', '$1"Pending"')
        [IO.File]::WriteAllText($ultima.Archivo, $nuevo, (New-Object Text.UTF8Encoding $false))
        Write-Host "«$($r.Name)» queda como interrumpida (Pending). Al abrir EITOX debe ofrecer revertirla."
    }
    'respaldo' {
        $pendientes = @(Get-ChildItem -LiteralPath (Join-Path $datos 'journal') -Filter '*.json' -File -ErrorAction SilentlyContinue |
            ForEach-Object { [IO.File]::ReadAllText($_.FullName) | ConvertFrom-Json } | Where-Object { $_.State -eq 'Pending' })
        if ($pendientes.Count -eq 0) { throw 'No hay ninguna operación interrumpida (Pending) en journal\: cierra EITOX a la fuerza a mitad de un montaje o usa antes -Que interrumpida.' }
        foreach ($p in $pendientes) {
            $set = Join-Path $datos ('backups\' + $p.BackupSetId)
            Assert-Dentro $set
            if (-not (Test-Path -LiteralPath $set -PathType Container)) { Write-Host "«$($p.Name)»: su respaldo ya no está ($set)."; continue }
            New-Item -ItemType Directory -Path $copias -Force | Out-Null
            $destino = Join-Path $copias "$sello-respaldo-$($p.BackupSetId)"
            Move-Item -LiteralPath $set -Destination $destino
            Write-Host "«$($p.Name)»: respaldo apartado de backups\ a $destino"
        }
    }
}
