using System.Net.Http;
using Avalonia.Threading;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Ahorro;

[Trait("Categoria", "Escritorio")]
public sealed class AhorrosFase6Pruebas
{
    [Theory]
    [InlineData("VIGENTE", "JUDICIAL", true)]
    [InlineData("VIGENTE", "RETENCION_PLA", true)]
    [InlineData("VIGENTE", "GARANTE", false)]
    [InlineData("LIBERADO", "JUDICIAL", false)]
    public void TrasladoSoloDisponibleParaMedidasVigentesAplicables(string estado, string tipo, bool esperado)
    {
        var fila = new FilaBloqueoTabla("id", tipo, "", "", "", estado, "oficio", "");
        Assert.Equal(esperado, fila.PuedeTrasladar);
    }

    [Theory]
    [InlineData("ACTIVA", "Activa")]
    [InlineData("BLOQUEADA", "Bloqueada")]
    [InlineData("DESCONOCIDO", "Sin estado")]
    public void CuentaPresentaEstadoLegible(string estado, string etiqueta)
    {
        var fila = new FilaCuentaAhorroPadron("id", "123", "socio", "Titular", "Producto", "$ 0.00", estado, "2026-12-01");
        Assert.Equal(etiqueta, fila.EstadoVisible);
    }

    [Fact]
    public void AperturaUsaPaginadorDeOchoYNavegaADestinos()
    {
        using var transporte = new HttpClientHandler();
        using var canal = new CanalServicio(transporte);
        using var modelo = new PantallaAperturaAhorroViewModel(canal);
        var fila = new FilaCuentaAhorroPadron("cta-1", "001", "soc-1", "Ana Pérez", "Vista", "$ 10.00", "ACTIVA", "2026-12-01");
        var recibidos = new List<(DestinoCuentaAhorro Destino, FilaCuentaAhorroPadron Fila)>();
        modelo.SolicitarNavegacion = (destino, item) => recibidos.Add((destino, item));

        Assert.Equal(8, modelo.PaginadorCuentas.TamanoPagina);
        Assert.NotNull(modelo.BuscadorSocio);

        modelo.AbrirOperacionesCommand.Execute(fila);
        modelo.AbrirBloqueosCommand.Execute(fila);

        Assert.Equal(2, recibidos.Count);
        Assert.Equal(DestinoCuentaAhorro.Operaciones, recibidos[0].Destino);
        Assert.Equal(DestinoCuentaAhorro.Bloqueos, recibidos[1].Destino);
        Assert.Same(fila, recibidos[0].Fila);
        Assert.Same(fila, recibidos[1].Fila);
    }

    [Fact]
    public Task BloqueosAbreModalContextualDeFila() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var transporte = new HttpClientHandler();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-bloqueos-prueba");
        using var modelo = new PantallaBloqueosCuentaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        Dispatcher.UIThread.RunJobs();
        Assert.True(modelo.PuedeEditar);
        var fila = new FilaBloqueoTabla("blq-1", "RETENCION_PLA", "TOTAL", "$ 10.00", "$ 10.00", "VIGENTE", "OF-1", "");

        modelo.AbrirGestionBloqueoCommand.Execute(fila);
        var ratificar = Assert.IsType<FormularioGestionBloqueoCuenta>(modelo.ModeloFormularioFlotante);
        Assert.Equal(AccionGestionBloqueo.Ratificar, ratificar.Accion);

        modelo.AbrirLevantamientoBloqueoCommand.Execute(fila);
        var levantar = Assert.IsType<FormularioGestionBloqueoCuenta>(modelo.ModeloFormularioFlotante);
        Assert.Equal(AccionGestionBloqueo.Levantar, levantar.Accion);

        modelo.AbrirTrasladoBloqueoCommand.Execute(fila);
        var trasladar = Assert.IsType<FormularioGestionBloqueoCuenta>(modelo.ModeloFormularioFlotante);
        Assert.Equal(AccionGestionBloqueo.Trasladar, trasladar.Accion);

        return Task.CompletedTask;
    });
}
