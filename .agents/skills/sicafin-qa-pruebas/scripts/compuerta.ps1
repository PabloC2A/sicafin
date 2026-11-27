[CmdletBinding()]
param(
    [switch]$SoloRapido,
    [switch]$ConCobertura,
    [string]$FiltroTrait = "",
    [switch]$ConservarResultados
)

$ErrorActionPreference = 'Stop'

function Resolver-RaizRepositorio {
    $actual = $PSScriptRoot
    while (-not [string]::IsNullOrWhiteSpace($actual)) {
        if (Test-Path -LiteralPath (Join-Path $actual 'SICAFIN.slnx')) {
            return $actual
        }
        $padre = Split-Path -Path $actual -Parent
        if ($padre -eq $actual) {
            break
        }
        $actual = $padre
    }

    throw "No se encontro SICAFIN.slnx desde '$PSScriptRoot'."
}

function Invoke-Comando {
    param(
        [Parameter(Mandatory = $true)][string]$Nombre,
        [Parameter(Mandatory = $true)][string]$Ejecutable,
        [Parameter(Mandatory = $true)][string[]]$Argumentos
    )

    Write-Host "==> $Nombre"
    & $Ejecutable @Argumentos | Out-Host
    $codigo = [int]$LASTEXITCODE
    if ($codigo -ne 0) {
        [Console]::Error.WriteLine("[ERROR] '$Nombre' finalizo con codigo $codigo.")
    }
    return $codigo
}

function Limpiar-Resultados {
    param([Parameter(Mandatory = $true)][string]$Raiz)

    $rutas = @(
        (Join-Path $Raiz 'TestResults'),
        (Join-Path $Raiz 'tests\SICAFIN.Pruebas\TestResults')
    )
    foreach ($ruta in $rutas) {
        if (Test-Path -LiteralPath $ruta) {
            Remove-Item -LiteralPath $ruta -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

function Ejecutar-Compuerta {
    $raiz = Resolver-RaizRepositorio
    $env:DOTNET_NOLOGO = '1'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'
    $env:AVALONIA_TELEMETRY_OPTOUT = '1'

    $codigoSalida = 0
    Push-Location -LiteralPath $raiz

    try {
        $codigoSalida = Invoke-Comando -Nombre 'dotnet restore --locked-mode' -Ejecutable 'dotnet' -Argumentos @('restore', 'SICAFIN.slnx', '--locked-mode')
        if ($codigoSalida -ne 0) { return $codigoSalida }

        $codigoSalida = Invoke-Comando -Nombre 'dotnet format --verify-no-changes' -Ejecutable 'dotnet' -Argumentos @('format', 'SICAFIN.slnx', '--verify-no-changes', '--no-restore')
        if ($codigoSalida -ne 0) { return $codigoSalida }

        $codigoSalida = Invoke-Comando -Nombre 'dotnet build Release -warnaserror' -Ejecutable 'dotnet' -Argumentos @('build', 'SICAFIN.slnx', '--configuration', 'Release', '--no-restore', '-warnaserror')
        if ($codigoSalida -ne 0) { return $codigoSalida }

        $argsTest = @('test', '--project', 'tests/SICAFIN.Pruebas', '--configuration', 'Release', '--no-build')
        if (-not [string]::IsNullOrWhiteSpace($FiltroTrait)) {
            $argsTest += @('--', '--filter-trait', $FiltroTrait)
        }

        if ($ConCobertura) {
            $dirResultados = Join-Path $raiz 'TestResults'
            $dirHerramientas = Join-Path $dirResultados 'herramientas'
            New-Item -ItemType Directory -Force -Path $dirHerramientas | Out-Null

            $cmdCobertura = Get-Command 'dotnet-coverage' -ErrorAction SilentlyContinue
            if ($null -ne $cmdCobertura) {
                $exeCobertura = $cmdCobertura.Source
            }
            else {
                $exeCobertura = Join-Path $dirHerramientas 'dotnet-coverage.exe'
                if (-not (Test-Path -LiteralPath $exeCobertura)) {
                    $codigoSalida = Invoke-Comando -Nombre 'Instalar dotnet-coverage 18.12.0' -Ejecutable 'dotnet' -Argumentos @('tool', 'install', 'dotnet-coverage', '--tool-path', $dirHerramientas, '--version', '18.12.0')
                    if ($codigoSalida -ne 0) { return $codigoSalida }
                }
            }

            $archivoConfig = Join-Path $dirResultados 'cobertura.settings.xml'
            $archivoCobertura = Join-Path $dirResultados 'coverage.cobertura.xml'
            $configXml = @'
<?xml version="1.0" encoding="utf-8"?>
<Configuration>
  <CodeCoverage>
    <ModulePaths>
      <Include>
        <ModulePath>.*\\SICAFIN\.[^\\]+\.dll$</ModulePath>
      </Include>
      <Exclude>
        <ModulePath>.*\\SICAFIN\.Pruebas\.dll$</ModulePath>
      </Exclude>
    </ModulePaths>
    <Functions>
      <Exclude>
        <Function>^CompiledAvaloniaXaml\..*</Function>
        <Function>^NamespaceInfo:.*</Function>
        <Function>.*[\x01-\x1F].*</Function>
        <Function>.*________________.*</Function>
      </Exclude>
    </Functions>
    <Sources>
      <Exclude>
        <Source>.*\.axaml$</Source>
        <Source>.*\.g\.cs$</Source>
      </Exclude>
    </Sources>
  </CodeCoverage>
</Configuration>
'@
            $utf8SinBom = New-Object System.Text.UTF8Encoding($false)
            [System.IO.File]::WriteAllText($archivoConfig, $configXml, $utf8SinBom)

            $argsCobertura = @('collect', '--nologo', '-s', $archivoConfig, '-f', 'cobertura', '-o', $archivoCobertura, '--', 'dotnet') + $argsTest
            $codigoSalida = Invoke-Comando -Nombre 'dotnet-coverage + dotnet test' -Ejecutable $exeCobertura -Argumentos $argsCobertura

            if (Test-Path -LiteralPath $archivoCobertura) {
                [xml]$xml = Get-Content -LiteralPath $archivoCobertura -Encoding UTF8
                $cov = $xml.coverage
                $inv = [System.Globalization.CultureInfo]::InvariantCulture
                $pctLineas = ([double]::Parse($cov.'line-rate', $inv) * 100).ToString('F2', $inv)
                $pctRamas = ([double]::Parse($cov.'branch-rate', $inv) * 100).ToString('F2', $inv)
                Write-Host ("Cobertura: lineas {0}% ({1}/{2}), ramas {3}% ({4}/{5})" -f $pctLineas, $cov.'lines-covered', $cov.'lines-valid', $pctRamas, $cov.'branches-covered', $cov.'branches-valid')
            }

            if ($codigoSalida -ne 0) { return $codigoSalida }
        }
        else {
            $codigoSalida = Invoke-Comando -Nombre 'dotnet test Release' -Ejecutable 'dotnet' -Argumentos $argsTest
            if ($codigoSalida -ne 0) { return $codigoSalida }
        }

        if (-not $SoloRapido) {
            $codigoSalida = Invoke-Comando -Nombre 'SQLite verificar_entrega.py' -Ejecutable 'python' -Argumentos @('-I', '-X', 'utf8', 'database/sqlite/pruebas/verificar_entrega.py')
            if ($codigoSalida -ne 0) { return $codigoSalida }

            $codigoSalida = Invoke-Comando -Nombre 'SQLite probar_esquema.py' -Ejecutable 'python' -Argumentos @('-I', '-X', 'utf8', 'database/sqlite/pruebas/probar_esquema.py')
            if ($codigoSalida -ne 0) { return $codigoSalida }
        }

        Write-Host 'Compuerta completada con exito.'
        return 0
    }
    finally {
        if (-not $ConservarResultados) {
            Limpiar-Resultados -Raiz $raiz
        }
        Pop-Location
    }
}

$resultadoCompuerta = Ejecutar-Compuerta
exit $resultadoCompuerta
