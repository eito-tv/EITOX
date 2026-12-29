# Publishes the version in Directory.Build.props: build.ps1 (tests + Beta installer) -> signature -> DRAFT release on GitHub.
# Nobody is offered it until "Publish release" is pressed on GitHub. Step by step: docs/beta/DISTRIBUCION.md.
# Usage: powershell -ExecutionPolicy Bypass -File publicar.ps1 [-CrearClave]
#   -CrearClave  Only once: makes the pair of keys. The private one stays in this PC (never in git nor on GitHub).
param([switch]$CrearClave)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$repo = 'eito-tv/EITOX'
$keys = Join-Path $env:USERPROFILE '.eitox\firma'
$private = Join-Path $keys 'NetSparkle_Ed25519.priv'
$public = Join-Path $keys 'NetSparkle_Ed25519.pub'
$embedded = Join-Path $root 'src\ModLoader.Services\clave-publica.txt'

function Invoke-Checked([string]$what, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed (code $LASTEXITCODE)." }
}

Invoke-Checked 'dotnet tool restore' { dotnet tool restore --verbosity quiet }

if ($CrearClave) {
    if ((Test-Path $private) -or (Get-Content $embedded -Raw)) { throw "There is already a key ($keys or $embedded). A new one would leave the installed versions without updates." }
    New-Item -ItemType Directory -Force $keys | Out-Null
    Invoke-Checked 'Creating the keys' { dotnet tool run netsparkle-generate-appcast --generate-keys --key-path $keys }
    Copy-Item $public $embedded
    Write-Host "`nPrivate key: $private"
    Write-Host 'Keep a copy in your password manager: if it is lost, the installed versions accept no more updates.'
    Write-Host "Now commit $embedded (the public key)."
    return
}

# ---- Before building: everything that would make it a bad release ----
if (-not (Test-Path $private)) { throw "The private key is not in $keys. Bring your copy, or create it once with -CrearClave." }
if ((Get-Content $public -Raw).Trim() -ne "$(Get-Content $embedded -Raw)".Trim()) { throw "$embedded is not the public key of ${keys}: the update would be rejected." }
Invoke-Checked 'git fetch' { git fetch --quiet origin main }
if (git status --porcelain) { throw 'There are uncommitted changes.' }
$commit = git rev-parse HEAD
if ($commit -ne (git rev-parse origin/main)) { throw 'This is not the main branch of GitHub, up to date.' }

$props = [xml](Get-Content "$root\Directory.Build.props")
$version = $props.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$tag = "v$version"
if (git ls-remote --tags origin "refs/tags/$tag") { throw "$tag is already published: raise <Version> in Directory.Build.props." }
$changelog = Get-Content "$root\CHANGELOG.md" -Raw -Encoding UTF8
$notes = [regex]::Match($changelog, "(?ms)^## $([regex]::Escape($tag))(?![\w.-])[^\n]*\n(.*?)(?=^## |\z)").Groups[1].Value.Trim()
if (-not $notes) { throw "CHANGELOG.md has no entry '## $tag'." }

# ---- Build, sign, check ----
& "$root\build.ps1"
$out = Join-Path $root 'build\publicar'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null
$setup = Join-Path $out "EITOX-Setup-$version.exe"
Copy-Item "$root\build\installer\EITOX-Setup-$version.exe" $setup
Invoke-Checked 'Signing' {
    dotnet tool run netsparkle-generate-appcast --single-file $setup --file-version $version --appcast-output-directory $out `
        --base-url "https://github.com/$repo/releases/download/$tag/" --product-name EITOX --key-path $keys
}
$appcast = Join-Path $out 'appcast.xml'
$files = $setup, $appcast, "$appcast.signature"
foreach ($file in $files) { if (-not (Test-Path $file)) { throw "Missing $file." } }

$notesFile = Join-Path $out 'novedades.md'
$hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($notesFile, "$notes`n`nSHA-256: ``$hash```n")
Invoke-Checked 'gh release create' { gh release create $tag $files --repo $repo --draft --target $commit --title "EITOX $version" --notes-file $notesFile }

Write-Host "`nDraft ready: https://github.com/$repo/releases"
Write-Host 'Install it and try it. Then press "Publish release" with "Set as a pre-release" OFF: from there on, everybody is offered it.'
