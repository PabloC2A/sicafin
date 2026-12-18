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
    public async Task RespuestaTardiaDePropietaria_NoSobrescribeLaSeleccionTrasEditarLaBusqueda()
    {
        using var cancelacion = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var respuesta = new TaskCompletionSource<SocioRapidoEncontrado?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var revision = 1;
        var revisionActual = 1;
        var textoActual = "0991234567";
        SocioRapidoEncontrado? seleccion = null;

        var aplicacion = Task.Run(async () =>
        {
            var persona = await respuesta.Task;
            if (PantallaGarantiasYGarantesViewModel.PuedeAplicarRespuestaPropietaria(
                    revision, revisionActual, "0991234567", textoActual, cancelacion.Token))
            {
                seleccion = persona;
            }
        }, TestContext.Current.CancellationToken);

        textoActual = "1791234567001";
        revisionActual++;
        cancelacion.Cancel();
        respuesta.SetResult(new SocioRapidoEncontrado("persona-anterior", "Persona anterior", "0991234567", "PA"));
        await aplicacion;

        Assert.Null(seleccion);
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
