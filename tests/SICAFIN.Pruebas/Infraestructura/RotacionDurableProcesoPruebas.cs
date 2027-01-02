using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Categoria", "RotacionProceso")]
public sealed class RotacionDurableProcesoPruebas : BaseDePrueba
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public async Task ArranqueTrasTerminarElProcesoConciliaSoloLaClaveQueAbre(bool despuesDeRekey)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var rutaBase = Path.Combine(CarpetaTemporal, ProcesoHijoRotacion.ArchivoBase);
        var rutaRespaldo = Path.Combine(CarpetaTemporal, ProcesoHijoRotacion.ArchivoRespaldo);
        var rutaJson = Path.Combine(CarpetaTemporal, ProcesoHijoRotacion.ArchivoJson);
        var clave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var fabricaPreparacion = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
            static () => null);

        using (var destino = fabricaPreparacion.AbrirDestinoRespaldoCifrado(rutaBase))
        using (var comando = destino.CreateCommand())
        {
            comando.CommandText = FormattableString.Invariant($"""
                PRAGMA application_id = 1129463873;
                PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual};
                CREATE TABLE prueba_rotacion (id INTEGER PRIMARY KEY) STRICT;
                INSERT INTO prueba_rotacion VALUES (19);
                """);
            comando.ExecuteNonQuery();
        }

        var claveProtegida = FabricaConexiones.ProtegerClave(clave);
        var fabricaOrigen = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveProtegida, Proteccion = ProteccionClave.Dpapi },
            static () => null);
        Assert.Equal(EstadoArranque.Operativo, fabricaOrigen.VerificarArranque().Estado);
        using (var origen = fabricaOrigen.AbrirAdministracionTecnica())
        using (var destino = fabricaOrigen.AbrirDestinoRespaldoCifrado(rutaRespaldo))
        {
            origen.BackupDatabase(destino);
        }

        var jsonOriginal = JsonSerializer.Serialize(new
        {
            Datos = new { RutaBase = rutaBase, ClaveBase = claveProtegida, Proteccion = "Dpapi" },
            MarcadorPrueba = "preservar",
        });
        File.WriteAllText(rutaJson, jsonOriginal);
        File.WriteAllText(Path.Combine(CarpetaTemporal, ProcesoHijoRotacion.ArchivoControl), "copia sintetica");

        var punto = despuesDeRekey ? PuntoRotacionDurable.BaseRekeyeada : PuntoRotacionDurable.IntencionPublicada;
        var inicio = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        inicio.ArgumentList.Add("exec");
        inicio.ArgumentList.Add(typeof(ProcesoHijoRotacion).Assembly.Location);
        inicio.ArgumentList.Add("-method");
        inicio.ArgumentList.Add(typeof(ProcesoHijoRotacion).FullName + "." + nameof(ProcesoHijoRotacion.TerminarAlLlegarAlPunto));
        inicio.Environment[ProcesoHijoRotacion.VariableCarpeta] = CarpetaTemporal;
        inicio.Environment[ProcesoHijoRotacion.VariablePunto] = punto.ToString();
        using (var hijo = Process.Start(inicio) ?? throw new InvalidOperationException("No se pudo iniciar el proceso de prueba."))
        {
            try
            {
                var ct = TestContext.Current.CancellationToken;
                var salida = hijo.StandardOutput.ReadToEndAsync(ct);
                var errores = hijo.StandardError.ReadToEndAsync(ct);
                await hijo.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(45), ct);
                if (hijo.ExitCode != ProcesoHijoRotacion.CodigoInterrupcion)
                {
                    TestContext.Current.AddAttachment("Salida del proceso hijo", $"{await salida}\n{await errores}");
                }

                Assert.Equal(ProcesoHijoRotacion.CodigoInterrupcion, hijo.ExitCode);
            }
            finally
            {
                if (!hijo.HasExited)
                {
                    hijo.Kill(entireProcessTree: true);
                }
            }
        }

        var diario = rutaBase + ".sicafin.rotacion-pendiente.dpapi";
        Assert.True(File.Exists(diario));
        Assert.Equal(jsonOriginal, File.ReadAllText(rutaJson));

        var nuevaRaiz = new ConfigurationBuilder().SetBasePath(CarpetaTemporal)
            .AddJsonFile(ProcesoHijoRotacion.ArchivoJson).Build();
        using var recursos = (IDisposable)nuevaRaiz;
        var servicios = new ServiceCollection();
        new ModuloComun().RegistrarServicios(servicios, nuevaRaiz);
        using var proveedor = servicios.BuildServiceProvider();
        var fabricaRecuperada = proveedor.GetRequiredService<FabricaConexiones>();

        Assert.Equal(EstadoArranque.Operativo, fabricaRecuperada.Arranque?.Estado);
        Assert.Equal(!despuesDeRekey, string.Equals(claveProtegida, fabricaRecuperada.Opciones.ClaveBase, StringComparison.Ordinal));
        Assert.False(File.Exists(diario));
        using var documento = JsonDocument.Parse(File.ReadAllText(rutaJson));
        Assert.Equal("preservar", documento.RootElement.GetProperty("MarcadorPrueba").GetString());
        using var conexion = fabricaRecuperada.Abrir();
        using var lectura = conexion.CreateCommand();
        lectura.CommandText = "SELECT id FROM prueba_rotacion;";
        Assert.Equal(19L, lectura.ExecuteScalar());
    }
}

public sealed class ProcesoHijoRotacion
{
    internal const string VariableCarpeta = "SICAFIN_PRUEBA_REKEY_CARPETA";
    internal const string VariablePunto = "SICAFIN_PRUEBA_REKEY_PUNTO";
    internal const string ArchivoBase = "rekey-proceso.db";
    internal const string ArchivoRespaldo = "rekey-proceso-respaldo.db";
    internal const string ArchivoJson = "rekey-proceso.json";
    internal const string ArchivoControl = "rekey-proceso-sintetico";
    internal const int CodigoInterrupcion = 97;

    [Fact]
    public void TerminarAlLlegarAlPunto()
    {
        var carpeta = Environment.GetEnvironmentVariable(VariableCarpeta);
        if (carpeta is null)
        {
            Assert.Skip("Solo se ejecuta dentro del proceso hijo de rotación.");
        }

        var raizTemporal = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "sicafin-pruebas")) + Path.DirectorySeparatorChar;
        var ruta = Path.GetFullPath(carpeta!);
        if (!OperatingSystem.IsWindows() ||
            !ruta.StartsWith(raizTemporal, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(Path.Combine(ruta, ArchivoControl)) ||
            !Enum.TryParse<PuntoRotacionDurable>(Environment.GetEnvironmentVariable(VariablePunto), out var punto))
        {
            throw new InvalidOperationException("El proceso hijo requiere una copia sintética identificada.");
        }

        var rutaJson = Path.Combine(ruta, ArchivoJson);
        using var json = JsonDocument.Parse(File.ReadAllText(rutaJson));
        var datos = json.RootElement.GetProperty("Datos");
        var fabrica = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = Path.Combine(ruta, ArchivoBase),
                ClaveBase = datos.GetProperty("ClaveBase").GetString(),
                Proteccion = ProteccionClave.Dpapi,
                InyectarFallaRotacionDurable = actual =>
                {
                    if (actual == punto)
                    {
                        Environment.Exit(CodigoInterrupcion);
                    }
                },
            },
            static () => null);

        var claveNueva = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        fabrica.RotarClaveYPersistirConfiguracion(claveNueva, Path.Combine(ruta, ArchivoRespaldo), rutaJson);
        Assert.Fail("El proceso hijo terminó sin alcanzar el punto de interrupción.");
    }
}
