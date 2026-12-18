using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Credito;

[Trait("Categoria", "Escritorio")]
public sealed class GarantiasUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task TablasPobladasDistribuyenElAncho(int ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var garantias = new PantallaGarantiasYGarantesViewModel(canal);
            using var cobranza = new PantallaCobranzaYPrecancelacionViewModel(canal);
            garantias.CambiarUsuario(Guid.CreateVersion7());
            cobranza.CambiarUsuario(Guid.CreateVersion7());
            var id = Guid.CreateVersion7().ToString("D");
            garantias.PaginadorGarantias.RefrescarFuente([
                new(id, "Garantía · AB1234", id, "Hipoteca", "R-104", "$ 1.000,00",
                    "$ 800,00", "$ 600,00", "01/12/2026", "Perito de prueba"),
            ]);
            garantias.PaginadorGarantes.RefrescarFuente([
                new(id, "Garante · AB1234", id, id, "María de los Ángeles Andrade", "20 %", "$ 200,00", "Activo", id),
            ]);
            cobranza.PaginadorMora.RefrescarFuente([
                new(id, "OP-000168", id, "S-104", "María de los Ángeles Andrade", "$ 1.000,00",
                    "$ 200,00", 45, 2, "EN_MORA", "PREVENTIVA", "No", "01/12/2026"),
            ]);

            var vistaGarantias = new PantallaGarantiasYGarantes { DataContext = garantias };
            VerificarTabla(vistaGarantias, ancho);
            garantias.IndicePestana = 1;
            VerificarTabla(vistaGarantias, ancho);
            VerificarTabla(new PantallaCobranzaYPrecancelacion { DataContext = cobranza }, ancho);
            return Task.CompletedTask;
        });

    private static void VerificarTabla(UserControl vista, int ancho)
    {
        var ventana = new Window { Content = vista, Width = ancho, Height = 1000 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>()
, control => control.IsEffectivelyVisible);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.True(tabla.AnchoContenido >= tabla.AnchoMinimoContenido);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
        }
        finally
        {
            ventana.Content = null;
            ventana.Close();
        }
    }

    [Fact]
    public Task PantallaGarantias_UsaBuscadorDeSocioYProgresoAccesible()
    {
        return SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = new PantallaGarantiasYGarantesViewModel(canal);
            var vista = new PantallaGarantiasYGarantes { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1080, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                var progreso = Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Equal("Procesando garantías y garantes", AutomationProperties.GetName(progreso));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(progreso));
                var buscador = Assert.Single(vista.GetLogicalDescendants().OfType<BuscadorSocioPredictivo>());
                Assert.Same(modelo.BuscadorSocioGarante, buscador.Modelo);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task EditarDocumentoCancelaLaBusquedaPropietariaEnCurso() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransportePropietariaPendiente();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-garantias");
        using var modelo = new PantallaGarantiasYGarantesViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.IdentificacionPropietariaBusqueda = "0991234567";

        var busqueda = modelo.BuscarPersonaPropietariaCommand.ExecuteAsync(null);
        await transporte.Iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        modelo.IdentificacionPropietariaBusqueda = "1791234567001";
        await busqueda.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(transporte.Cancelada.Task.IsCompletedSuccessfully);
        Assert.Null(modelo.PersonaPropietariaEncontrada);
        Assert.Empty(modelo.PersonaPropietariaId);
    });

    private sealed class TransportePropietariaPendiente : HttpMessageHandler
    {
        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var registro = cancellationToken.Register(() => Cancelada.TrySetResult());
            Iniciada.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("La búsqueda debía cancelarse.");
        }
    }

    [Fact]
    public void Liberacion_DescartaConfirmacionSiCambioElCreditoEfectivoOFilaSeleccionada()
    {
        Assert.False(PantallaGarantiasYGarantesViewModel.ContextoLiberacionVigente(
            "credito-de-sesion", null, "credito-de-sesion-actualizado", null));
        Assert.False(PantallaGarantiasYGarantesViewModel.ContextoLiberacionVigente(
            "credito-seleccionado", "garantia-anterior", "credito-seleccionado", "garantia-nueva"));
        Assert.True(PantallaGarantiasYGarantesViewModel.ContextoLiberacionVigente(
            "credito-seleccionado", "garantia-seleccionada", "credito-seleccionado", "garantia-seleccionada"));
    }
}
