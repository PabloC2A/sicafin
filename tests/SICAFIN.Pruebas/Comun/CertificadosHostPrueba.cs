using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SICAFIN.Pruebas.Comun;

internal static class CertificadosHostPrueba
{
    internal static X509Certificate2 CrearAutoridad(RSA rsaCa)
    {
        var req = new CertificateRequest($"CN=SICAFIN CA Prueba {Guid.CreateVersion7():N}", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    internal static X509Certificate2 CrearServidorLocal(RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest("CN=localhost", rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        // La validez de la hoja siempre queda dentro del intervalo firmado por el emisor.
        var desde = new DateTimeOffset(certCa.NotBefore.ToUniversalTime()).AddMinutes(1);
        var hasta = new DateTimeOffset(certCa.NotAfter.ToUniversalTime()).AddMinutes(-1);
        using var emitido = req.Create(certCa, desde, hasta, RandomNumberGenerator.GetBytes(16));
        return emitido.CopyWithPrivateKey(rsaSrv);
    }
}
