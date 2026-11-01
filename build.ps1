# ModLoader build pipeline: tests -> icon -> self-contained single-file publish -> installer.
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 [-SkipTests]
param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

if (-not $SkipTests) {
    & $dotnet test "$root\ModLoader.sln" -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed; not publishing.' }
}

$publish = Join-Path $root 'build\publish\ModLoader'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

& $dotnet publish "$root\src\ModLoader.App\ModLoader.App.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o $publish --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'App publish failed.' }

& $dotnet publish "$root\src\ModLoader.Cli\ModLoader.Cli.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:DebugType=none -o $publish --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'CLI publish failed.' }

Copy-Item "$root\docs\LICENCIA.txt" $publish

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe') | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'ISCC.exe (Inno Setup 6) not found.' }
& $iscc /Q "$root\installer\ModLoader.iss"
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }

Get-ChildItem "$root\build\installer\*.exe", "$publish\*.exe" | ForEach-Object {
    '{0,-40} {1,10:N0} bytes  SHA-256 {2}' -f $_.Name, $_.Length, (Get-FileHash $_.FullName -Algorithm SHA256).Hash
}
