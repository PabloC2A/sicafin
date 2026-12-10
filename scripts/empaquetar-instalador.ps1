<#
.SYNOPSIS
    Empaqueta SICAFIN win-x64 (Servicio, Escritorio opcional, Inno Setup y SHA256SUMS).
.DESCRIPTION
    Publica binarios autocontenidos Release win-x64, verifica la integridad de
    06_consultas_reportes_basicos.sql, adjunta LICENCIAS_TERCEROS.md y, si Inno Setup
    (ISCC.exe) está instalado, compila installer/sicafin.iss y emite SHA256SUMS.txt.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+([\-+][0-9A-Za-z\.-]+)?$')]
    [string]$Version,

    [switch]$IncluirEscritorio,

    [switch]$ExigirInstalador,

    [string]$RutaIscc
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$dist = Join-Path $raiz 'dist'
$dirSrv = Join-Path $dist 'servicio-win-x64'
$dirEsc = Join-Path $dist 'escritorio-win-x64'

if (Test-Path -LiteralPath $dirSrv) { Remove-Item -LiteralPath $dirSrv -Recurse -Force }
if ($IncluirEscritorio -and (Test-Path -LiteralPath $dirEsc)) { Remove-Item -LiteralPath $dirEsc -Recurse -Force }
New-Item -ItemType Directory -Force -Path $dirSrv | Out-Null

$num = ($Version -split '[-+]')[0]
$meta = @(
    "-p:InformationalVersion=$Version"
    "-p:AssemblyVersion=$num.0"
    "-p:FileVersion=$num.0"
    '-p:ContinuousIntegrationBuild=true'
)

Write-Host "[empaquetar] Publicando SICAFIN.Servicio v$Version (win-x64)..." -ForegroundColor Cyan
& dotnet publish (Join-Path $raiz 'src\SICAFIN.Servicio\SICAFIN.Servicio.csproj') `
    -c Release -r win-x64 --self-contained true @meta -o $dirSrv
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$sqlNombre = '06_consultas_reportes_basicos.sql'
$hashPublicado = (Get-FileHash -LiteralPath (Join-Path $dirSrv $sqlNombre) -Algorithm SHA256).Hash
$hashOrigen = (Get-FileHash -LiteralPath (Join-Path $raiz "database\sqlite\$sqlNombre") -Algorithm SHA256).Hash
if ($hashPublicado -ne $hashOrigen) {
    throw "Desfase de integridad en $sqlNombre publicado."
}

if (-not (Test-Path -LiteralPath (Join-Path $dirSrv 'AVISOS_TERCEROS.txt'))) {
    throw "Falta AVISOS_TERCEROS.txt en la publicación de SICAFIN.Servicio."
}
Copy-Item -LiteralPath (Join-Path $raiz 'docs\LICENCIAS_TERCEROS.md') -Destination $dirSrv -Force

if ($IncluirEscritorio) {
    New-Item -ItemType Directory -Force -Path $dirEsc | Out-Null
    Write-Host "[empaquetar] Publicando SICAFIN.Escritorio v$Version (win-x64)..." -ForegroundColor Cyan
    & dotnet publish (Join-Path $raiz 'src\SICAFIN.Escritorio\SICAFIN.Escritorio.csproj') `
        -c Release -r win-x64 --self-contained true @meta -o $dirEsc
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    if (-not (Test-Path -LiteralPath (Join-Path $dirEsc 'AVISOS_TERCEROS.txt'))) {
        throw "Falta AVISOS_TERCEROS.txt en la publicación de SICAFIN.Escritorio."
    }
    Copy-Item -LiteralPath (Join-Path $raiz 'docs\LICENCIAS_TERCEROS.md') -Destination $dirEsc -Force
}

$iscc = $RutaIscc
if ([string]::IsNullOrWhiteSpace($iscc)) {
    $candidatos = @(
        (Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    $iscc = $candidatos | Where-Object { -not [string]::IsNullOrWhiteSpace($_) -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
}

if ($iscc) {
    $flagEsc = if ($IncluirEscritorio) { '1' } else { '0' }
    Write-Host "[empaquetar] Compilando instalador Inno Setup con $iscc..." -ForegroundColor Cyan
    & $iscc `
        "/DAppVersion=$Version" `
        "/DDirServicio=$dirSrv" `
        "/DDirEscritorio=$dirEsc" `
        "/DIncluirEscritorio=$flagEsc" `
        (Join-Path $raiz 'installer\sicafin.iss')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
} elseif ($ExigirInstalador) {
    throw "No se encontró ISCC.exe (Inno Setup 6) para compilar installer\sicafin.iss."
} else {
    Write-Warning "ISCC.exe (Inno Setup 6) no detectado en el equipo; se publicaron los binarios en $dist sin generar el .exe instalador."
}

$instaladores = Get-ChildItem -LiteralPath $dist -Recurse -File |
    Where-Object { $_.Extension -in '.exe', '.zip', '.json' -and $_.DirectoryName -like '*instaladores*' } |
    Sort-Object Name

if ($instaladores) {
    $lineas = foreach ($archivo in $instaladores) {
        $h = (Get-FileHash -LiteralPath $archivo.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$h  $($archivo.Name)"
    }
    $rutaSums = Join-Path $dist 'instaladores\SHA256SUMS.txt'
    [System.IO.File]::WriteAllText($rutaSums, ($lineas -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
    Write-Host "[empaquetar] Manifiesto SHA-256 generado en $rutaSums" -ForegroundColor Green
}
