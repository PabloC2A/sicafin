<#
.SYNOPSIS
    Corre el analisis completo de SonarQube (local, via Docker) sobre SICAFIN:
    build + tests con cobertura (OpenCover) + envio al servidor.

.DESCRIPTION
    Requiere:
      - Docker Desktop corriendo con el contenedor 'sonarqube' levantado
        (ver README de la seccion QA para el comando docker run).
      - Variable de entorno SONAR_TOKEN con el token del proyecto 'SICAFIN'
        (Administration > Security > Users, o desde la pantalla de onboarding
        del proyecto en http://localhost:9000).

.EXAMPLE
    $env:SONAR_TOKEN = "sqp_xxxxx"
    .\scripts\run-sonar-local.ps1
#>

$ErrorActionPreference = "Stop"

if (-not $env:SONAR_TOKEN) {
    Write-Error "Falta la variable de entorno SONAR_TOKEN. Genera un token en http://localhost:9000 (proyecto SICAFIN) y ejecuta: `$env:SONAR_TOKEN = '<token>'"
    exit 1
}

$sonarHost = if ($env:SONAR_HOST_URL) { $env:SONAR_HOST_URL } else { "http://localhost:9000" }
$repoRoot = Split-Path -Parent $PSScriptRoot

Push-Location $repoRoot
try {
    Write-Host "== 1/4 Iniciando sesion de analisis ==" -ForegroundColor Cyan
    dotnet sonarscanner begin `
        /k:"SICAFIN" `
        /d:sonar.token="$env:SONAR_TOKEN" `
        /d:sonar.host.url="$sonarHost" `
        /d:sonar.cs.opencover.reportsPaths="TestResults/**/coverage.opencover.xml" `
        /d:sonar.exclusions="**/Migrations/**,**/bin/**,**/obj/**"

    Write-Host "== 2/4 Compilando solution ==" -ForegroundColor Cyan
    dotnet build SICAFIN.sln

    Write-Host "== 3/4 Corriendo tests con cobertura (OpenCover) ==" -ForegroundColor Cyan
    if (Test-Path "$repoRoot\TestResults") {
        Remove-Item "$repoRoot\TestResults" -Recurse -Force
    }
    dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj `
        --no-restore `
        --settings coverlet.runsettings `
        --collect:"XPlat Code Coverage" `
        --results-directory ./TestResults

    Write-Host "== 4/4 Enviando resultados a SonarQube ==" -ForegroundColor Cyan
    dotnet sonarscanner end /d:sonar.token="$env:SONAR_TOKEN"

    Write-Host "`nListo. Dashboard: $sonarHost/dashboard?id=SICAFIN" -ForegroundColor Green
}
finally {
    Pop-Location
}
