using System.Collections.Concurrent;
using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Reportes;

[Trait("Categoria", "Escritorio")]
public sealed class ListarEmisionesFinancierasEscritorioPruebas
{
    [Fact]
    public Task Emisiones_AutocargaFiltraNavegaYDescartaSeleccionObsoleta() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteEmisiones();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));
            var vista = new PantallaEstadosFinancieros { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1280, Height = 850 };
            ventana.Show();
            try
            {
                modelo.NotificarApertura();
                await transporte.PrimeraConsulta.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                await modelo.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);
                var inicial = Assert.Single(transporte.Consultas);
                Assert.Equal(8, inicial.TamanoPagina);
                Assert.Equal(9, modelo.TotalEstados);
                Assert.Equal(8, modelo.PaginadorEstados.Elementos.Count);
                Dispatcher.UIThread.RunJobs();
                var primera = modelo.PaginadorEstados.Elementos[0];
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    b => b.IsEffectivelyVisible && Equals(b.CommandParameter, primera));
                modelo.AbrirFormularioFirmaCommand.Execute(primera);
                Assert.Equal(primera.ReporteEmitidoId, modelo.ReporteFirmarId);
                modelo.CerrarFormularioFlotanteCommand.Execute(null);

                await modelo.PaginaSiguienteCommand.ExecuteAsync(null);
                Assert.Equal(2, modelo.PaginaActual);
                Assert.Single(modelo.PaginadorEstados.Elementos);

                modelo.PeriodoFiltro = "2026-12";
                modelo.VersionFiltro = "2";
                Assert.Null(modelo.EstadoSeleccionado);
                Assert.Empty(modelo.ReporteFirmarId);
                Assert.Empty(modelo.PaginadorEstados.Elementos);
                modelo.AbrirFormularioFirmaCommand.Execute(primera);
                Assert.Null(modelo.ModeloFormularioFlotante);
                await modelo.BuscarEmisionesCommand.ExecuteAsync(null);
                var filtro = transporte.Consultas.Last();
                Assert.Equal("2026-12", filtro.Periodo);
                Assert.Equal(2, filtro.Version);
                Assert.Equal(1, filtro.Pagina);
                Assert.True(modelo.MostrarEmisionesVacias);

                modelo.CambiarUsuario(Guid.CreateVersion7());
                Assert.Empty(modelo.PeriodoFiltro);
                Assert.Empty(modelo.VersionFiltro);
                Assert.Empty(modelo.PaginadorEstados.Elementos);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransporteEmisiones : HttpMessageHandler
    {
        public ConcurrentQueue<ListarEmisionesFinancierasSolicitud> Consultas { get; } = new();
        public TaskCompletionSource PrimeraConsulta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/ListarEmisionesFinancieras", StringComparison.Ordinal) != true)
            {
                return ContratosGrpcPrueba.Enmarcar(new SICAFIN.Contratos.ControlAcceso.ConsultarUsuariosRespuesta { Exito = true });
            }

            var content = Assert.IsAssignableFrom<HttpContent>(request.Content);
            var contenido = await content.ReadAsByteArrayAsync(cancellationToken);
            var consulta = ListarEmisionesFinancierasSolicitud.Parser.ParseFrom(contenido[5..]);
            Consultas.Enqueue(consulta);
            var respuesta = new ListarEmisionesFinancierasRespuesta
            {
                Exito = true,
                TotalRegistros = consulta.HasVersion ? 0 : 9,
                Pagina = consulta.Pagina,
            };
            var cantidad = consulta.HasVersion ? 0 : consulta.Pagina == 1 ? 8 : 1;
            for (var i = 0; i < cantidad; i++)
            {
                respuesta.Filas.Add(new EmisionFinancieraResumen
                {
                    ReporteEmitidoId = Guid.CreateVersion7().ToString("D"),
                    Periodo = "2026-12",
                    FechaCorte = "2026-12-31",
                    TipoEstado = "RESULTADOS",
                    Estado = "VALIDADO",
                    Version = 1,
                });
            }

            PrimeraConsulta.TrySetResult();
            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }
    }
}
