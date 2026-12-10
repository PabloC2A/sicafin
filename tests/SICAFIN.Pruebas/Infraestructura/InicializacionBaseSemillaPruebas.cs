using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Categoria", "Integracion")]
public sealed class InicializacionBaseSemillaPruebas : BaseDePrueba
{
    [Fact]
    public void InicializarBaseCifradaDesdeSemilla_CifraVerificaArranqueYRechazaSobrescritura()
    {
        var destino = Path.Combine(CarpetaTemporal, "caja-operativa.db");
        var clave = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var opciones = new OpcionesConexion
        {
            RutaBase = destino,
            ClaveBase = clave,
            Proteccion = ProteccionClave.Ninguna,
        };

        FabricaConexiones.InicializarBaseCifradaDesdeSemilla(RutaBase, opciones);

        Assert.True(File.Exists(destino));
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(destino));

        var fabrica = new FabricaConexiones(opciones, static () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var errorSobrescritura = Assert.Throws<ErrorConexion>(() =>
            FabricaConexiones.InicializarBaseCifradaDesdeSemilla(RutaBase, opciones));
        Assert.Contains("ya existe", errorSobrescritura.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HerramientasConsola_CalcularHuellaSpkiDesdeArchivo_RetornaSha256HexDe64Caracteres()
    {
        using var rsa = RSA.Create(2048);
        var solicitud = new CertificateRequest("CN=SICAFIN CA Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = solicitud.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        var rutaCer = Path.Combine(CarpetaTemporal, "ca-prueba.cer");
        File.WriteAllBytes(rutaCer, cert.RawData);

        var huella = HerramientasConsola.CalcularHuellaSpkiDesdeArchivo(rutaCer);
        var esperada = Convert.ToHexStringLower(SHA256.HashData(cert.PublicKey.ExportSubjectPublicKeyInfo()));

        Assert.Equal(64, huella.Length);
        Assert.Equal(esperada, huella);
    }
}
