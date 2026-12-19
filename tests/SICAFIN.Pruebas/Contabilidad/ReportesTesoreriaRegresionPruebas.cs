using System.Net.Http;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class ReportesTesoreriaRegresionPruebas
{
    [Theory]
    [InlineData("ZIP", "ZIP")]
    [InlineData("ZIP_XML_MD5", "ZIP · XML y MD5")]
    [InlineData("XML_UAFE", "XML UAFE")]
    public void FormatoSeleccionado_ConservaCodigoYEtiqueta(string codigo, string etiqueta)
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        var opcion = Assert.Single(modelo.OpcionesFormato, x => x.Codigo == codigo);
        modelo.FormatoSeleccionado = opcion;
        Assert.Equal(codigo, modelo.FormatoEstructura);
        Assert.Equal(etiqueta, modelo.FormatoSeleccionado?.Etiqueta);
    }

    [Theory]
    [InlineData("DIFERENCIA", true)]
    [InlineData("NO_CUADRA", true)]
    [InlineData("INCONSISTENTE", true)]
    [InlineData("CUADRA", false)]
    public void ResultadoCuadre_IdentificaDiferencias(string resultado, bool diferencia)
    {
        var fila = new FilaResultadoCuadreTabla("", "", "", "", "", resultado);
        Assert.Equal(diferencia, fila.TieneDiferencia);
    }

    [Fact]
    public void Entidad_LimpiezaDeSelectorConservaTipo()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaEntidadesYCuentasViewModel(canal);
        Assert.Empty(modelo.EntidadesSesion);
        modelo.TipoEntidadVisible = null!;
        modelo.TipoNuevaEntidadVisible = null!;
        Assert.Equal("BANCO", modelo.TipoEntidad);
        Assert.Equal("BANCO", modelo.TipoNuevaEntidad);
    }

    [Fact]
    public async Task Reportes_FiltrosYComandosTrasLiberarNoAccedenATokenLiberado()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        var modelo = new PantallaReportesContablesViewModel(canal);
        modelo.Dispose();
        modelo.FechaCorteBasico = "01/01/2026";
        modelo.FechaCorteOtro = "01/01/2026";
        modelo.FechaCorteStreaming = "01/01/2026";
        await modelo.ConsultarBasicoCommand.ExecuteAsync(null);
        await modelo.ConsultarOtroCommand.ExecuteAsync(null);
        await modelo.ConsultarStreamingCommand.ExecuteAsync(null);
        await modelo.ImprimirStreamingCommand.ExecuteAsync(null);
        await modelo.ExportarStreamingPdfCommand.ExecuteAsync(null);
        Assert.False(modelo.Ocupado);
        Assert.Empty(modelo.PaginadorBasico.Elementos);
        Assert.Empty(modelo.PaginadorOtro.Elementos);
        Assert.Empty(modelo.PaginadorStreaming.Elementos);
        modelo.Dispose();
    }
}
