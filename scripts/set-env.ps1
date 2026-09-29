<#
.SYNOPSIS
    Define las variables de entorno de SICAFIN solo para la sesión de PowerShell actual.

.DESCRIPTION
    - Por defecto: Development (sin SICAFIN_DB_KEY ni SICAFIN_ADMIN_KEY; fallbacks locales).
    - -Environment QA|Staging|Production: exige -DbKey (>=8) y, si se aprovisiona admin, -AdminKey.
    - -FromEnvFile: carga el archivo .env de la raíz del repo (clave=valor, # = comentario).
    - No persiste a nivel de usuario/_SO: al cerrar la terminal se limpian.

.EXAMPLE
    .\scripts\set-env.ps1
    .\scripts\set-env.ps1 -Environment QA -DbKey 'clave-qa-local-2026' -AdminKey 'admin-qa-local-2026'
    .\scripts\set-env.ps1 -FromEnvFile
#>
[CmdletBinding()]
param(
    [ValidateSet('Development', 'QA', 'Staging', 'Production')]
    [string] $Environment = 'Development',

    [string] $DbKey,

    [string] $AdminKey,

    [string] $EnvFile,

    [switch] $FromEnvFile
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

function Set-SicafinEnv([string] $Name, [string] $Value) {
    if ([string]::IsNullOrWhiteSpace($Value)) {
        Remove-Item -Path "Env:$Name" -ErrorAction SilentlyContinue
    }
    else {
        Set-Item -Path "Env:$Name" -Value $Value
    }
}

if ($FromEnvFile -or -not [string]::IsNullOrWhiteSpace($EnvFile)) {
    $archivoObjetivo = if (-not [string]::IsNullOrWhiteSpace($EnvFile)) { $EnvFile } else { '.env' }
    $envFile = if ([System.IO.Path]::IsPathRooted($archivoObjetivo)) { $archivoObjetivo } else { Join-Path $repoRoot $archivoObjetivo }

    if (-not (Test-Path -LiteralPath $envFile)) {
        Write-Error "No existe $envFile. Copia una plantilla .env.*.example a .env o especifica un archivo existente con -EnvFile."
        exit 1
    }

    Get-Content -LiteralPath $envFile | ForEach-Object {
        $line = $_.Trim()
        if ($line -eq '' -or $line.StartsWith('#')) { return }
        $eq = $line.IndexOf('=')
        if ($eq -lt 1) { return }
        $name = $line.Substring(0, $eq).Trim()
        $value = $line.Substring($eq + 1).Trim().Trim('"').Trim("'")
        Set-SicafinEnv -Name $name -Value $value
    }

    Write-Host "Variables cargadas desde $envFile" -ForegroundColor Green
    Get-ChildItem Env: | Where-Object { $_.Name -like 'SICAFIN_*' -or $_.Name -like 'DOTNET_ENVIRONMENT' -or $_.Name -like 'SONAR_*' } |
        Sort-Object Name | Format-Table -AutoSize
    return
}

Set-SicafinEnv -Name 'SICAFIN_ENVIRONMENT' -Value $Environment
# Limpia el alias genérico .NET para no pisar SICAFIN_ENVIRONMENT por accidente
Set-SicafinEnv -Name 'DOTNET_ENVIRONMENT' -Value $Environment

if ($Environment -eq 'Development') {
    # Fallbacks locales: ClaveRespaldoDesarrollo + admin123 (solo Development)
    Set-SicafinEnv -Name 'SICAFIN_DB_KEY' -Value $DbKey
    Set-SicafinEnv -Name 'SICAFIN_ADMIN_KEY' -Value $AdminKey
}
else {
    if ([string]::IsNullOrWhiteSpace($DbKey)) {
        Write-Error "Entorno '$Environment' exige -DbKey (>=8 caracteres). En Development no hace falta."
        exit 1
    }
    if ($DbKey.Trim().Length -lt 8) {
        Write-Error 'El valor de -DbKey debe tener al menos 8 caracteres.'
        exit 1
    }
    Set-SicafinEnv -Name 'SICAFIN_DB_KEY' -Value $DbKey.Trim()

    if (-not [string]::IsNullOrWhiteSpace($AdminKey)) {
        if ($AdminKey.Trim().Length -lt 8) {
            Write-Error 'El valor de -AdminKey debe tener al menos 8 caracteres.'
            exit 1
        }
        Set-SicafinEnv -Name 'SICAFIN_ADMIN_KEY' -Value $AdminKey.Trim()
    }
    else {
        Write-Warning "SICAFIN_ADMIN_KEY no definida: solo es obligatoria si aún no existe el usuario admin en la BD de '$Environment'."
    }
}

Write-Host "SICAFIN_ENVIRONMENT = $Environment (sesión actual)" -ForegroundColor Green
Write-Host "SICAFIN_DB_KEY      = $(if ($env:SICAFIN_DB_KEY) { '(definida)' } else { '(no definida; Development usa fallback local)' })"
Write-Host "SICAFIN_ADMIN_KEY   = $(if ($env:SICAFIN_ADMIN_KEY) { '(definida)' } else { '(no definida)' })"
Write-Host ''
Write-Host 'Arranque:' -ForegroundColor Cyan
Write-Host "  dotnet run --project SICAFIN.Desktop -- --environment $Environment"
