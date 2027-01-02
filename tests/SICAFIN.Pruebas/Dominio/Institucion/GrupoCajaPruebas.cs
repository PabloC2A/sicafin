using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Pruebas.Dominio.Institucion;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-107")]
public sealed class GrupoCajaPruebas
{
    [Fact]
    public void RequisitosSeleccionaSoloCargoYVigenciaDelGrupo()
    {
        var grupo = Guid.CreateVersion7();
        var fecha = new DateOnly(2026, 1, 1);
        var vigente = new RequisitoCargo(Guid.CreateVersion7(), grupo, "VOCAL", "SER_SOCIO", fecha, fecha);
        var otroGrupo = new RequisitoCargo(Guid.CreateVersion7(), Guid.CreateVersion7(), "VOCAL", "SER_SOCIO", fecha, null);
        var otroCargo = new RequisitoCargo(Guid.CreateVersion7(), grupo, "REPRESENTANTE_LEGAL", "SER_SOCIO", fecha, null);
        var vencido = new RequisitoCargo(Guid.CreateVersion7(), grupo, "VOCAL", "SER_SOCIO", fecha.AddDays(-2), fecha.AddDays(-1));
        var caja = GrupoCaja.Crear(grupo, "G1", new Dinero(0), new Dinero(100), 3, 3, Guid.CreateVersion7(), [vigente, otroGrupo, otroCargo, vencido]).Valor;
        Assert.Equal([vigente], caja.Requisitos("VOCAL", fecha));
    }
    [Fact]
    public void RechazaRangoDeActivosInvertido()
    {
        var resultado = GrupoCaja.Crear(Guid.CreateVersion7(), "G1", new Dinero(100), new Dinero(99), 3, 3, Guid.CreateVersion7(), []);
        Assert.True(resultado.EsFallo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-106")]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    public void ExigeCaucion_DetectaRequisitoVigentePorCargo()
    {
        var grupoId = Guid.CreateVersion7();
        var fecha = new DateOnly(2026, 11, 26);
        var caucion = new RequisitoCargo(Guid.CreateVersion7(), grupoId, "REPRESENTANTE_LEGAL", "CAUCION", fecha.AddDays(-10), null);
        var serSocio = new RequisitoCargo(Guid.CreateVersion7(), grupoId, "VOCAL", "SER_SOCIO", fecha.AddDays(-10), null);
        var grupo = GrupoCaja.Crear(grupoId, "G2", Dinero.DeCentavos(10_000_001), Dinero.DeCentavos(40_000_000), 3, 3, Guid.CreateVersion7(), [caucion, serSocio]).Valor;

        Assert.True(grupo.ExigeCaucion("REPRESENTANTE_LEGAL", fecha));
        Assert.False(grupo.ExigeCaucion("VOCAL", fecha));
        Assert.False(grupo.ExigeCaucion("REPRESENTANTE_LEGAL", fecha.AddDays(-11)));
    }
}
