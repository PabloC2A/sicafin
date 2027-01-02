using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

public sealed partial class ContabilidadUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task ResultadosContablesPobladosEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var cuadre = new PantallaCuadreAuxiliaresViewModel(canal);
        using var presupuesto = new PantallaPresupuestoViewModel(canal);
        var usuario = Guid.CreateVersion7();
        cuadre.CambiarUsuario(usuario);
        presupuesto.CambiarUsuario(usuario);
        cuadre.PaginadorPartidas.RefrescarFuente([
            new("Ahorros", "210105", "Depósitos de ahorro a la vista", "$ 200,00", "$ 100,00", "$ 100,00", "No", "Mayor"),
        ]);
        presupuesto.PaginadorEjecucion.RefrescarFuente([
            new(usuario.ToString("D"), "510105", "Gastos de personal y beneficios", 3, "$ 200,00", "$ 100,00", "$ 100,00", "50 %"),
        ]);
        VerificarAnchoConsulta(new PantallaCuadreAuxiliares { DataContext = cuadre }, ancho);
        VerificarAnchoConsulta(new PantallaPresupuesto { DataContext = presupuesto }, ancho);
        return Task.CompletedTask;
    });

    private static void VerificarAnchoConsulta(UserControl vista, int ancho)
    {
        var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
            var lista = Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>());
            Assert.Single(lista.Items);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.True(tabla.AnchoContenido >= tabla.AnchoMinimoContenido);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
        }
        finally
        {
            ventana.Close();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ConsultaAnteriorNoRepueblaPresupuesto(bool desmontar) => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransportePresupuestoTardio();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-presupuesto");
        using var modelo = new PantallaPresupuestoViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.EjercicioEjecucionId = Guid.CreateVersion7().ToString("D");
        var consulta = modelo.ConsultarEjecucionPresupuestoCommand.ExecuteAsync(null);
        await transporte.Inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        if (desmontar)
        {
            modelo.AlDesmontarVista();
        }
        else
        {
            modelo.MesEjecucionTexto = "4";
        }

        transporte.Responder.TrySetResult();
        await consulta.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Empty(modelo.ResumenEjecucion);
        Assert.True(modelo.PaginadorEjecucion.Vacio);
    });

    private sealed class TransportePresupuestoTardio : HttpMessageHandler
    {
        public TaskCompletionSource Inicio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Responder { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ConsultarEjecucionPresupuesto", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            Inicio.TrySetResult();
            await Responder.Task;
            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                "Contabilidad.EjecucionPresupuestoRespuesta", ("exito", true), ("anio", 2026)));
        }
    }

    [Fact]
    public void PartidaPresupuestariaSinEtiquetaNoExponeUuid()
    {
        var id = Guid.CreateVersion7().ToString("D");
        var fila = new FilaPartidaPresupuestoEntrada(id, 3, 12500, "$125.00");

        Assert.Equal("Cuenta seleccionada", fila.CuentaMostrar);
        Assert.DoesNotContain(id, fila.CuentaMostrar, StringComparison.Ordinal);
    }
}
