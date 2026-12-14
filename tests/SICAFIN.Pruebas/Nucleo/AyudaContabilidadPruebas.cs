using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class AyudaContabilidadPruebas
{
    [Fact]
    public Task GuiasContables_BuscanPorTemaYConservanElAvancePorPantalla() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteBloqueado();
            using var canal = new CanalServicio(transporte);
            using var cuentas = new PantallaContabilidadViewModel(canal);
            using var asientos = new PantallaAsientosContablesViewModel(canal);
            using var reportes = new PantallaReportesContablesViewModel(canal);
            using var cierres = new PantallaCierresContablesViewModel(canal);
            using var modelo = new MainWindowViewModel { EstaAutenticado = true, Pantallas = [cuentas, asientos, reportes, cierres] };

            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.Equal(4, modelo.ResultadosAyuda.Count);
            Assert.All(modelo.ResultadosAyuda, resultado => Assert.True(resultado.EsGuia));

            modelo.AbrirBusquedaAyudaCommand.Execute(true);
            modelo.ConsultaAyuda = "BALÁNCE";
            var guiaReporte = Assert.Single(modelo.ResultadosAyuda, resultado => resultado.EsGuia);
            Assert.Same(reportes, guiaReporte.Pantalla);
            modelo.ElegirResultadoAyudaCommand.Execute(guiaReporte);
            Assert.Contains("reportes", modelo.TituloAyuda, StringComparison.OrdinalIgnoreCase);
            modelo.AvanzarAyudaCommand.Execute(null);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);

            modelo.CerrarAyudaCommand.Execute(null);
            modelo.AbrirAsistenteCommand.Execute(null);
            var guiaCierre = Assert.Single(modelo.ResultadosAyuda, resultado => ReferenceEquals(resultado.Pantalla, cierres));
            modelo.ElegirResultadoAyudaCommand.Execute(guiaCierre);
            Assert.Equal("Paso 1 de 4", modelo.ProgresoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);
            modelo.ElegirResultadoAyudaCommand.Execute(guiaReporte);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);

            modelo.Pantallas = [cuentas, asientos, cierres];
            Assert.False(modelo.MostrarAyudaEscritorio);
            modelo.ElegirResultadoAyudaCommand.Execute(guiaReporte);
            Assert.False(modelo.MostrarAyudaEscritorio);

            modelo.AbrirPantallaCommand.Execute(cuentas);
            var ventana = new MainWindow { DataContext = modelo };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var contextual = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), boton =>
                    boton.IsEffectivelyVisible && Equals(boton.Content, "Guía de esta pantalla"));
                contextual.Command!.Execute(null);
                Assert.Contains("plan de cuentas", modelo.TituloAyuda, StringComparison.OrdinalIgnoreCase);
                modelo.CerrarAyudaCommand.Execute(null);
                modelo.AbrirSeccionCommand.Execute("Inicio");
                Dispatcher.UIThread.RunJobs();
                Assert.Null(modelo.ComandoGuiaPagina);
                Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Guía de esta pantalla"));
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Theory]
    [InlineData("ARQUÉO", typeof(PantallaTurnosCajaViewModel))]
    [InlineData("PÁDRON", typeof(PantallaSociosViewModel))]
    [InlineData("CÓBRO", typeof(PantallaCobrosVentanillaViewModel))]
    public void GuiasOperativas_SoloAparecenParaPantallasAutorizadas(string consulta, Type destino)
    {
        using var transporte = new TransporteBloqueado();
        using var canal = new CanalServicio(transporte);
        using var turnos = new PantallaTurnosCajaViewModel(canal);
        using var socios = new PantallaSociosViewModel(canal);
        using var cobros = new PantallaCobrosVentanillaViewModel(canal);
        using var modelo = new MainWindowViewModel { EstaAutenticado = true, Pantallas = [turnos, socios, cobros] };
        modelo.AbrirBusquedaAyudaCommand.Execute(true);
        modelo.ConsultaAyuda = consulta;

        var guia = Assert.Single(modelo.ResultadosAyuda, resultado => resultado.EsGuia);
        Assert.IsType(destino, guia.Pantalla);
        modelo.ElegirResultadoAyudaCommand.Execute(guia);
        Assert.Equal("Paso 1 de 4", modelo.ProgresoAyuda);
        modelo.AvanzarAyudaCommand.Execute(null);
        Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);
        Assert.Null(modelo.PantallaActiva);

        modelo.Pantallas = [];
        Assert.False(modelo.MostrarAyudaEscritorio);
        modelo.ElegirResultadoAyudaCommand.Execute(guia);
        Assert.False(modelo.MostrarAyudaEscritorio);
    }

    private sealed class TransporteBloqueado : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct) =>
            throw new InvalidOperationException("El asistente no consulta ni registra datos del servicio.");
    }
}
