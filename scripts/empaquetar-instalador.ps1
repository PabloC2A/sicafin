<#
.SYNOPSIS
    Empaqueta SICAFIN win-x64 de forma determinística y trazable (binarios xCopy, instalador Inno Setup, SBOM, manifiesto y SHA256SUMS).
.DESCRIPTION
    Fuente única de empaquetado para ejecución local y CI (DRY / Single Source of Truth):
    1) Resuelve commit Git exacto y valida árbol limpio si se exige (-ExigirArbolLimpio).
    2) Publica SICAFIN.Servicio (y SICAFIN.Escritorio si -IncluirEscritorio) autocontenidos Release win-x64
       con Deterministic=true, ContinuousIntegrationBuild=true y SourceRevisionId=<commit> (trazabilidad binaria).
    3) Verifica integridad SHA-256 de 06_consultas_reportes_basicos.sql, presencia de AVISOS_TERCEROS.txt y
       ausencia de archivos exclusivos de desarrollo (launchSettings.json).
    4) Empaqueta archivos ZIP portátiles (xCopy) y, si ISCC.exe está presente, compila installer/sicafin.iss
       con VersionInfoVersion y commit embebido.
    5) Opcionalmente genera SBOM CycloneDX (-GenerarSbom) y emite manifest-release.json + SHA256SUMS.txt.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+([\-+][0-9A-Za-z\.-]+)?$')]
    [string]$Version,

    [switch]$IncluirEscritorio,

    [switch]$ExigirInstalador,

    [switch]$GenerarSbom,

    [switch]$ExigirArbolLimpio,

    [string]$RutaIscc,

    [string]$RutaCycloneDx
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-MetadatosGit {
    param([Parameter(Mandatory = $true)][string]$Raiz)

    $salidaCommit = @(& git -C $Raiz rev-parse HEAD 2>$null)
    if ($LASTEXITCODE -ne 0 -or $salidaCommit.Count -eq 0 -or [string]::IsNullOrWhiteSpace($salidaCommit[0])) {
        throw 'No se pudo resolver el commit Git HEAD para trazabilidad del release.'
    }

    $commit = $salidaCommit[0].Trim()
    $estado = @(& git -C $Raiz status --porcelain --untracked-files=no 2>$null)
    if ($LASTEXITCODE -ne 0) {
        throw 'No se pudo consultar el estado de Git para validar el árbol de trabajo.'
    }
    $arbolLimpio = ($estado.Count -eq 0)

    return [pscustomobject]@{
        Commit      = $commit
        CommitCorto = $commit.Substring(0, [Math]::Min(12, $commit.Length))
        ArbolLimpio = $arbolLimpio
    }
}

function Publish-ComponenteWinX64 {
    param(
        [Parameter(Mandatory = $true)][string]$Proyecto,
        [Parameter(Mandatory = $true)][string]$Destino,
        [Parameter(Mandatory = $true)][string]$Raiz,
        [Parameter(Mandatory = $true)][string[]]$PropiedadesMsBuild,
        [switch]$VerificarSqlReportes
    )

    if (Test-Path -LiteralPath $Destino) {
        Remove-Item -LiteralPath $Destino -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $Destino | Out-Null

    & dotnet publish $Proyecto -c Release -r win-x64 --self-contained true -p:RestoreLockedMode=false @PropiedadesMsBuild -o $Destino
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if ($VerificarSqlReportes) {
        $sqlNombre = '06_consultas_reportes_basicos.sql'
        $hashPublicado = (Get-FileHash -LiteralPath (Join-Path $Destino $sqlNombre) -Algorithm SHA256).Hash
        $hashOrigen = (Get-FileHash -LiteralPath (Join-Path $Raiz "src\SICAFIN.Infraestructura.Datos\Consultas\$sqlNombre") -Algorithm SHA256).Hash
        if ($hashPublicado -ne $hashOrigen) {
            throw "Desfase de integridad SHA-256 en $sqlNombre publicado."
        }
    }

    if (-not (Test-Path -LiteralPath (Join-Path $Destino 'AVISOS_TERCEROS.txt'))) {
        throw "Falta AVISOS_TERCEROS.txt en la publicación: $Destino."
    }

    $leakedDev = Get-ChildItem -LiteralPath $Destino -Recurse -File -Filter 'launchSettings.json' -ErrorAction SilentlyContinue
    if ($leakedDev) {
        throw "Se detectó launchSettings.json dentro de la publicación Release ($Destino); no debe distribuirse."
    }

    Copy-Item -LiteralPath (Join-Path $Raiz 'docs\LICENCIAS_TERCEROS.md') -Destination $Destino -Force
}

function Resolve-HerramientaIscc {
    param([string]$Explicita)

    if (-not [string]::IsNullOrWhiteSpace($Explicita)) {
        if (-not (Test-Path -LiteralPath $Explicita)) {
            throw "La ruta indicada en -RutaIscc no existe: $Explicita"
        }
        return (Resolve-Path -LiteralPath $Explicita).Path
    }

    $cmd = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    $candidatos = @(
        $(if ($cmd) { $cmd.Source } else { $null }),
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    return ($candidatos | Where-Object { -not [string]::IsNullOrWhiteSpace($_) -and (Test-Path -LiteralPath $_) } | Select-Object -First 1)
}

function Invoke-GeneracionSbom {
    param(
        [Parameter(Mandatory = $true)][string]$Raiz,
        [Parameter(Mandatory = $true)][string]$DirSalida,
        [Parameter(Mandatory = $true)][string]$Version,
        [string]$Explicita
    )

    $exe = $Explicita
    if ([string]::IsNullOrWhiteSpace($exe)) {
        $cmd = Get-Command 'dotnet-CycloneDX' -ErrorAction SilentlyContinue
        if ($cmd) {
            $exe = $cmd.Source
        }
        else {
            $dirTools = Join-Path ([System.IO.Path]::GetTempPath()) 'sicafin-herramientas-sbom-6.3.2'
            $exe = Join-Path $dirTools 'dotnet-CycloneDX.exe'
            if (-not (Test-Path -LiteralPath $exe)) {
                New-Item -ItemType Directory -Force -Path $dirTools | Out-Null
                & dotnet tool install CycloneDX --tool-path $dirTools --version 6.3.2
                if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            }
        }
    }

    $nombreSbom = "sicafin-$Version-sbom.cdx.json"
    & $exe (Join-Path $Raiz 'SICAFIN.slnx') -F Json -dpr -t -o $DirSalida -fn $nombreSbom -sn SICAFIN -sv $Version
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$git = Get-MetadatosGit -Raiz $raiz
if ($ExigirArbolLimpio -and (-not $git.ArbolLimpio)) {
    throw 'ExigirArbolLimpio activo: existen cambios sin confirmar en el repositorio. Confirme antes de empaquetar un release.'
}

$dist = Join-Path $raiz 'dist'
$dirSrv = Join-Path $dist 'servicio-win-x64'
$dirEsc = Join-Path $dist 'escritorio-win-x64'
$dirInst = Join-Path $dist 'instaladores'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$lockfilesSuciosAntes = @(& git -C $raiz status --porcelain -- '*packages.lock.json' 2>$null)
$debeRestaurarLockfiles = ($lockfilesSuciosAntes.Count -eq 0)

# Limpia artefactos previos de la misma versión en dist/ para evitar residuos entre corridas
Get-ChildItem -LiteralPath $dist -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -in 'SHA256SUMS.txt', 'manifest-release.json' -or $_.Name -like "*$Version*" } |
    Remove-Item -Force

$num = ($Version -split '[-+]')[0]
$versionNumerica = "$num.0"
$meta = @(
    "-p:Version=$Version"
    "-p:AssemblyVersion=$versionNumerica"
    "-p:FileVersion=$versionNumerica"
    "-p:SourceRevisionId=$($git.Commit)"
    '-p:IncludeSourceRevisionInInformationalVersion=true'
    '-p:ContinuousIntegrationBuild=true'
    '-p:Deterministic=true'
)

try {
    Write-Host "[empaquetar] Publicando SICAFIN.Servicio v$Version (commit $($git.CommitCorto), win-x64)..." -ForegroundColor Cyan
    Publish-ComponenteWinX64 `
        -Proyecto (Join-Path $raiz 'src\SICAFIN.Servicio\SICAFIN.Servicio.csproj') `
        -Destino $dirSrv `
        -Raiz $raiz `
        -PropiedadesMsBuild $meta `
        -VerificarSqlReportes

    $zipSrv = Join-Path $dist "sicafin-$Version-servicio-win-x64.zip"
    Compress-Archive -Path (Join-Path $dirSrv '*') -DestinationPath $zipSrv -Force

    if ($IncluirEscritorio) {
        Write-Host "[empaquetar] Publicando SICAFIN.Escritorio v$Version (commit $($git.CommitCorto), win-x64)..." -ForegroundColor Cyan
        Publish-ComponenteWinX64 `
            -Proyecto (Join-Path $raiz 'src\SICAFIN.Escritorio\SICAFIN.Escritorio.csproj') `
            -Destino $dirEsc `
            -Raiz $raiz `
            -PropiedadesMsBuild $meta

        $zipEsc = Join-Path $dist "sicafin-$Version-escritorio-win-x64.zip"
        Compress-Archive -Path (Join-Path $dirEsc '*') -DestinationPath $zipEsc -Force
    }

    $scriptLocks = Join-Path $raiz 'scripts\verificar-lockfiles.ps1'
    if (-not (Test-Path -LiteralPath $scriptLocks)) {
        throw "No se encontró el validador obligatorio de lockfiles: $scriptLocks."
    }
    Push-Location -LiteralPath $raiz
    try {
        & $scriptLocks
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    finally {
        Pop-Location
    }
}
finally {
    if ($debeRestaurarLockfiles) {
        $locks = @(& git -C $raiz ls-files '*packages.lock.json' 2>$null)
        if ($locks.Count -gt 0) {
            & git -C $raiz checkout -- @locks 2>$null
        }
    }
}

$iscc = Resolve-HerramientaIscc -Explicita $RutaIscc
if ($iscc) {
    $flagEsc = if ($IncluirEscritorio) { '1' } else { '0' }
    Write-Host "[empaquetar] Compilando instalador Inno Setup con $iscc..." -ForegroundColor Cyan
    & $iscc `
        "/DAppVersion=$Version" `
        "/DAppVersionNumerica=$versionNumerica" `
        "/DAppCommit=$($git.CommitCorto)" `
        "/DDirServicio=$dirSrv" `
        "/DDirEscritorio=$dirEsc" `
        "/DIncluirEscritorio=$flagEsc" `
        (Join-Path $raiz 'installer\sicafin.iss')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $setupEsperado = Join-Path $dirInst "SICAFIN-Setup-$Version-win-x64.exe"
    if (-not (Test-Path -LiteralPath $setupEsperado)) {
        throw "No se encontró el instalador esperado tras ISCC: $setupEsperado"
    }
    Copy-Item -LiteralPath $setupEsperado -Destination (Join-Path $dist (Split-Path -Leaf $setupEsperado)) -Force
}
elseif ($ExigirInstalador) {
    throw 'No se encontró ISCC.exe (Inno Setup 6) para compilar installer\sicafin.iss.'
}
else {
    Write-Warning "ISCC.exe (Inno Setup 6) no detectado en el equipo; se publicaron los binarios en $dist sin generar el .exe instalador."
}

if ($GenerarSbom) {
    Write-Host "[empaquetar] Generando SBOM CycloneDX para v$Version..." -ForegroundColor Cyan
    Invoke-GeneracionSbom -Raiz $raiz -DirSalida $dist -Version $Version -Explicita $RutaCycloneDx
}

$artefactos = @(
    Get-ChildItem -LiteralPath $dist -File |
        Where-Object {
            $_.Name -like "SICAFIN-Setup-$Version-*.exe" -or
            $_.Name -like "sicafin-$Version-*.zip" -or
            $_.Name -eq "sicafin-$Version-sbom.cdx.json"
        } |
        Sort-Object Name
)

$sdkDotnet = (& dotnet --version | Select-Object -First 1).Trim()
$detalleArtefactos = foreach ($archivo in $artefactos) {
    [ordered]@{
        nombre = $archivo.Name
        bytes  = $archivo.Length
        sha256 = (Get-FileHash -LiteralPath $archivo.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
}

$manifiesto = [ordered]@{
    producto        = 'SICAFIN'
    version         = $Version
    versionNumerica = $versionNumerica
    commit          = $git.Commit
    arbolLimpio     = $git.ArbolLimpio
    sdkDotnet       = $sdkDotnet
    fechaUtc        = [DateTimeOffset]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    artefactos      = @($detalleArtefactos)
} | ConvertTo-Json -Depth 4

$utf8SinBom = [System.Text.UTF8Encoding]::new($false)
$rutaManifiesto = Join-Path $dist 'manifest-release.json'
[System.IO.File]::WriteAllText($rutaManifiesto, $manifiesto + "`n", $utf8SinBom)

$todosParaHash = @($artefactos) + @(Get-Item -LiteralPath $rutaManifiesto) | Sort-Object Name
$lineas = foreach ($archivo in $todosParaHash) {
    $h = (Get-FileHash -LiteralPath $archivo.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$h  $($archivo.Name)"
}

$rutaSums = Join-Path $dist 'SHA256SUMS.txt'
[System.IO.File]::WriteAllText($rutaSums, ($lineas -join "`n") + "`n", $utf8SinBom)

Write-Host "[empaquetar] Expediente trazable listo en $dist (commit $($git.CommitCorto))" -ForegroundColor Green
Write-Host "[empaquetar] Manifiesto: $rutaManifiesto" -ForegroundColor Green
Write-Host "[empaquetar] SHA256SUMS: $rutaSums" -ForegroundColor Green
