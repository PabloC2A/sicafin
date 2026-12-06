using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-106")]
public sealed class OficialCumplimientoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-5")]
    public void Designar_CalculaVigenciaConParametroYPermiteCeroHoras()
    {
        var fechaCalif = new DateOnly(2026, 11, 26);
        var resultado = OficialCumplimiento.Designar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "interno",
            "titular",
            Guid.CreateVersion7(),
            "SEPS-OC-2026-001",
            fechaCalif,
            mesesVigenciaCalificacion: 24,
            codigoUafe: "UAFE-001",
            horasCapacitacionPla: 0);

        Assert.True(resultado.EsExito);
        Assert.Equal("INTERNO", resultado.Valor.Modalidad);
        Assert.Equal("TITULAR", resultado.Valor.Calidad);
        Assert.Equal(new DateOnly(2028, 11, 26), resultado.Valor.VigenciaHasta);
        Assert.Equal(0, resultado.Valor.HorasCapacitacionPla);
        Assert.True(resultado.Valor.EstaVigente);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-5")]
    public void Designar_RechazaModalidadCalidadCodigoYHorasInvalidas()
    {
        var fecha = new DateOnly(2026, 11, 26);
        Assert.Equal("E-PLA-OC-MODALIDAD", OficialCumplimiento.Designar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "EXTERNO", "TITULAR",
            Guid.CreateVersion7(), "SEPS-1", fecha, 24, "UAFE-1").Error.Codigo);

        Assert.Equal("E-PLA-OC-CALIDAD", OficialCumplimiento.Designar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "TERCERIZADO", "SUPLENTE",
            Guid.CreateVersion7(), "SEPS-1", fecha, 24, "UAFE-1").Error.Codigo);

        Assert.Equal("E-PLA-OC-CODIGO-UAFE", OficialCumplimiento.Designar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "INTERNO", "TITULAR",
            Guid.CreateVersion7(), "SEPS-1", fecha, 24, new string('X', 21)).Error.Codigo);

        Assert.Equal("E-PLA-OC-HORAS", OficialCumplimiento.Designar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "INTERNO", "TITULAR",
            Guid.CreateVersion7(), "SEPS-1", fecha, 24, "UAFE-1", horasCapacitacionPla: -1).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-2")]
    [Trait("Criterio", "SCRUM-106/CA-5")]
    public void Separar_RegistraFechaYAvisosYBloqueaDobleSeparacion()
    {
        var oficial = OficialCumplimiento.Designar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "TERCERIZADO",
            "TITULAR",
            Guid.CreateVersion7(),
            "SEPS-OC-002",
            new DateOnly(2026, 10, 1),
            24,
            "UAFE-002").Valor;

        var fechaSep = new DateOnly(2026, 11, 26);
        var sep = oficial.Separar(fechaSep, Guid.CreateVersion7(), fechaSep, Guid.CreateVersion7(), fechaSep, Guid.CreateVersion7());
        Assert.True(sep.EsExito);
        Assert.False(oficial.EstaVigente);
        Assert.Equal(fechaSep, oficial.FechaSeparacion);

        var segunda = oficial.Separar(fechaSep.AddDays(1));
        Assert.True(segunda.EsFallo);
        Assert.Equal("E-PLA-OC-YA-SEPARADO", segunda.Error.Codigo);
    }
}
