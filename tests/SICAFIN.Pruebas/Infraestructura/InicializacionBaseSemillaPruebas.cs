using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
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

    [Fact]
    public void HerramientasConsola_InicializarBase_RechazaProteccionNingunaFueraDeDevelopmentYValoresNumericos()
    {
        var destino = Path.Combine(CarpetaTemporal, "rechazada.db");

        var ejecutadoProd = HerramientasConsola.IntentarEjecutar(
            [
                "--inicializar-base",
                $"--Semilla={RutaBase}",
                $"--Datos:RutaBase={destino}",
                "--Datos:ClaveBase=clave-prueba",
                "--Datos:Proteccion=Ninguna",
            ],
            out var codigoProd);

        Assert.True(ejecutadoProd);
        Assert.Equal(2, codigoProd);
        Assert.False(File.Exists(destino));

        var ejecutadoNum = HerramientasConsola.IntentarEjecutar(
            [
                "--inicializar-base",
                $"--Semilla={RutaBase}",
                $"--Datos:RutaBase={destino}",
                "--Datos:ClaveBase=clave-prueba",
                "--Datos:Proteccion=1",
                "--environment=Development",
            ],
            out var codigoNum);

        Assert.True(ejecutadoNum);
        Assert.Equal(2, codigoNum);
        Assert.False(File.Exists(destino));
    }

    [Fact]
    public void RutasOperativas_SeparaProgramDataEnProduccionRespetaPrecedenciaCliYNoContaminaDevelopment()
    {
        var programData = Path.Combine(CarpetaTemporal, "ProgramData");
        var rutaServicioJson = Path.Combine(programData, "SICAFIN", "configuracion", "servicio", "servicio.json");
        Directory.CreateDirectory(Path.GetDirectoryName(rutaServicioJson)!);
        File.WriteAllText(
            rutaServicioJson,
            """
            {
              "Datos": {
                "RutaBase": "C:\\ProgramData\\SICAFIN\\datos\\caja.db"
              },
              "Kestrel": {
                "Endpoints": {
                  "GrpcTls": {
                    "Url": "https://192.168.10.20:5443"
                  }
                }
              }
            }
            """);

        // En Development no carga ProgramData por defecto (evita contaminar dev/pruebas).
        Assert.Null(RutasOperativas.ResolverRutaConfiguracionServicio(null, programData, esDesarrollo: true));

        // En Production resuelve servicio.json desde ProgramData.
        Assert.Equal(
            rutaServicioJson,
            RutasOperativas.ResolverRutaConfiguracionServicio(null, programData, esDesarrollo: false));

        // Variable explícita inexistente falla rápido (Fail Fast).
        Assert.Throws<InvalidOperationException>(() =>
            RutasOperativas.ResolverRutaConfiguracionServicio(
                Path.Combine(CarpetaTemporal, "inexistente.json"),
                programData,
                esDesarrollo: true));

        // Precedencia real en WebApplication.CreateBuilder: appsettings.json < servicio.json < argumentos CLI.
        var contentRoot = Path.Combine(CarpetaTemporal, "app-bin");
        Directory.CreateDirectory(contentRoot);
        File.WriteAllText(
            Path.Combine(contentRoot, "appsettings.json"),
            """
            {
              "Logging": {
                "LogLevel": {
                  "Default": "Information"
                }
              },
              "Kestrel": {
                "Endpoints": {
                  "GrpcTls": {
                    "Url": "https://desde-appsettings:5443"
                  }
                }
              }
            }
            """);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = ["--Datos:RutaBase=C:\\override\\cli.db"],
            ContentRootPath = contentRoot,
            EnvironmentName = Environments.Production,
        });
        RutasOperativas.RegistrarConfiguracionExterna(
            builder.Configuration,
            builder.Environment,
            leerVariableEntorno: static _ => null,
            rutaProgramData: programData);

        Assert.Equal("Information", builder.Configuration["Logging:LogLevel:Default"]);
        Assert.Equal("https://192.168.10.20:5443", builder.Configuration["Kestrel:Endpoints:GrpcTls:Url"]);
        Assert.Equal(@"C:\override\cli.db", builder.Configuration["Datos:RutaBase"]);
    }
}
