<#
.SYNOPSIS
    Ejecuta SICAFIN.Desktop en entorno de Desarrollo (Development).
.DESCRIPTION
    Usa fallbacks locales (sin necesidad de configurar claves).
    Base de datos: %AppData%/Sicafin/sicafin.db
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

Write-Host "Iniciando SICAFIN en entorno 'Development'..." -ForegroundColor Green
dotnet run --project (Join-Path $repoRoot 'SICAFIN.Desktop') --launch-profile Development
