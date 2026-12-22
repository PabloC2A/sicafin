using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Grpc.Core;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-01")]
public sealed class ComposicionPruebas : IDisposable
{
    private readonly string _carpetaTemporal = Path.Combine(Path.GetTempPath(), $"sicafin-comp-{Guid.CreateVersion7():N}");

    public ComposicionPruebas()
    {
        Directory.CreateDirectory(_carpetaTemporal);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_carpetaTemporal))
            {
                Directory.Delete(_carpetaTemporal, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
    public sealed class ClientePruebaCanal : ClientBase<ClientePruebaCanal>
    {
        public ClientePruebaCanal(CallInvoker invocador) : base(invocador)
        {
        }

        private ClientePruebaCanal(ClientBaseConfiguration configuration) : base(configuration)
        {
        }

        protected override ClientePruebaCanal NewInstance(ClientBaseConfiguration configuration) => new(configuration);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public void CanalServicio_RechazaLimitesMenoresA32MbNoExponeManejadorHttpPublicoYEntregaClientesTipados()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CanalServicio(new SocketsHttpHandler(), new OpcionesCanalServicio { LimiteMensajeBytes = 4 * 1024 * 1024 }));

        Assert.DoesNotContain(
            typeof(CanalServicio).GetConstructors(),
            c => c.GetParameters().Any(p => p.ParameterType == typeof(HttpMessageHandler)));
        Assert.DoesNotContain(
            typeof(Composicion).GetConstructors(),
            c => c.GetParameters().Any(p => p.ParameterType == typeof(HttpMessageHandler)));

        using var canal = new CanalServicio(new SocketsHttpHandler());
        canal.EstablecerSesion("token-de-prueba");
        var cliente = canal.ClienteConFabrica(static invocador => new ClientePruebaCanal(invocador));

        Assert.NotNull(cliente);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public async Task Composicion_ArmaManualmenteCanalCatalogoYVentanaPrincipal()
    {
        using var composicion = new Composicion(
            new SocketsHttpHandler(),
            fabricasAdicionales: [static canal => new ComposicionPruebas.PantallaPruebaComposicion(canal)]);

        Assert.NotNull(composicion.Canal);
        Assert.NotNull(composicion.Catalogo);
        Assert.NotNull(composicion.ModeloPrincipal);
        Assert.Contains(composicion.Catalogo.Pantallas, p => p.Titulo == "Pantalla de prueba");

        await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal("SICAFIN", ventana.Title);
                Assert.Same(composicion.ModeloPrincipal, ventana.DataContext);
                Assert.False(composicion.ModeloPrincipal.EstaAutenticado);
                var contenido = Assert.IsType<ContentControl>(ventana.FindControl<ContentControl>("ContenidoPantalla"));
                Assert.Same(composicion.ModeloPrincipal.PantallaActiva, contenido.Content);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public async Task ConfiguracionEscritorio_CargaDesdeArchivoValidoYVentanaErrorCierraOrdenadamente()
    {
        using var rsaCa = RSA.Create(2048);
        var reqCa = new CertificateRequest($"CN=SICAFIN CA Prueba {Guid.CreateVersion7():N}", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        reqCa.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var certCa = reqCa.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(60));

        var rutaCa = Path.Combine(_carpetaTemporal, "ca-interna.cer");
        File.WriteAllBytes(rutaCa, certCa.RawData);
        var huella = CanalServicio.CalcularHuellaSpki(certCa);

        var rutaConfig = Path.Combine(_carpetaTemporal, "escritorio.json");
        File.WriteAllText(
            rutaConfig,
            $$"""
            {
              "DireccionServidor": "https://sicafin-srv:5443",
              "RutaCertificadoCaInterna": "ca-interna.cer",
              "HuellaSpkiCaSha256": "{{huella}}"
            }
            """);

        using var composicion = Composicion.CrearDesdeConfiguracion(rutaConfig, static canal => new ComposicionPruebas.PantallaPruebaComposicion(canal));
        Assert.NotNull(composicion.Canal);

        // Archivo faltante y archivos inválidos lanzan InvalidOperationException con mensaje claro.
        Assert.Throws<InvalidOperationException>(() =>
            OpcionesCanalServicio.CargarDesdeArchivo(Path.Combine(_carpetaTemporal, "inexistente.json")));

        var rutaHttp = Path.Combine(_carpetaTemporal, "invalido-http.json");
        File.WriteAllText(
            rutaHttp,
            $$"""
            {
              "DireccionServidor": "http://sicafin-srv:5443",
              "RutaCertificadoCaInterna": "ca-interna.cer",
              "HuellaSpkiCaSha256": "{{huella}}"
            }
            """);
        var errHttp = Assert.Throws<InvalidOperationException>(() => OpcionesCanalServicio.CargarDesdeArchivo(rutaHttp));
        Assert.Contains("HTTPS", errHttp.Message, StringComparison.Ordinal);

        // Ventana de error de arranque muestra el mensaje y ejecuta cierre ordenado.
        var cerro = false;
        var textoMostrado = await SesionAvalonia.Ejecutar(() =>
        {
            var ventanaError = App.CrearVentanaErrorArranque(errHttp.Message, () => cerro = true);
            ventanaError.Show();
            var tb = ventanaError.GetLogicalDescendants().OfType<TextBlock>().First(t => t.Text == errHttp.Message);
            var mensaje = tb.Text;
            ventanaError.Close();
            return mensaje;
        });

        Assert.Equal(errHttp.Message, textoMostrado);
        Assert.True(cerro);
    }

    [Fact]
    public void ResolverRutaConfiguracion_AplicaPrecedenciaExplicitaEntornoProgramDataYPortatil()
    {
        var programData = Path.Combine(_carpetaTemporal, "ProgramData");
        var binDir = Path.Combine(_carpetaTemporal, "ProgramFiles", "SICAFIN", "Escritorio");
        var rutaMaquina = Path.Combine(programData, "SICAFIN", "configuracion", "escritorio", "escritorio.json");
        var rutaPortatil = Path.Combine(binDir, "escritorio.json");
        var rutaExplicita = Path.Combine(_carpetaTemporal, "custom.json");
        var rutaEntorno = Path.Combine(_carpetaTemporal, "dev-escritorio.json");

        Directory.CreateDirectory(Path.GetDirectoryName(rutaMaquina)!);
        Directory.CreateDirectory(binDir);
        File.WriteAllText(rutaPortatil, "{}");

        // 1. Sin ProgramData ni variable de entorno, cae a ruta portátil junto al ejecutable (xCopy).
        Assert.Equal(
            rutaPortatil,
            OpcionesCanalServicio.ResolverRutaConfiguracion(
                rutaArchivo: null,
                leerVariableEntorno: static _ => null,
                rutaProgramData: programData,
                rutaBaseEjecutable: binDir));

        // 2. Con ProgramData presente, prioriza ProgramData sobre binarios (Separation of Application and Data).
        File.WriteAllText(rutaMaquina, "{}");
        Assert.Equal(
            rutaMaquina,
            OpcionesCanalServicio.ResolverRutaConfiguracion(
                rutaArchivo: null,
                leerVariableEntorno: static _ => null,
                rutaProgramData: programData,
                rutaBaseEjecutable: binDir));

        // 3. Con SICAFIN_ESCRITORIO_CONFIG definida, prioriza la variable explícita.
        Assert.Equal(
            rutaEntorno,
            OpcionesCanalServicio.ResolverRutaConfiguracion(
                rutaArchivo: null,
                leerVariableEntorno: clave => clave == OpcionesCanalServicio.VariableEntornoConfiguracion ? rutaEntorno : null,
                rutaProgramData: programData,
                rutaBaseEjecutable: binDir));

        // 4. Con parámetro explícito, gana sobre todo.
        Assert.Equal(
            rutaExplicita,
            OpcionesCanalServicio.ResolverRutaConfiguracion(
                rutaArchivo: rutaExplicita,
                leerVariableEntorno: _ => rutaEntorno,
                rutaProgramData: programData,
                rutaBaseEjecutable: binDir));
    }

    public sealed class PantallaPruebaComposicion(CanalServicio canal) : IPantalla
    {
        public CanalServicio Canal { get; } = canal;

        public string Titulo => "Pantalla de prueba";

        public string Modulo => "Nucleo";

        public IReadOnlyList<string> Permisos => ["PRUEBA"];
    }
}
