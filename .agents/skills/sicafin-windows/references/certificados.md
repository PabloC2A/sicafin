# Certificados y CA interna

La receta se ejecutó en memoria con PowerShell 7.7.0: cadena válida, sin tocar los almacenes del equipo.

## Conceptos

| Pieza | Qué es | Dónde vive |
|---|---|---|
| CA raíz | Firma los demás certificados | Clave privada fuera de línea y custodiada |
| Certificado de servidor | Identifica al servicio TLS | En el servidor, con clave privada (PKCS#12 o almacén) |
| Parte pública de la CA | Permite validar | En cada estación |
| Huella SPKI | SHA-256 de la clave pública | Configuración del cliente |
| Certificado de firma de código | Firma binarios e instalador | Equipo de firma controlado |

Microsoft describe `New-SelfSignedCertificate` como herramienta **para pruebas**. Para producción, decidir y documentar cómo se crea y custodia la CA (por ejemplo, AD CS o un equipo aislado).

## Emitir CA y certificado de servidor (.NET)

```powershell
using namespace System.Security.Cryptography
using namespace System.Security.Cryptography.X509Certificates

$ahora = [DateTimeOffset]::UtcNow
$claveCa = [RSA]::Create(3072)
$reqCa = [CertificateRequest]::new('CN=CA Interna de Prueba', $claveCa, [HashAlgorithmName]::SHA256, [RSASignaturePadding]::Pkcs1)
$reqCa.CertificateExtensions.Add([X509BasicConstraintsExtension]::new($true, $true, 0, $true))
$reqCa.CertificateExtensions.Add([X509KeyUsageExtension]::new([X509KeyUsageFlags]'KeyCertSign, CrlSign', $true))
$reqCa.CertificateExtensions.Add([X509SubjectKeyIdentifierExtension]::new($reqCa.PublicKey, $false))
$ca = $reqCa.CreateSelfSigned($ahora.AddMinutes(-5), $ahora.AddYears(10))

$clave = [RSA]::Create(3072)
$req = [CertificateRequest]::new('CN=sicafin-srv', $clave, [HashAlgorithmName]::SHA256, [RSASignaturePadding]::Pkcs1)
$san = [SubjectAlternativeNameBuilder]::new()
$san.AddDnsName('sicafin-srv')
$san.AddIpAddress([System.Net.IPAddress]::Parse('192.168.1.10'))
$req.CertificateExtensions.Add($san.Build())
$req.CertificateExtensions.Add([X509BasicConstraintsExtension]::new($false, $false, 0, $true))
$req.CertificateExtensions.Add([X509KeyUsageExtension]::new([X509KeyUsageFlags]'DigitalSignature, KeyEncipherment', $true))
$eku = [OidCollection]::new(); [void]$eku.Add([Oid]::new('1.3.6.1.5.5.7.3.1'))   # autenticación de servidor
$req.CertificateExtensions.Add([X509EnhancedKeyUsageExtension]::new($eku, $false))
$serie = [byte[]]::new(16); [RandomNumberGenerator]::Fill($serie)
$srv = [RSACertificateExtensions]::CopyWithPrivateKey($req.Create($ca, $ahora.AddMinutes(-5), $ahora.AddYears(1), $serie), $clave)
$pfx = $srv.Export([X509ContentType]::Pkcs12, $contrasenia)   # $contrasenia aleatoria, nunca fija
```

La firma de código usa el OID `1.3.6.1.5.5.7.3.3`. Los nombres, IP y plazos son ejemplos.

## Validar la cadena contra la CA privada

```powershell
$cadena = [X509Chain]::new()
$cadena.ChainPolicy.TrustMode = [X509ChainTrustMode]::CustomRootTrust   # usa solo CustomTrustStore
[void]$cadena.ChainPolicy.CustomTrustStore.Add($ca)
$cadena.ChainPolicy.RevocationMode = [X509RevocationMode]::NoCheck       # sin CRL: decisión a documentar
$cadena.Build($srv)
```

## Huella SPKI

```powershell
[Convert]::ToHexString([SHA256]::HashData($ca.PublicKey.ExportSubjectPublicKeyInfo())).ToLowerInvariant()
```

SICAFIN la compara en hexadecimal minúsculo. Renovar un certificado con la misma clave conserva la huella; cambiar la clave la cambia.

## Almacenes

- `CurrentUser` y `LocalMachine` son distintos; el del servicio debe ser el de su cuenta o el que se configure.
- Los almacenes de `CurrentUser` **heredan** los de `LocalMachine`, salvo el personal (`My`).
- `My` guarda certificados con clave privada; `Root` las CA de confianza.
- Quien añade a `Root` hace que todo el equipo confíe: preferir la confianza propia de la aplicación.

## Ciclo de vida

- Vigilar `NotAfter` y renovar antes de vencer.
- Rotar la CA con ambas huellas aceptadas durante la transición.
- Ante compromiso: emitir de nuevo y actualizar las huellas en todas las estaciones.
