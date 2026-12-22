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
    [Fact]
    public Task NotaNoConfirmaSiCambioLaCuenta() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaNotasDebitoCreditoViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var cuenta = Guid.CreateVersion7().ToString("D");
        modelo.CuentaAhorroId = cuenta;
        modelo.NumeroCuenta = "000012345";
        modelo.TipoNota = "CREDITO";
        modelo.MontoTexto = "30.00";
        modelo.Motivo = "Corrección de abono";
        modelo.DocumentoSoporte = "OF-221";
        modelo.RegistrarNotaCommand.Execute(null);
        Assert.True(modelo.MostrarConfirmacion);
        Assert.Contains("Crédito", modelo.ResumenConfirmacion, StringComparison.Ordinal);
        Assert.DoesNotContain("CREDITO", modelo.ResumenConfirmacion, StringComparison.Ordinal);
        Assert.DoesNotContain(cuenta, modelo.ResumenConfirmacion, StringComparison.Ordinal);
        modelo.NumeroCuenta = "000098765";
        await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
        Assert.False(modelo.MostrarConfirmacion);
        Assert.Empty(modelo.ResumenNota);
    });

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task HistorialDeNotasPobladoEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaNotasDebitoCreditoViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.PaginadorNotas.RefrescarFuente([
            new("NC-000001", "AS-000012", "000012345", "Crédito", "$ 1.234.567,89", "$ 2.345.678,90", "01/12/2026"),
        ]);
        var vista = new PantallaNotasDebitoCredito { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.True(tabla.AnchoContenido >= tabla.AnchoMinimoContenido);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
        }
        finally
        {
            ventana.Close();
        }

        return Task.CompletedTask;
    });
}
