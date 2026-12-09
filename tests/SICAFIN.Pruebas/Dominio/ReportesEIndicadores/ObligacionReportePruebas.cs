using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Reportes;

namespace SICAFIN.Pruebas.Dominio.ReportesEIndicadores;

[Trait("Historia", "SCRUM-116")]
public sealed class ObligacionReportePruebas
{
    private static readonly Guid EnteId = Guid.CreateVersion7();
    private static readonly Guid NormaId = Guid.CreateVersion7();

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-1")]
    public void Crear_ObligacionMensualYPorEvento_ValidaPlazosYFormatos()
    {
        var mensual = ObligacionReporte.Crear(
            EnteId,
            NormaId,
            null,
            "RESU-PRU",
            PeriodicidadReporte.Mensual,
            15,
            0,
            FormatoReporte.XmlUafe);
        Assert.True(mensual.EsExito);
        Assert.Equal("MENSUAL", mensual.Valor.PeriodicidadComoTexto());
        Assert.Equal("XML_UAFE", mensual.Valor.FormatoComoTexto());

        var eventoSinPlazo = ObligacionReporte.Crear(
            EnteId,
            NormaId,
            null,
            "ROS-PRU",
            PeriodicidadReporte.PorEvento,
            null,
            0,
            FormatoReporte.XmlUafe);
        Assert.True(eventoSinPlazo.EsFallo);
        Assert.Equal("E-REP-OBL-PLAZO", eventoSinPlazo.Error.Codigo);

        var eventoValido = ObligacionReporte.Crear(
            EnteId,
            NormaId,
            null,
            "ROS-PRU",
            PeriodicidadReporte.PorEvento,
            null,
            4,
            FormatoReporte.XmlUafe);
        Assert.True(eventoValido.EsExito);
        Assert.Equal(4, eventoValido.Valor.PlazoDiasEvento);
    }
}
