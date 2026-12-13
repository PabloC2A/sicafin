using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Pruebas.Dominio.PrevencionLavado;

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

    [Fact]
    [Trait("Historia", "SCRUM-112")]
    [Trait("Criterio", "SCRUM-112/CA-1")]
    public void PlanificarAnioYCapacitar_OficialVigenteCreaPlanYCapacitacionConCeroHorasYBloqueaSeparado()
    {
        var oficial = OficialCumplimiento.Designar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "INTERNO",
            "TITULAR",
            Guid.CreateVersion7(),
            "SEPS-OC-2026-010",
            new DateOnly(2026, 1, 10),
            24,
            "UAFE-010").Valor;

        var planRes = oficial.PlanificarAnio(Guid.CreateVersion7(), 2026, Guid.CreateVersion7());
        Assert.True(planRes.EsExito);
        Assert.Equal(2026, planRes.Valor.Anio);
        Assert.Equal(oficial.OficialId, planRes.Valor.OficialId);

        var asistente1 = Guid.CreateVersion7();
        var capRes = oficial.Capacitar(
            planRes.Valor,
            Guid.CreateVersion7(),
            "Inducción PLA clase B",
            new DateOnly(2026, 3, 15),
            horas: 0,
            [(asistente1, true)]);
        Assert.True(capRes.EsExito);
        Assert.Equal(0, capRes.Valor.Horas);
        Assert.Single(capRes.Valor.Asistentes);

        var dup = oficial.Capacitar(
            planRes.Valor,
            Guid.CreateVersion7(),
            "Taller duplicado",
            new DateOnly(2026, 4, 10),
            horas: 2,
            [(asistente1, true), (asistente1, false)]);
        Assert.True(dup.EsFallo);
        Assert.Equal(CapacitacionPla.CodigoErrorAsistenteDuplicado, dup.Error.Codigo);

        var anioInvalido = oficial.PlanificarAnio(Guid.CreateVersion7(), 1999);
        Assert.True(anioInvalido.EsFallo);
        Assert.Equal(PlanAnualPla.CodigoErrorAnio, anioInvalido.Error.Codigo);

        var separacionAnterior = oficial.Separar(new DateOnly(2025, 12, 31));
        Assert.True(separacionAnterior.EsFallo);
        Assert.Equal("E-PLA-OC-FECHA-SEPARACION", separacionAnterior.Error.Codigo);

        var avisoAnterior = oficial.Separar(
            new DateOnly(2026, 11, 26),
            fechaAvisoSalidaSeps: new DateOnly(2026, 11, 25));
        Assert.True(avisoAnterior.EsFallo);
        Assert.Equal("E-PLA-OC-FECHA-AVISO", avisoAnterior.Error.Codigo);

        Assert.True(oficial.Separar(new DateOnly(2026, 11, 26)).EsExito);
        var planSeparado = oficial.PlanificarAnio(Guid.CreateVersion7(), 2027);
        Assert.True(planSeparado.EsFallo);
        Assert.Equal("E-PLA-OC-NO-VIGENTE", planSeparado.Error.Codigo);
    }
}
