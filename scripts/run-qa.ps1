<#
.SYNOPSIS
    Ejecuta SICAFIN.Desktop en entorno de QA (Aseguramiento de Calidad).
.DESCRIPTION
    Usa credenciales de prueba locales para QA salvo que se proporcionen parámetros.
    Base de datos: %AppData%/Sicafin/sicafin-qa.db
#>
[CmdletBinding()]
param(
    [string] $DbKey = 'sicafin-qa-local-2026',
    [string] $AdminKey = 'admin-qa-local-2026'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

$env:SICAFIN_ENVIRONMENT = 'QA'
$env:DOTNET_ENVIRONMENT = 'QA'
$env:SICAFIN_DB_KEY = $DbKey
$env:SICAFIN_ADMIN_KEY = $AdminKey

Write-Host "Iniciando SICAFIN en entorno 'QA' (BD: sicafin-qa.db)..." -ForegroundColor Cyan
dotnet run --project (Join-Path $repoRoot 'SICAFIN.Desktop') -- --environment QA
