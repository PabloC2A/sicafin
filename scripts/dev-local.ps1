<#
.SYNOPSIS
    Prepara y arranca SICAFIN.Servicio en desarrollo local aislado (Windows) y genera escritorio.json.
.DESCRIPTION
    1) Crea o reutiliza una CA local de desarrollo (SICAFIN Dev Local CA) y un certificado TLS de
       servidor con SAN DNS=localhost e IP=127.0.0.1 en Cert:\CurrentUser\My.
    2) Exporta el certificado público de la CA a %LOCALAPPDATA%\SICAFIN\dev\sicafin-dev-ca.cer y
       calcula su huella SPKI SHA-256 mediante SICAFIN.Servicio.
    3) Protege con DPAPI CurrentUser una clave local en %LOCALAPPDATA%\SICAFIN\dev\clave-dev.dpapi,
       inicializa %LOCALAPPDATA%\SICAFIN\dev\caja.db cifrada con SQLite3MC desde el esquema embebido,
       (sin mutar jamás la semilla versionada) y crea un usuario administrador inicial humano si aún no existe.
    4) Escribe %LOCALAPPDATA%\SICAFIN\dev\escritorio.json (leído en desarrollo vía
       Properties\launchSettings.json -> SICAFIN_ESCRITORIO_CONFIG, sin ensuciar bin\).
    5) Ejecuta SICAFIN.Servicio en https://127.0.0.1:<Puerto> con HTTP/2.
#>
[CmdletBinding()]
param(
    [ValidateRange(1024, 65535)]
    [int]$Puerto = 5443,

    [ValidateNotNullOrEmpty()]
    [string]$UsuarioAdmin = 'admin.dev',

    [switch]$ReiniciarBase,

    [switch]$RenovarCertificados,

    [switch]$SoloPreparar
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Test-CertificadoTieneSanDnsEIp {
    param([Parameter(Mandatory = $true)][System.Security.Cryptography.X509Certificates.X509Certificate2]$Certificado)

    $ext = $Certificado.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.17' } | Select-Object -First 1
    if ($null -eq $ext) {
        return $false
    }

    $datos = $ext.RawData
    if ($null -eq $datos -or $datos.Length -lt 4 -or $datos[0] -ne 0x30) {
        return $false
    }

    # Recorre la secuencia ASN.1 DER de GeneralNames: 0x82 = dNSName, 0x87 = iPAddress.
    $idx = 1
    $lenByte = $datos[$idx]
    $idx++
    if (($lenByte -band 0x80) -ne 0) {
        $idx += ($lenByte -band 0x7F)
    }

    $tieneDns = $false
    $tieneIp = $false
    while ($idx -lt $datos.Length) {
        $tag = $datos[$idx]
        $idx++
        if ($idx -ge $datos.Length) { break }
        $l = $datos[$idx]
        $idx++
        if (($l -band 0x80) -ne 0) {
            $numBytes = $l -band 0x7F
            $l = 0
            for ($k = 0; $k -lt $numBytes -and $idx -lt $datos.Length; $k++) {
                $l = ($l -shl 8) -bor $datos[$idx]
                $idx++
            }
        }
        if ($tag -eq 0x82 -and $l -gt 0) { $tieneDns = $true }
        if ($tag -eq 0x87 -and $l -gt 0) { $tieneIp = $true }
        $idx += $l
    }

    return ($tieneDns -and $tieneIp)
}

function Test-CabeceraTextoPlanoSqlite {
    param([Parameter(Mandatory = $true)][string]$Ruta)

    if (-not (Test-Path -LiteralPath $Ruta)) {
        return $false
    }

    $firma = [System.Text.Encoding]::ASCII.GetBytes("SQLite format 3`0")
    $fs = [System.IO.File]::OpenRead($Ruta)
    try {
        if ($fs.Length -lt $firma.Length) {
            return $false
        }
        $buf = New-Object byte[] $firma.Length
        [void]$fs.Read($buf, 0, $buf.Length)
        for ($i = 0; $i -lt $firma.Length; $i++) {
            if ($buf[$i] -ne $firma[$i]) { return $false }
        }
        return $true
    }
    finally {
        $fs.Dispose()
    }
}

function Protect-TextoDpapiCurrentUser {
    param(
        [Parameter(Mandatory = $true)][string]$Texto,
        [Parameter(Mandatory = $true)][string]$DirBinServicio
    )

    if ($null -eq ([type]::GetType('System.Security.Cryptography.ProtectedData, System.Security'))) {
        try {
            Add-Type -AssemblyName System.Security -ErrorAction Stop
        }
        catch {
            $dll = Join-Path $DirBinServicio 'System.Security.Cryptography.ProtectedData.dll'
            if (Test-Path -LiteralPath $dll) {
                Add-Type -Path $dll
            }
            else {
                throw "No se pudo cargar ProtectedData para custodiar la clave local con DPAPI."
            }
        }
    }

    $bytes = [System.Text.Encoding]::UTF8.GetBytes($Texto)
    $protegida = [System.Security.Cryptography.ProtectedData]::Protect(
        $bytes,
        $null,
        [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    return [Convert]::ToBase64String($protegida)
}

$raizRepo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

$proyectoServicio = Join-Path $raizRepo 'src\SICAFIN.Servicio\SICAFIN.Servicio.csproj'
$dirBinServicio = Join-Path $raizRepo 'src\SICAFIN.Servicio\bin\Debug\net10.0'
$exeServicio = Join-Path $dirBinServicio 'SICAFIN.Servicio.exe'

Write-Host '[dev-local] Compilando SICAFIN.Servicio (Debug)...' -ForegroundColor Cyan
& dotnet build $proyectoServicio --configuration Debug --nologo -v minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$dirDev = Join-Path $env:LOCALAPPDATA 'SICAFIN\dev'
$rutaBaseDev = Join-Path $dirDev 'caja.db'
$rutaClaveDpapi = Join-Path $dirDev 'clave-dev.dpapi'
$rutaCaPublica = Join-Path $dirDev 'sicafin-dev-ca.cer'
New-Item -ItemType Directory -Force -Path $dirDev | Out-Null

# 1. CA interna local de desarrollo + certificado servidor con SAN DNS=localhost e IP=127.0.0.1
$nombreCa = 'SICAFIN Dev Local CA'
$nombreHoja = 'SICAFIN Dev Local'

$certCa = $null
$certHoja = $null
if (-not $RenovarCertificados) {
    $certCa = Get-ChildItem -Path 'Cert:\CurrentUser\My' |
        Where-Object { $_.FriendlyName -eq $nombreCa -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date).AddDays(7) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($null -ne $certCa) {
        $certHoja = Get-ChildItem -Path 'Cert:\CurrentUser\My' |
            Where-Object {
                $_.FriendlyName -eq $nombreHoja -and
                $_.HasPrivateKey -and
                $_.NotAfter -gt (Get-Date).AddDays(7) -and
                $_.Issuer -eq $certCa.Subject -and
                (Test-CertificadoTieneSanDnsEIp -Certificado $_)
            } |
            Sort-Object NotAfter -Descending |
            Select-Object -First 1
    }
}

if ($null -eq $certCa -or $null -eq $certHoja) {
    $certCa = New-SelfSignedCertificate `
        -Subject 'CN=SICAFIN CA Desarrollo Local' `
        -FriendlyName $nombreCa `
        -CertStoreLocation 'Cert:\CurrentUser\My' `
        -KeyAlgorithm RSA `
        -KeyLength 2048 `
        -HashAlgorithm SHA256 `
        -KeyUsage CertSign, CRLSign, DigitalSignature `
        -KeyExportPolicy NonExportable `
        -NotAfter (Get-Date).AddYears(2) `
        -TextExtension @('2.5.29.19={critical}{text}ca=true&pathlength=0')

    $certHoja = New-SelfSignedCertificate `
        -Subject 'CN=localhost' `
        -FriendlyName $nombreHoja `
        -Signer $certCa `
        -CertStoreLocation 'Cert:\CurrentUser\My' `
        -KeyAlgorithm RSA `
        -KeyLength 2048 `
        -HashAlgorithm SHA256 `
        -KeyUsage DigitalSignature, KeyEncipherment `
        -NotAfter (Get-Date).AddYears(1) `
        -TextExtension @(
            '2.5.29.37={text}1.3.6.1.5.5.7.3.1',
            '2.5.29.17={text}dns=localhost&ipaddress=127.0.0.1'
        )

    Write-Host "[dev-local] Cadena TLS de desarrollo creada (CA: $($certCa.Thumbprint) | Hoja: $($certHoja.Thumbprint))" -ForegroundColor Cyan
}

[System.IO.File]::WriteAllBytes($rutaCaPublica, $certCa.RawData)

$huellaSpki = (& $exeServicio --huella-spki "--Certificado=$rutaCaPublica" | Select-Object -Last 1).Trim()
if ($LASTEXITCODE -ne 0 -or $huellaSpki.Length -ne 64) {
    throw "No se pudo calcular la huella SPKI SHA-256 del certificado CA local."
}

# 2. Clave local de desarrollo custodiada con DPAPI CurrentUser + base cifrada SQLite3MC
if ($ReiniciarBase -or -not (Test-Path -LiteralPath $rutaClaveDpapi)) {
    $bytesClave = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytesClave) } finally { $rng.Dispose() }
    $claveHex = [System.BitConverter]::ToString($bytesClave).Replace('-', '').ToLowerInvariant()
    $claveProtegida = Protect-TextoDpapiCurrentUser -Texto $claveHex -DirBinServicio $dirBinServicio
    [System.IO.File]::WriteAllText($rutaClaveDpapi, $claveProtegida, [System.Text.UTF8Encoding]::new($false))
}
$claveBaseDpapi = (Get-Content -LiteralPath $rutaClaveDpapi -Raw -Encoding UTF8).Trim()

$necesitaCifrar = $ReiniciarBase -or (-not (Test-Path -LiteralPath $rutaBaseDev)) -or (Test-CabeceraTextoPlanoSqlite -Ruta $rutaBaseDev)
if ($necesitaCifrar) {
    foreach ($sufijo in @('', '-wal', '-shm', '.sicafin.lease')) {
        $objetivo = "$rutaBaseDev$sufijo"
        if (Test-Path -LiteralPath $objetivo) {
            Remove-Item -LiteralPath $objetivo -Force
        }
    }

    & $exeServicio --inicializar-base `
        "--Datos:RutaBase=$rutaBaseDev" `
        "--Datos:ClaveBase=$claveBaseDpapi" `
        '--Datos:Proteccion=Dpapi'
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "[dev-local] Base cifrada SQLite3MC lista en: $rutaBaseDev" -ForegroundColor Cyan
}
else {
    & $exeServicio --migrar-base `
        '--environment=Development' `
        "--Datos:RutaBase=$rutaBaseDev" `
        "--Datos:ClaveBase=$claveBaseDpapi" `
        '--Datos:Proteccion=Dpapi'
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

# 2b. Aprovisionar administrador inicial humano (un solo uso si la base aún no tiene usuarios humanos)
$bytesClaveAdmin = New-Object byte[] 8
$rngAdmin = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rngAdmin.GetBytes($bytesClaveAdmin) } finally { $rngAdmin.Dispose() }
$claveAdminGenerada = 'Dev!' + [System.BitConverter]::ToString($bytesClaveAdmin).Replace('-', '').ToLowerInvariant()

$salidaAdmin = @($claveAdminGenerada | & $exeServicio --crear-administrador-inicial --OmitirSiYaExiste --OperadorIntegral `
    '--environment=Development' `
    "--Datos:RutaBase=$rutaBaseDev" `
    "--Datos:ClaveBase=$claveBaseDpapi" `
    '--Datos:Proteccion=Dpapi' `
    "--Usuario=$UsuarioAdmin" `
    '--TipoIdentificacion=P' `
    '--Identificacion=DEV-ADMIN-01' `
    '--Nombres=Administrador' `
    '--Apellidos=Desarrollo Local' `
    '--FechaNacimiento=1990-01-01' `
    '--Genero=NO_ESPECIFICA' `
    '--EstadoCivil=SOLTERO' `
    '--Nacionalidad=ECUATORIANA' `
    '--PaisNacimiento=ECU' `
    '--NivelInstruccion=SUPERIOR' `
    '--ActividadSujeto=ADMINISTRACION' `
    '--ActividadEconomica=ACTIVIDADES_FINANCIERAS' `
    '--IngresoMensualCentavos=0' `
    '--EnRegistroEmprendimiento=false' `
    '--EsPep=false')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$textoSalidaAdmin = ($salidaAdmin -join "`n")
$adminRecienCreado = ($textoSalidaAdmin -like '*creado con rol ADMINISTRADOR_SISTEMA*')

# 3. Generar escritorio.json aislado en %LOCALAPPDATA%\SICAFIN\dev (sin escribir dentro de bin\)
$configEscritorio = [ordered]@{
    DireccionServidor        = "https://127.0.0.1:$Puerto"
    RutaCertificadoCaInterna = $rutaCaPublica
    HuellaSpkiCaSha256       = $huellaSpki
} | ConvertTo-Json -Depth 2

$rutaConfigEscritorio = Join-Path $dirDev 'escritorio.json'
$utf8SinBom = [System.Text.UTF8Encoding]::new($false)
[System.IO.File]::WriteAllText($rutaConfigEscritorio, $configEscritorio + "`n", $utf8SinBom)

Write-Host "[dev-local] Endpoint gRPC TLS: https://127.0.0.1:$Puerto" -ForegroundColor Green
Write-Host "[dev-local] Base cifrada:      $rutaBaseDev" -ForegroundColor Green
Write-Host "[dev-local] Huella TLS hoja:   $($certHoja.Thumbprint)" -ForegroundColor Green
Write-Host "[dev-local] Huella SPKI CA:    $huellaSpki" -ForegroundColor Green
Write-Host "[dev-local] escritorio.json:   $rutaConfigEscritorio" -ForegroundColor Green
if ($adminRecienCreado) {
    Write-Host "[dev-local] Usuario admin dev: $UsuarioAdmin (roles ADMINISTRADOR_SISTEMA + OPERADOR_INTEGRAL)" -ForegroundColor Yellow
    Write-Host "[dev-local] Clave inicial dev: $claveAdminGenerada (se muestra una sola vez; use -ReiniciarBase para regenerar)" -ForegroundColor Yellow
}
else {
    Write-Host "[dev-local] Usuario admin dev: ya aprovisionado en caja.db (use -ReiniciarBase para regenerar en limpio)" -ForegroundColor Green
}

if ($SoloPreparar) {
    exit 0
}

$argumentos = @(
    '--environment=Development'
    "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:$Puerto"
    '--Kestrel:Endpoints:GrpcTls:Protocols=Http2'
    "--Servidor:Certificado:HuellaAlmacen=$($certHoja.Thumbprint)"
    '--Servidor:Certificado:UbicacionAlmacen=CurrentUser'
    "--Datos:RutaBase=$rutaBaseDev"
    "--Datos:ClaveBase=$claveBaseDpapi"
    '--Datos:Proteccion=Dpapi'
)

& dotnet run --no-build --project $proyectoServicio -- @argumentos
exit $LASTEXITCODE
