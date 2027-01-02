using System.Net.Http;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

public sealed class AutorizacionesExternasFase3Pruebas
{
    [Fact]
    public void ListadoUsaBarraSeparadaSinKpiNiAcciones()
    {
        var vista = LeerVista("PantallaAutorizacionesExternas.axaml");
        Assert.Contains("<diseno:BarraFiltros", vista, StringComparison.Ordinal);
        Assert.Contains("TextoBusqueda=\"{Binding FiltroReferencia", vista, StringComparison.Ordinal);
        Assert.DoesNotContain("TarjetaKpi", vista, StringComparison.Ordinal);
        Assert.DoesNotContain("ACCIONES", vista, StringComparison.Ordinal);
    }

    [Fact]
    public void RegistroNoEnlazaBannerDeErrorInterno()
    {
        var vista = LeerVista("Dialogos", "DialogoAutorizacionExterna.axaml");
        Assert.DoesNotContain("MensajeError=", vista, StringComparison.Ordinal);
    }

    [Fact]
    public Task AlAbrirConsultaYRenderizaOchoFilasSinIdentificadoresInternos() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteAutorizaciones();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var modelo = new PantallaAutorizacionesExternasViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var carga = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            modelo.TablaAutorizaciones.Paginador.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == "Elementos" && modelo.TablaAutorizaciones.Paginador.HayResultados)
                {
                    carga.TrySetResult();
                }
            };

            modelo.NotificarApertura();
            await carga.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(1, transporte.Consultas);
            Assert.Equal(8, modelo.TablaAutorizaciones.Paginador.Elementos.Count);
            Assert.Equal(2, modelo.TablaAutorizaciones.Paginador.TotalPaginas);

            var vista = new PantallaAutorizacionesExternas { DataContext = modelo };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                Assert.Single(vista.GetVisualDescendants().OfType<BarraFiltros>());
                var textos = vista.GetVisualDescendants().OfType<TextBlock>()
                    .Where(texto => texto.IsEffectivelyVisible)
                    .Select(texto => texto.Text ?? string.Empty)
                    .ToArray();
                Assert.Contains("Acta 0", textos);
                Assert.DoesNotContain(textos, texto => Guid.TryParse(texto, out _));
                Assert.DoesNotContain("ACCIONES", textos);
            });

            modelo.NotificarApertura();
            Assert.Equal(1, transporte.Consultas);
        });

    [Fact]
    public Task Registro_NotificaErrorSinCerrarYConfirmaAlCerrar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteAutorizaciones();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var modelo = new PantallaAutorizacionesExternasViewModel(canal);
            using var carcasa = new MainWindowViewModel(new CatalogoPantallas([modelo]), canal) { PantallaActiva = modelo };
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.AbrirModalRegistroCommand.Execute(null);
            Assert.True(modelo.MostrarFormularioFlotante);

            await modelo.RegistrarAutorizacionCommand.ExecuteAsync(null);
            Assert.True(modelo.MostrarFormularioFlotante);
            Assert.True(carcasa.EsNotificacionError);
            Assert.Contains("Ingrese la referencia", carcasa.MensajeNotificacion, StringComparison.Ordinal);
            Assert.Null(transporte.Alta);

            modelo.ReferenciaTexto = "Acta N.º 15";
            await modelo.RegistrarAutorizacionCommand.ExecuteAsync(null);
            Assert.False(modelo.MostrarFormularioFlotante);
            Assert.True(carcasa.EsNotificacionExito);
            Assert.Equal("Referencia registrada: Acta N.º 15.", carcasa.MensajeNotificacion);
            Assert.Equal("Acta N.º 15", transporte.Alta?.Referencia);
        });

    private sealed class TransporteAutorizaciones : HttpMessageHandler
    {
        public int Consultas { get; private set; }
        public RegistrarAutorizacionExternaSolicitud? Alta { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            if (ruta.EndsWith("/RegistrarAutorizacionExterna", StringComparison.Ordinal))
            {
                Alta = RegistrarAutorizacionExternaSolicitud.Parser.ParseFrom(bytes[5..]);
                return ContratosGrpcPrueba.Enmarcar(new RegistrarAutorizacionExternaRespuesta
                {
                    Exito = true,
                    Autorizacion = new AutorizacionExternaContrato { Referencia = Alta.Referencia },
                });
            }

            Assert.EndsWith("/ListarAutorizacionesExternas", ruta, StringComparison.Ordinal);
            var solicitud = ContratosGrpcPrueba.LeerSolicitud("ControlAcceso.ListarAutorizacionesExternasSolicitud", bytes);
            Assert.Equal(string.Empty, ContratosGrpcPrueba.Campo<string>(solicitud, "filtro_referencia"));
            Consultas++;
            var respuesta = ContratosGrpcPrueba.Crear("ControlAcceso.ListarAutorizacionesExternasRespuesta", ("exito", true));
            for (var i = 0; i < 9; i++)
            {
                ContratosGrpcPrueba.Agregar(respuesta, "autorizaciones", ContratosGrpcPrueba.Crear(
                    "ControlAcceso.AutorizacionExternaContrato",
                    ("autorizacion_id", Guid.CreateVersion7().ToString("D")),
                    ("referencia", $"Acta {i}"),
                    ("fecha_autorizacion", "2026-12-10"),
                    ("emitida_por", "Consejo"),
                    ("observacion", "Registro"),
                    ("registrado_en_utc", "2026-12-10T12:00:00Z")));
            }

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }
    }

    private static string LeerVista(params string[] segmentos)
    {
        for (var directorio = new DirectoryInfo(AppContext.BaseDirectory); directorio is not null; directorio = directorio.Parent)
        {
            if (File.Exists(Path.Combine(directorio.FullName, "SICAFIN.slnx")))
            {
                return File.ReadAllText(Path.Combine(
                    [directorio.FullName, "src", "SICAFIN.Escritorio", "Pantallas", "ControlAcceso", .. segmentos]));
            }
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio SICAFIN.");
    }
}
