using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Categoria", "OrigenRotacion")]
[Trait("Historia", "SCRUM-140")]
public sealed class OrigenRotacionConfiguracionPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public void OrigenJson_UsaElUltimoProveedorYResuelveRespectoDeSuCarpeta()
    {
        File.WriteAllText(Path.Combine(CarpetaTemporal, "primera.json"), """{"datos":{"clavebase":"primera"}}""");
        File.WriteAllText(Path.Combine(CarpetaTemporal, "segunda.json"), """{"Datos":{"ClaveBase":"segunda"}}""");
        var raiz = new ConfigurationBuilder().SetBasePath(CarpetaTemporal)
            .AddJsonFile("primera.json")
            .AddJsonFile("segunda.json")
            .Build();
        using var recursos = (IDisposable)raiz;

        Assert.Equal(Path.Combine(CarpetaTemporal, "segunda.json"), ModuloComun.ResolverRutaConfiguracionRotacion(raiz, ProteccionClave.Dpapi));
        Assert.Null(ModuloComun.ResolverRutaConfiguracionRotacion(raiz.GetSection("Datos"), ProteccionClave.Dpapi));
    }

    [Theory]
    [InlineData("marca-json")]
    [InlineData("marca-distinta")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public void OrigenNoJson_NoAutorizaCambiarArchivoAunqueElValorCoincida(string valor)
    {
        File.WriteAllText(Path.Combine(CarpetaTemporal, "ajustes.json"), """{"Datos":{"ClaveBase":"marca-json"}}""");
        var raiz = new ConfigurationBuilder().SetBasePath(CarpetaTemporal)
            .AddJsonFile("ajustes.json")
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Datos:ClaveBase"] = valor })
            .Build();
        using var recursos = (IDisposable)raiz;

        Assert.Null(ModuloComun.ResolverRutaConfiguracionRotacion(raiz, ProteccionClave.Dpapi));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public void ProteccionClaraDeOtroProveedor_NoAutorizaPersistirLaClave()
    {
        File.WriteAllText(Path.Combine(CarpetaTemporal, "ajustes.json"), """{"Datos":{"ClaveBase":"marca-json"}}""");
        var raiz = new ConfigurationBuilder().SetBasePath(CarpetaTemporal)
            .AddJsonFile("ajustes.json")
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Datos:Proteccion"] = "Ninguna" })
            .Build();
        using var recursos = (IDisposable)raiz;

        Assert.Null(ModuloComun.ResolverRutaConfiguracionRotacion(raiz, ProteccionClave.Ninguna));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public void Arranque_BloqueaDiarioConFuenteAnuladaSinAlterarArchivos()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var rutaCifrada = Path.Combine(CarpetaTemporal, "arranque-rekey.db");
        var clavePrueba = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var fabricaPreparacion = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, ClaveBase = clavePrueba, Proteccion = ProteccionClave.Ninguna },
            static () => null);
        using (var destino = fabricaPreparacion.AbrirDestinoRespaldoCifrado(rutaCifrada))
        using (var comando = destino.CreateCommand())
        {
            comando.CommandText = FormattableString.Invariant($"""
                PRAGMA application_id = 1129463873;
                PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual};
                CREATE TABLE prueba_arranque (id INTEGER PRIMARY KEY) STRICT;
                INSERT INTO prueba_arranque VALUES (1);
                """);
            comando.ExecuteNonQuery();
        }

        var claveProtegida = FabricaConexiones.ProtegerClave(clavePrueba);
        var rutaJson = Path.Combine(CarpetaTemporal, "ajustes-arranque.json");
        var json = JsonSerializer.Serialize(new
        {
            Datos = new { RutaBase = rutaCifrada, ClaveBase = claveProtegida, Proteccion = "Dpapi" },
        });
        File.WriteAllText(rutaJson, json);

        var raiz = new ConfigurationBuilder().SetBasePath(CarpetaTemporal)
            .AddJsonFile("ajustes-arranque.json")
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Datos:ClaveBase"] = claveProtegida })
            .Build();
        using var recursos = (IDisposable)raiz;
        var servicios = new ServiceCollection();
        new ModuloComun().RegistrarServicios(servicios, raiz);
        using (var primerArranque = servicios.BuildServiceProvider())
        {
            Assert.Equal(EstadoArranque.Operativo, primerArranque.GetRequiredService<FabricaConexiones>().Arranque?.Estado);
        }

        var huellaBase = SHA256.HashData(File.ReadAllBytes(rutaCifrada));
        var rutaDiario = rutaCifrada + ".sicafin.rotacion-pendiente.dpapi";
        byte[] diarioNoAutenticado = [24, 42, 63];
        File.WriteAllBytes(rutaDiario, diarioNoAutenticado);

        using var siguienteArranque = servicios.BuildServiceProvider();
        var error = Assert.Throws<ErrorConexion>(() => siguienteArranque.GetRequiredService<FabricaConexiones>());
        Assert.Contains("ruta JSON efectiva", error.Message, StringComparison.Ordinal);
        Assert.Equal(json, File.ReadAllText(rutaJson));
        Assert.Equal(huellaBase, SHA256.HashData(File.ReadAllBytes(rutaCifrada)));
        Assert.Equal(diarioNoAutenticado, File.ReadAllBytes(rutaDiario));
    }
}
