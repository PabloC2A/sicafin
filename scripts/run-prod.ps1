<#
.SYNOPSIS
    Ejecuta SICAFIN.Desktop en entorno de Producción (Production).
.DESCRIPTION
    Verifica que SICAFIN_DB_KEY esté configurada antes de iniciar para fail-fast con mensaje claro.
    Base de datos: %AppData%/Sicafin/sicafin.db
#>
[CmdletBinding()]
param(
    [string] $DbKey,
    [string] $AdminKey
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

if (-not [string]::IsNullOrWhiteSpace($DbKey)) {
    $env:SICAFIN_DB_KEY = $DbKey
}

if (-not [string]::IsNullOrWhiteSpace($AdminKey)) {
    $env:SICAFIN_ADMIN_KEY = $AdminKey
}

$env:SICAFIN_ENVIRONMENT = 'Production'
$env:DOTNET_ENVIRONMENT = 'Production'

if ([string]::IsNullOrWhiteSpace($env:SICAFIN_DB_KEY) -or $env:SICAFIN_DB_KEY.Trim().Length -lt 8) {
    Write-Error "SICAFIN_DB_KEY es obligatoria para Production y debe tener al menos 8 caracteres. Pasa -DbKey 'clave' o define la variable de entorno."
    exit 1
}

Write-Host "Iniciando SICAFIN en entorno 'Production'..." -ForegroundColor Red
dotnet run --project (Join-Path $repoRoot 'SICAFIN.Desktop') -- --environment Production
