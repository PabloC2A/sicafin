<#
.SYNOPSIS
    Ejecuta SICAFIN.Desktop en entorno de Staging (Preproducción).
.DESCRIPTION
    Usa credenciales de prueba locales para Staging salvo que se proporcionen parámetros.
    Base de datos: %AppData%/Sicafin/sicafin-staging.db
#>
[CmdletBinding()]
param(
    [string] $DbKey = 'sicafin-staging-local-2026',
    [string] $AdminKey = 'admin-staging-local-2026'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

$env:SICAFIN_ENVIRONMENT = 'Staging'
$env:DOTNET_ENVIRONMENT = 'Staging'
$env:SICAFIN_DB_KEY = $DbKey
$env:SICAFIN_ADMIN_KEY = $AdminKey

Write-Host "Iniciando SICAFIN en entorno 'Staging' (BD: sicafin-staging.db)..." -ForegroundColor Yellow
dotnet run --project (Join-Path $repoRoot 'SICAFIN.Desktop') -- --environment Staging
