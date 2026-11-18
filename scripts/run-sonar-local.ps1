<#
.SYNOPSIS
    Corre el analisis completo de SonarQube (local, via Docker) sobre SICAFIN (.NET 10 / C# 14):
    build no-incremental + tests con cobertura OpenCover + envio + Quality Gate.

.DESCRIPTION
    Requiere:
      - Docker Desktop corriendo con el contenedor 'sonarqube' levantado en http://localhost:9000
        (ver docs/05-qa-y-sonar/README.md).
      - dotnet-sonarscanner instalado globalmente (`dotnet tool install --global dotnet-sonarscanner`).
      - Variable SONAR_TOKEN en la sesion o en el archivo local .env (ignorado por git).

.EXAMPLE
    .\scripts\run-sonar-local.ps1
    .\scripts\run-sonar-local.ps1 -Configuration Debug
    .\scripts\run-sonar-local.ps1 -SkipTests
#>
[CmdletBinding()]
param(
    [string]$ProjectKey = "SICAFIN",

    [string]$HostUrl = "",

    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    # En el repo local con feature.manyfiles / worktrees, JGit de Sonar puede fallar al calcular blame;
    # en CI con checkout limpio (fetch-depth: 0) pasar -EnableScm.
    [switch]$EnableScm,

    [switch]$SkipTests,

    [switch]$NoQualityGateWait
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

function Read-DotEnvValue([string]$FilePath, [string]$KeyName) {
    if (-not (Test-Path -LiteralPath $FilePath)) { return $null }
    foreach ($raw in Get-Content -LiteralPath $FilePath) {
        $line = $raw.Trim()
        if ($line -eq "" -or $line.StartsWith("#")) { continue }
        $eq = $line.IndexOf("=")
        if ($eq -lt 1) { continue }
        $name = $line.Substring(0, $eq).Trim()
        if ($name -eq $KeyName) {
            return $line.Substring($eq + 1).Trim().Trim('"').Trim("'")
        }
    }
    return $null
}

$dotEnvPath = Join-Path $repoRoot ".env"
$token = if ($env:SONAR_TOKEN) { $env:SONAR_TOKEN } else { Read-DotEnvValue -FilePath $dotEnvPath -KeyName "SONAR_TOKEN" }
if ([string]::IsNullOrWhiteSpace($token)) {
    Write-Error "Falta SONAR_TOKEN en el entorno o en .env. Genera un token en http://localhost:9000 (My Account > Security) y define `$env:SONAR_TOKEN o agrega SONAR_TOKEN=... en .env."
    exit 1
}

$sonarHost = if (-not [string]::IsNullOrWhiteSpace($HostUrl)) {
    $HostUrl
} elseif ($env:SONAR_HOST_URL) {
    $env:SONAR_HOST_URL
} else {
    $fromEnv = Read-DotEnvValue -FilePath $dotEnvPath -KeyName "SONAR_HOST_URL"
    if (-not [string]::IsNullOrWhiteSpace($fromEnv)) { $fromEnv } else { "http://localhost:9000" }
}
$sonarHost = $sonarHost.TrimEnd("/")

dotnet sonarscanner /? *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Error "No se encontro dotnet-sonarscanner. Instala con: dotnet tool install --global dotnet-sonarscanner"
    exit 1
}

try {
    $status = Invoke-RestMethod -Uri "$sonarHost/api/system/status" -TimeoutSec 5
    if ($status.status -ne "UP") {
        Write-Error "SonarQube en $sonarHost respondio estado '$($status.status)' (esperado: UP)."
        exit 1
    }
}
catch {
    Write-Error "No hay respuesta de SonarQube en $sonarHost. Verifica el contenedor Docker ('docker start sonarqube'). Detalle: $($_.Exception.Message)"
    exit 1
}

$exclusions = "**/Migrations/**,**/bin/**,**/obj/**,**/*.Designer.cs,**/*.g.cs,.claude/**,.agents/**,TestResults/**,tools/**,**/.env,**/.env.*"
$coverageExclusions = "**/Migrations/**,**/*.Designer.cs,**/*.g.cs,**/Program.cs,**/App.axaml.cs"
$cpdExclusions = "**/Migrations/**,**/*.Designer.cs,**/*.g.cs"
$scmDisabled = if ($EnableScm) { "false" } else { "true" }
$waitQg = if ($NoQualityGateWait) { "false" } else { "true" }

Push-Location $repoRoot
try {
    Write-Host "== 1/4 Iniciando sesion de analisis ($Configuration -> $sonarHost, proyecto $ProjectKey) ==" -ForegroundColor Cyan
    dotnet sonarscanner begin `
        /k:"$ProjectKey" `
        /d:sonar.token="$token" `
        /d:sonar.host.url="$sonarHost" `
        /d:sonar.cs.roslyn.ignoreIssues="true" `
        /d:sonar.cs.analyzeGeneratedCode="false" `
        /d:sonar.cs.opencover.reportsPaths="TestResults/**/coverage.opencover.xml" `
        /d:sonar.exclusions="$exclusions" `
        /d:sonar.coverage.exclusions="$coverageExclusions" `
        /d:sonar.cpd.exclusions="$cpdExclusions" `
        /d:sonar.scm.disabled="$scmDisabled" `
        /d:sonar.qualitygate.wait="$waitQg"
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Falló dotnet sonarscanner begin (exit $LASTEXITCODE)."
        exit $LASTEXITCODE
    }

    Write-Host "== 2/4 Compilando solucion (--no-incremental) ==" -ForegroundColor Cyan
    dotnet build SICAFIN.sln --configuration $Configuration --no-incremental --disable-build-servers --nologo
    if ($LASTEXITCODE -ne 0) {
        # No ejecutar sonarscanner end tras build fallido para no subir un analisis vacio.
        Write-Error "Falló dotnet build (exit $LASTEXITCODE). Analisis cancelado."
        exit $LASTEXITCODE
    }

    if (-not $SkipTests) {
        Write-Host "== 3/4 Corriendo tests por etapas (rapidas, integracion, e2e, ui) con cobertura OpenCover ==" -ForegroundColor Cyan
        if (Test-Path "$repoRoot\TestResults") {
            Remove-Item "$repoRoot\TestResults" -Recurse -Force
        }
        $pruebasScript = Join-Path $PSScriptRoot "pruebas.ps1"
        foreach ($etapa in @("rapidas", "integracion", "e2e", "ui")) {
            Write-Host "  -- Etapa: $etapa --" -ForegroundColor DarkCyan
            & $pruebasScript $etapa --configuration $Configuration --no-build --no-restore `
                --settings coverlet.runsettings --collect:"XPlat Code Coverage" `
                --results-directory ./TestResults --blame-hang-timeout 3m --blame-hang-dump-type none
            if ($LASTEXITCODE -ne 0) {
                Write-Error "Fallaron las pruebas en la etapa '$etapa' (exit $LASTEXITCODE). Analisis cancelado."
                exit $LASTEXITCODE
            }
        }

        $openCover = Get-ChildItem -Path "$repoRoot\TestResults" -Recurse -Filter "coverage.opencover.xml" -ErrorAction SilentlyContinue
        if (-not $openCover) {
            Write-Warning "No se encontro coverage.opencover.xml en TestResults/; revisa coverlet.runsettings."
        }
    }
    else {
        Write-Host "== 3/4 Tests omitidos (-SkipTests); se reutilizara OpenCover existente si aplica ==" -ForegroundColor Yellow
    }

    Write-Host "== 4/4 Enviando resultados a SonarQube ==" -ForegroundColor Cyan
    dotnet sonarscanner end /d:sonar.token="$token"
    if ($LASTEXITCODE -ne 0) {
        Write-Error "SonarQube finalizo con errores o Quality Gate en rojo (exit $LASTEXITCODE)."
        exit $LASTEXITCODE
    }

    Write-Host "`nListo. Dashboard: $sonarHost/dashboard?id=$ProjectKey" -ForegroundColor Green
}
finally {
    Pop-Location
}
