# EITOX build pipeline: tests -> self-contained single-file publish -> (optional signing) -> installer.
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 [-SkipTests] [-Edition Beta|Full] [-Sign]
#   -Edition  Beta (default: the simplified interface for testers) or Full (every tool). Same code, see AppEdition.cs.
#   -Sign     Signs EITOX.exe and eitox-cli.exe with signtool.exe before packing them. Needs a code-signing certificate:
#             set EITOX_SIGN_ARGS to the signtool arguments that select it, e.g. '/sha1 <huella> /fd sha256 /tr <url> /td sha256'.
param([switch]$SkipTests, [ValidateSet('Beta', 'Full')][string]$Edition = 'Beta', [switch]$Sign)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

if (-not $SkipTests) {
    & dotnet test "$root\ModLoader.sln" -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed; not publishing.' }
}

$publish = Join-Path $root 'build\publish\EITOX'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

& dotnet publish "$root\src\ModLoader.App\ModLoader.App.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:EitoxEdition=$Edition -o $publish --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'App publish failed.' }

& dotnet publish "$root\src\ModLoader.Cli\ModLoader.Cli.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:DebugType=none -o $publish --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'CLI publish failed.' }

foreach ($exe in 'EITOX.exe', 'eitox-cli.exe') {
    if (-not (Test-Path (Join-Path $publish $exe))) { throw "Missing $exe after publishing." }
}

if ($Sign) {
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1
    if (-not $signtool -or -not $env:EITOX_SIGN_ARGS) { throw 'Signing needs signtool.exe (Windows SDK) and EITOX_SIGN_ARGS.' }
    foreach ($exe in 'EITOX.exe', 'eitox-cli.exe') {
        & $signtool.FullName sign ($env:EITOX_SIGN_ARGS -split ' ') (Join-Path $publish $exe)
        if ($LASTEXITCODE -ne 0) { throw "Signing $exe failed." }
    }
}

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe', 'C:\Program Files\Inno Setup 6\ISCC.exe') |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'ISCC.exe (Inno Setup 6.5 or later) not found.' }

# The installer takes its version from Directory.Build.props, the single place where it is set.
$props = [xml](Get-Content "$root\Directory.Build.props")
$version = $props.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$fileVersion = $props.Project.PropertyGroup.FileVersion | Where-Object { $_ } | Select-Object -First 1
if (-not $version -or -not $fileVersion) { throw 'No <Version>/<FileVersion> in Directory.Build.props.' }
& $iscc /Q "/DAppVersion=$version" "/DFileVersion=$fileVersion" "$root\installer\EITOX.iss"
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }

Get-ChildItem "$root\build\installer\EITOX-Setup-$version.exe", "$publish\*.exe" | ForEach-Object {
    '{0,-36} {1,14:N0} bytes  SHA-256 {2}' -f $_.Name, $_.Length, (Get-FileHash $_.FullName -Algorithm SHA256).Hash
}
