using System.Collections.Concurrent;
using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class ListarAsientosContablesEscritorioPruebas
{
    [Fact]
    public Task Asientos_AutocargaBuscaPaginaAbreAccionesYLimpiaAlCambiarUsuario() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            var reloj = new FakeTimeProvider();
            using var transporte = new TransporteAsientos();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj)
                .ConCapacidades(CatalogoPermisos.RegistrarAsientoManual, CatalogoPermisos.CorregirAsiento);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaAsientosContablesViewModel(canal));
            var vista = new PantallaAsientosContables { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1400, Height = 850 };
            ventana.Show();
            try
            {
                modelo.NotificarApertura();
                await transporte.PrimeraConsulta.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                await modelo.PaginadorAsientos.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);
                Assert.Equal(8, modelo.PaginadorAsientos.Elementos.Count);
                var inicial = Assert.Single(transporte.Consultas);
                Assert.Equal(1, inicial.Pagina);
                Assert.Equal(8, inicial.TamanoPagina);

                Dispatcher.UIThread.RunJobs();
                var encabezado = Assert.Single(vista.GetVisualDescendants().OfType<EncabezadoPagina>());
                Assert.Same(modelo.RecargarAsientosCommand, encabezado.ComandoRecargar);
                var aprobar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(), b =>
                    Equals(b.CommandParameter, modelo.PaginadorAsientos.Elementos[0])
                    && ReferenceEquals(b.Command, modelo.AbrirRevisionAsientoCommand));
                aprobar.Command?.Execute(aprobar.CommandParameter);
                Assert.IsType<FormularioRevisarAsiento>(modelo.ModeloFormularioFlotante);
                Assert.False(modelo.FormularioFlotanteEsLateral);
                Assert.Equal(modelo.PaginadorAsientos.Elementos[0].AsientoId, modelo.AsientoRevisionId);
                modelo.CerrarFormularioFlotanteCommand.Execute(null);

                modelo.PaginadorAsientos.PaginaSiguienteCommand.Execute(null);
                await modelo.PaginadorAsientos.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);
                var filaReverso = Assert.Single(modelo.PaginadorAsientos.Elementos);
                modelo.AbrirReversoAsientoCommand.Execute(filaReverso);
                Assert.IsType<FormularioReversoAsiento>(modelo.ModeloFormularioFlotante);
                Assert.Equal(filaReverso.AsientoId, modelo.AsientoReversoId);

                modelo.TextoBusqueda = "  ajuste  ";
                modelo.PeriodoFiltro = "2026-12";
                modelo.EstadoSeleccionado = modelo.EstadosAsientos[2];
                var antes = transporte.Consultas.Count;
                reloj.Advance(TimeSpan.FromMilliseconds(350));
                await transporte.ConsultaFiltrada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                await modelo.PaginadorAsientos.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);
                Assert.Equal(antes + 1, transporte.Consultas.Count);
                var filtro = transporte.Consultas.Last();
                Assert.Equal("ajuste", filtro.Busqueda);
                Assert.Equal("2026-12", filtro.Periodo);
                Assert.Equal("APROBADO", filtro.Estado);
                Assert.Equal(1, filtro.Pagina);

                modelo.CambiarUsuario(Guid.CreateVersion7());
                Assert.Empty(modelo.PaginadorAsientos.Elementos);
                Assert.Empty(modelo.AsientoRevisionId);
                Assert.Empty(modelo.AsientoReversoId);
                Assert.Empty(modelo.PeriodoFiltro);
                Assert.Null(modelo.ModeloFormularioFlotante);
                modelo.AplicarSesion(sesion.ConstruirContextoSesion());
                modelo.TextoBusqueda = "programada";
                var llamadas = transporte.Consultas.Count;
                modelo.Dispose();
                reloj.Advance(TimeSpan.FromSeconds(1));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(llamadas, transporte.Consultas.Count);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransporteAsientos : HttpMessageHandler
    {
        public ConcurrentQueue<ListarAsientosContablesSolicitud> Consultas { get; } = new();
        public TaskCompletionSource PrimeraConsulta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ConsultaFiltrada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/ListarAsientosContables", StringComparison.Ordinal) != true)
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarPlanCuentasRespuesta { Exito = true });
            }

            var content = Assert.IsAssignableFrom<HttpContent>(request.Content);
            var contenido = await content.ReadAsByteArrayAsync(cancellationToken);
            var consulta = ListarAsientosContablesSolicitud.Parser.ParseFrom(contenido[5..]);
            Consultas.Enqueue(consulta);
            var respuesta = new ListarAsientosContablesRespuesta
            {
                Exito = true,
                TotalRegistros = 9,
                Pagina = consulta.Pagina,
            };
            for (var i = 0; i < (consulta.Pagina == 1 ? 8 : 1); i++)
            {
                respuesta.Filas.Add(new AsientoContableResumen
                {
                    AsientoId = Guid.CreateVersion7().ToString("D"),
                    Numero = $"ASI-2026-{consulta.Pagina}-{i}",
                    Estado = consulta.Pagina == 1 ? "BORRADOR" : "APROBADO",
                    Fecha = "2026-12-01",
                    Periodo = "2026-12",
                    TotalDebeCentavos = 500,
                    TotalHaberCentavos = 500,
                    PuedeAprobar = consulta.Pagina == 1,
                    PuedeRechazar = consulta.Pagina == 1,
                    PuedeRevertir = consulta.Pagina == 2,
                });
            }

            PrimeraConsulta.TrySetResult();
            if (consulta.Busqueda == "ajuste")
            {
                ConsultaFiltrada.TrySetResult();
            }

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }
    }
}
