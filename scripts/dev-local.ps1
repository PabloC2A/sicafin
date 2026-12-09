<#
.SYNOPSIS
    Arranca SICAFIN.Servicio en modo de desarrollo local aislado (Windows).
.DESCRIPTION
    Prepara una copia aislada de database/sqlite/caja-inicial.db en %LOCALAPPDATA%\SICAFIN\dev\caja.db
    (sin mutar jamas la base versionada del repositorio), asegura un certificado TLS autofirmado de
    desarrollo en Cert:\CurrentUser\My con SAN localhost/127.0.0.1 (ADR-032) y ejecuta SICAFIN.Servicio
    en https://127.0.0.1:<Puerto> con HTTP/2.
#>
[CmdletBinding()]
param(
    [ValidateRange(1024, 65535)]
    [int]$Puerto = 5443,

    [switch]$ReiniciarBase,

    [switch]$SoloPreparar
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$raizRepo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$baseSemilla = Join-Path $raizRepo 'database\sqlite\caja-inicial.db'
if (-not (Test-Path -LiteralPath $baseSemilla)) {
    throw "No se encontró la base semilla en $baseSemilla."
}

$dirDev = Join-Path $env:LOCALAPPDATA 'SICAFIN\dev'
$rutaBaseDev = Join-Path $dirDev 'caja.db'
New-Item -ItemType Directory -Force -Path $dirDev | Out-Null

if ($ReiniciarBase -or -not (Test-Path -LiteralPath $rutaBaseDev)) {
    Copy-Item -LiteralPath $baseSemilla -Destination $rutaBaseDev -Force
    Write-Host "[dev-local] Base de desarrollo preparada en: $rutaBaseDev" -ForegroundColor Cyan
}

$nombreCert = 'SICAFIN Dev Local'
$cert = Get-ChildItem -Path 'Cert:\CurrentUser\My' |
    Where-Object { $_.FriendlyName -eq $nombreCert -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date).AddDays(7) } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1

if ($null -eq $cert) {
    $cert = New-SelfSignedCertificate `
        -Subject 'CN=localhost' `
        -DnsName 'localhost', '127.0.0.1' `
        -FriendlyName $nombreCert `
        -CertStoreLocation 'Cert:\CurrentUser\My' `
        -KeyAlgorithm RSA `
        -KeyLength 2048 `
        -HashAlgorithm SHA256 `
        -NotAfter (Get-Date).AddYears(1) `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.1')
    Write-Host "[dev-local] Certificado TLS de desarrollo creado en Cert:\CurrentUser\My ($($cert.Thumbprint))" -ForegroundColor Cyan
}

$argumentos = @(
    '--environment=Development'
    "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:$Puerto"
    '--Kestrel:Endpoints:GrpcTls:Protocols=Http2'
    "--Servidor:Certificado:HuellaAlmacen=$($cert.Thumbprint)"
    '--Servidor:Certificado:UbicacionAlmacen=CurrentUser'
    "--Datos:RutaBase=$rutaBaseDev"
    '--Datos:Proteccion=Ninguna'
)

Write-Host "[dev-local] Endpoint gRPC TLS: https://127.0.0.1:$Puerto" -ForegroundColor Green
Write-Host "[dev-local] Base local:        $rutaBaseDev" -ForegroundColor Green
Write-Host "[dev-local] Huella TLS:        $($cert.Thumbprint)" -ForegroundColor Green

if ($SoloPreparar) {
    exit 0
}

$proyectoServicio = Join-Path $raizRepo 'src\SICAFIN.Servicio\SICAFIN.Servicio.csproj'
& dotnet run --project $proyectoServicio -- @argumentos
exit $LASTEXITCODE
