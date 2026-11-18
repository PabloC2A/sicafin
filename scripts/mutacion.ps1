<#
.SYNOPSIS
    Ejecuta pruebas de mutación con Stryker.NET sobre las capas de mayor retorno (Domain y Application).

.EXAMPLE
    ./scripts/mutacion.ps1 domain
    ./scripts/mutacion.ps1 application -Completa
    ./scripts/mutacion.ps1 todas -Desde HEAD~1
    ./scripts/mutacion.ps1 domain -Mutate "**/ExpresionCron.cs" -Filtro "FullyQualifiedName~ExpresionCronTests"
#>
[CmdletBinding()]
param(
    [ValidateSet('domain', 'application', 'todas')]
    [string]$Capa = 'todas',

    [switch]$Completa,

    [string]$Desde = 'HEAD~1',

    [string]$Mutate,

    [string]$Filtro
)

$ErrorActionPreference = 'Stop'

$raiz = Resolve-Path (Join-Path $PSScriptRoot '..')
$carpetaPruebas = Join-Path $raiz 'SICAFIN.Tests'

$mapa = @{
    domain      = @{ Config = 'stryker-domain.json'; Carpeta = 'SICAFIN.Domain'; Salida = 'StrykerOutput/Domain' }
    application = @{ Config = 'stryker-application.json'; Carpeta = 'SICAFIN.Application'; Salida = 'StrykerOutput/Application' }
}

$objetivos = if ($Capa -eq 'todas') { @('domain', 'application') } else { @($Capa) }

$sha = $null
if (-not $Completa -and -not $Mutate) {
    $resuelto = (git -C $raiz rev-parse $Desde 2>$null)
    if (-not $resuelto) {
        throw "No se pudo resolver la referencia git '$Desde' para --since."
    }
    $sha = $resuelto.Trim()
}

Push-Location $carpetaPruebas
try {
    foreach ($nombre in $objetivos) {
        $info = $mapa[$nombre]
        $strykerArgs = @('stryker', '-f', $info.Config, '--output', $info.Salida)

        if ($Mutate) {
            $strykerArgs += '--mutate', $Mutate
        }
        elseif (-not $Completa) {
            $cambios = @(git -C $raiz diff --name-only $sha HEAD -- $info.Carpeta |
                Where-Object { $_ -like '*.cs' })
            if ($cambios.Count -eq 0) {
                Write-Host "Sin cambios .cs en $($info.Carpeta) respecto a $Desde ($sha); omitiendo."
                continue
            }
            $strykerArgs += "--since:$sha"
        }

        if ($Filtro) {
            $strykerArgs += '--test-case-filter', $Filtro
        }

        New-Item -ItemType Directory -Path $info.Salida -Force | Out-Null

        Write-Host "Ejecutando Stryker ($nombre)..."
        & dotnet @strykerArgs
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
}
finally {
    Pop-Location
}
