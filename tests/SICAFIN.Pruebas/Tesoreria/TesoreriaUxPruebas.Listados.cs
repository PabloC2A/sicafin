using System.Net.Http;
using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Tesoreria;

public sealed partial class TesoreriaUxPruebas
{
    [Fact]
    public Task AperturaAutorizadaPaginacionYConsultaPorFilaLiberanElDebouncer() => SesionAvalonia.EjecutarAsync(async () =>
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        using var transporte = new TransporteListadosConciliaciones();
        using var canal = new CanalServicio(transporte, reloj: reloj);
        canal.EstablecerSesion("sesion-listados");
        using var modelo = new PantallaConciliacionBancariaViewModel(canal);
        var usuario = Guid.CreateVersion7();
        modelo.CambiarUsuario(usuario);
        modelo.AplicarSesion(new ContextoSesionCliente(new(Guid.CreateVersion7(), usuario, "operador", "sesion-listados",
            [], [CatalogoPermisos.ConciliarCuentaBancaria])));
        ListadoTesoreriaViewModel listado = modelo.ListadoConciliaciones;
        var carga = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        listado.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ListadoTesoreriaViewModel.HayFilas) && listado.HayFilas)
            {
                carga.TrySetResult();
            }
        };
        modelo.NotificarApertura();
        ListarConciliacionesBancariasSolicitud primera = await transporte.Solicitudes.Reader.ReadAsync(ct);
        await carga.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal(1, primera.Pagina);
        Assert.Equal(8, primera.TamanoPagina);

        await listado.SiguienteCommand.ExecuteAsync(null);
        Assert.Equal(2, (await transporte.Solicitudes.Reader.ReadAsync(ct)).Pagina);
        Assert.Equal(2, listado.PaginaActual);
        await modelo.ConsultarFilaCommand.ExecuteAsync(Assert.Single(listado.Filas));
        Assert.Equal(transporte.Id, modelo.ConciliacionConsultaId);
        Assert.Contains("2026-12", modelo.ResumenConciliacion, StringComparison.Ordinal);

        listado.Periodo = "2026-11";
        Assert.Empty(modelo.ConciliacionConsultaId);
        Assert.Empty(modelo.ResumenConciliacion);
        listado.EstadoSeleccionado = listado.Estados[1];
        reloj.Advance(TimeSpan.FromMilliseconds(300));
        ListarConciliacionesBancariasSolicitud filtrada = await transporte.Solicitudes.Reader.ReadAsync(ct);
        Assert.Equal("2026-11", filtrada.Periodo);
        Assert.Equal("PENDIENTE", filtrada.Estado);
        Assert.Equal(1, filtrada.Pagina);
        listado.Periodo = "2026-10";
        modelo.Dispose();
        reloj.Advance(TimeSpan.FromSeconds(1));
        Assert.False(transporte.Solicitudes.Reader.TryRead(out _));
    });

    private sealed class TransporteListadosConciliaciones : HttpMessageHandler
    {
        public Channel<ListarConciliacionesBancariasSolicitud> Solicitudes { get; } = Channel.CreateUnbounded<ListarConciliacionesBancariasSolicitud>();
        public string Id { get; } = Guid.CreateVersion7().ToString("D");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/ListarConciliacionesBancarias", StringComparison.Ordinal) == true)
            {
                byte[] bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                ListarConciliacionesBancariasSolicitud solicitud = ListarConciliacionesBancariasSolicitud.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
                await Solicitudes.Writer.WriteAsync(solicitud, cancellationToken);
                var resultado = new ListadoTesoreriaRespuesta
                {
                    Exito = true,
                    Pagina = solicitud.Pagina,
                    TotalRegistros = 9,
                };
                resultado.Filas.Add(new FilaListadoTesoreriaContrato
                {
                    Id = Id,
                    Referencia = "••••2355",
                    Nombre = "Entidad de prueba",
                    Periodo = "2026-12",
                    Estado = "PENDIENTE",
                });
                return ContratosGrpcPrueba.Enmarcar(resultado);
            }

            if (request.RequestUri?.AbsolutePath.EndsWith("/ListarCuentasInstitucionales", StringComparison.Ordinal) == true)
            {
                return ContratosGrpcPrueba.Enmarcar(new ListadoTesoreriaRespuesta { Exito = true, Pagina = 1 });
            }

            Assert.EndsWith("/ConsultarConciliacionBancaria", request.RequestUri?.AbsolutePath, StringComparison.Ordinal);
            byte[] consulta = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Assert.Equal(Id, ConsultarConciliacionBancariaSolicitud.Parser.ParseFrom(consulta, 5, consulta.Length - 5).ConciliacionId);
            return ContratosGrpcPrueba.Enmarcar(new ConsultarConciliacionBancariaRespuesta
            {
                Exito = true,
                Conciliacion = new ConciliacionBancariaContrato { ConciliacionId = Id, CuentaInstId = Id, Periodo = "2026-12" },
            });
        }
    }
}
