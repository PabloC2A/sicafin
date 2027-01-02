using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Aportaciones;

[Trait("Categoria", "Escritorio")]
public sealed class RecaudacionCompuestaFase6Pruebas
{
    [Fact]
    public async Task SocioEditadoInvalidaLasTresOperaciones()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaRecaudacionCompuestaViewModel(canal);
        await modelo.BuscadorSocio.SeleccionarAsync(new OpcionBusquedaSocio(
            "persona", "socio", "001", "C", "documento", "Ana Pérez", "ACTIVO"));
        Assert.Equal("socio", modelo.SocioRecaudacionId);
        Assert.Equal("socio", modelo.SocioAportacionId);
        Assert.Equal("socio", modelo.SocioFondoId);

        modelo.BuscadorSocio.Texto = "otra búsqueda";
        Assert.Empty(modelo.SocioRecaudacionId);
        Assert.Empty(modelo.SocioAportacionId);
        Assert.Empty(modelo.SocioFondoId);
    }

    [Fact]
    public Task PantallaPresentaBuscadorYPaginadoresDeOcho() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaRecaudacionCompuestaViewModel(canal);
        var vista = new PantallaRecaudacionCompuesta { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = 1080, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Single(vista.GetVisualDescendants().OfType<BuscadorSocioPredictivo>());
            Assert.Equal(8, modelo.TablaPoliticas.Paginador.TamanoPagina);
            Assert.Equal(8, modelo.TablaProductosAportacion.Paginador.TamanoPagina);
            Assert.Equal(8, modelo.TablaFondos.Paginador.TamanoPagina);
        }
        finally
        {
            ventana.Close();
        }

        return Task.CompletedTask;
    });
}
