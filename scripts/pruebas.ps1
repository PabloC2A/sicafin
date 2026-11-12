<#
.SYNOPSIS
    Ejecuta las pruebas de SICAFIN por tipo. Ver docs/pruebas.md.

.EXAMPLE
    ./scripts/pruebas.ps1                 # rapidas: unidad + arquitectura (segundos)
    ./scripts/pruebas.ps1 integracion
    ./scripts/pruebas.ps1 todas
#>
[CmdletBinding()]
param(
    [ValidateSet('rapidas', 'unidad', 'arquitectura', 'integracion', 'e2e', 'ui', 'todas')]
    [string]$Tipo = 'rapidas',

    # Argumentos adicionales para `dotnet test` (por ejemplo --no-build).
    [Parameter(ValueFromRemainingArguments)]
    [string[]]$Extra
)

$ErrorActionPreference = 'Stop'

# El tipo de una prueba lo define la carpeta (espacio de nombres) donde vive.
$espacios = @{
    unidad       = 'Domain', 'Application'
    arquitectura = , 'Arquitectura'
    integracion  = 'Persistencia', 'Infrastructure', 'Arranque'
    e2e          = , 'E2E'
    ui           = , 'Desktop'
}
$espacios['rapidas'] = $espacios['unidad'] + $espacios['arquitectura']

$proyecto = Join-Path $PSScriptRoot '..' 'SICAFIN.Tests' 'SICAFIN.Tests.csproj'
$argumentos = @('test', $proyecto, '--nologo')

if ($Tipo -ne 'todas') {
    $filtro = ($espacios[$Tipo] | ForEach-Object { "FullyQualifiedName~SICAFIN.Tests.$_." }) -join '|'
    $argumentos += '--filter', $filtro
}

& dotnet @argumentos @Extra
exit $LASTEXITCODE
