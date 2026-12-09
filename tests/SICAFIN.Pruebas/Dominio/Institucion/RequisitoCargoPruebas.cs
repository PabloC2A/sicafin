using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;

using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-63")]
public sealed class RequisitoCargoPruebas
{
    private static readonly DateOnly FechaNorma = new(2025, 11, 20);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    public void NuevaVersion_CierraVersionAnteriorYProyectaARequisitoCargo()
    {
        var grupoId = Guid.CreateVersion7();
        var anterior = VersionRequisitoCargo.Crear(
            Guid.CreateVersion7(),
            grupoId,
            CargoRequisito.RepresentanteLegal,
            TipoRequisitoCargo.Caucion,
            Guid.CreateVersion7(),
            new DateOnly(2025, 11, 20),
            null,
            Ahora,
            EstadoVigenciaArticulo.Vigente,
            FechaNorma).Valor;

        var resultado = VersionRequisitoCargo.NuevaVersion(
            Guid.CreateVersion7(),
            grupoId,
            CargoRequisito.RepresentanteLegal,
            TipoRequisitoCargo.Caucion,
            Guid.CreateVersion7(),
            new DateOnly(2026, 12, 1),
            Ahora.AddDays(1),
            EstadoVigenciaArticulo.Vigente,
            FechaNorma,
            [anterior]);

        Assert.True(resultado.EsExito);
        Assert.Equal(new DateOnly(2026, 11, 30), anterior.VigenteHasta);
        var proyectado = resultado.Valor.NuevaVersion.ARequisitoCargo();
        Assert.Equal("REPRESENTANTE_LEGAL", proyectado.Cargo);
        Assert.Equal("CAUCION", proyectado.Requisito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-3")]
    public void Crear_ConArticuloDerogado_RechazaConEReg003()
    {
        var resultado = VersionRequisitoCargo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            CargoRequisito.Vocal,
            TipoRequisitoCargo.SerSocio,
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            null,
            Ahora,
            EstadoVigenciaArticulo.Derogado,
            FechaNorma);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Reg003, resultado.Error.Codigo);
    }
}
