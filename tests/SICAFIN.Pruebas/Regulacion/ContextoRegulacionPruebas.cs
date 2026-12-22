using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class ContextoRegulacionPruebas
{
    [Fact]
    public Task BajaNoEnviaRpcSiCambiaLaFilaConfirmada() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteSinEscritura();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-regulacion");
        using var pantalla = new PantallaParametrosYFeriadosViewModel(canal);
        pantalla.CambiarUsuario(Guid.CreateVersion7());
        var id = Guid.CreateVersion7().ToString("D");
        var original = new FilaTexto("01/01/2027", "Año Nuevo", Id: id);
        var siguiente = new FilaTexto("02/01/2027", "Feriado local", Id: Guid.CreateVersion7().ToString("D"));
        pantalla.TablaFeriados.Cargar([original, siguiente]);
        pantalla.TablaFeriados.Seleccionada = original;
        pantalla.BajaFeriadoHasta = "2027-02-01";
        pantalla.SolicitarBajaFeriadoCommand.Execute(null);
        Assert.True(pantalla.MostrarConfirmacion);
        Assert.DoesNotContain(id, pantalla.ResumenConfirmacion, StringComparison.Ordinal);
        pantalla.TablaFeriados.Seleccionada = siguiente;
        await pantalla.ConfirmarOperacionCommand.ExecuteAsync(null).WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, transporte.Llamadas);
    });

    [Fact]
    public Task SelectorNoPublicaArchivoSiSeDesmontaElPanel() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteSinEscritura();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-regulacion");
        using var pantalla = new PantallaManualCreditoViewModel(canal);
        pantalla.CambiarUsuario(Guid.CreateVersion7());
        pantalla.AbrirVersionarManualCommand.Execute(null);
        Assert.True(pantalla.MostrarFormularioFlotante);
        var vista = new PanelVersionarManualCredito { DataContext = new FormularioVersionarManualCredito(pantalla) };
        var ventana = new Window { Content = vista, Width = 900, Height = 700 };
        var ct = TestContext.Current.CancellationToken;
        var retorno = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inicio = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? elegir = null;
        try
        {
            ventana.Show();
            pantalla.ConectarArchivos(async (recibir, token) =>
            {
                inicio.SetResult();
                await retorno.Task.WaitAsync(ct);
                using var contenido = new MemoryStream([1, 2, 3]);
                await recibir("manual.pdf", contenido, token);
            }, static (_, _, _) => Task.FromResult(false));
            elegir = pantalla.ElegirArchivoManualCommand.ExecuteAsync(null);
            await inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            ventana.Content = null;
        }
        finally
        {
            try
            {
                ventana.Close();
            }
            finally
            {
                retorno.TrySetResult();
                try
                {
                    if (elegir is not null)
                    {
                        await elegir.WaitAsync(TimeSpan.FromSeconds(5));
                    }
                }
                finally
                {
                    Dispatcher.UIThread.RunJobs();
                }
            }
        }

        Assert.Null(pantalla.NombreArchivoCargado);
    });

    [Fact]
    public Task ConsultaTardiaDelManualNoRestauraElFiltroAnterior() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var ct = TestContext.Current.CancellationToken;
        using var transporte = new TransporteConsultaTardia(ct);
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-regulacion");
        using var pantalla = new PantallaManualCreditoViewModel(canal);
        pantalla.CambiarUsuario(Guid.CreateVersion7());
        pantalla.FechaReferencia = "2026-12-01";
        var consulta = pantalla.ConsultarManualCommand.ExecuteAsync(null);
        try
        {
            await transporte.Inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            pantalla.FechaReferencia = "2027-01-01";
        }
        finally
        {
            transporte.Responder.TrySetResult();
        }

        await consulta.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Empty(pantalla.ResumenManual);
        Assert.True(pantalla.TablaHistorial.Paginador.Vacio);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ConfirmacionDeProductoNoEnviaRpcTrasCambiarResolucion(bool retiro) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSinEscritura();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-regulacion");
            using var pantalla = new PantallaProductosCreditoViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            var fila = new PantallaProductosCreditoViewModel.FilaProducto(Guid.CreateVersion7().ToString("D"),
                "CR-01", "Crédito", "Francés", "10 %", "$ 500", "Activo", string.Empty);
            pantalla.GestionarProductoCommand.Execute(fila);
            pantalla.GestionResolucionId = Guid.CreateVersion7().ToString("D");
            var comando = retiro ? pantalla.SolicitarRetiroCommand : pantalla.SolicitarSuspensionCommand;
            comando.Execute(null);
            Assert.True(pantalla.MostrarConfirmacion);
            pantalla.GestionResolucionId = Guid.CreateVersion7().ToString("D");
            await pantalla.ConfirmarOperacionCommand.ExecuteAsync(null).WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, transporte.Llamadas);
        });

    private sealed class TransporteConsultaTardia(CancellationToken cancelacionPrueba) : HttpMessageHandler
    {
        public TaskCompletionSource Inicio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Responder { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Inicio.SetResult();
            // La respuesta tardía ignora el token del RPC, no el de la prueba.
            await Responder.Task.WaitAsync(cancelacionPrueba);
            var manual = new ManualCreditoDatos();
            manual.HistorialVersiones.Add(new VersionManualCreditoDatos { Version = 3 });
            return ContratosGrpcPrueba.Enmarcar(new ConsultarManualCreditoRespuesta { Exito = true, Manual = manual });
        }
    }

    private sealed class TransporteSinEscritura : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            throw new InvalidOperationException("No se esperaba un RPC.");
        }
    }
}
