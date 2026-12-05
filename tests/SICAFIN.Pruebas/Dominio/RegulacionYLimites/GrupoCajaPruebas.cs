using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;
namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-107")]
public sealed class GrupoCajaPruebas
{
    [Fact]
    public void RequisitosSeleccionaSoloCargoYVigenciaDelGrupo()
    {
        var grupo = Guid.NewGuid();
        var fecha = new DateOnly(2026, 1, 1);
        var vigente = new RequisitoCargo(Guid.NewGuid(), grupo, "VOCAL", "SER_SOCIO", fecha, fecha);
        var otroGrupo = new RequisitoCargo(Guid.NewGuid(), Guid.NewGuid(), "VOCAL", "SER_SOCIO", fecha, null);
        var otroCargo = new RequisitoCargo(Guid.NewGuid(), grupo, "REPRESENTANTE_LEGAL", "SER_SOCIO", fecha, null);
        var vencido = new RequisitoCargo(Guid.NewGuid(), grupo, "VOCAL", "SER_SOCIO", fecha.AddDays(-2), fecha.AddDays(-1));
        var caja = GrupoCaja.Crear(grupo, "G1", new Dinero(0), new Dinero(100), 3, 3, Guid.NewGuid(), [vigente, otroGrupo, otroCargo, vencido]).Valor;
        Assert.Equal([vigente], caja.Requisitos("VOCAL", fecha));
    }
    [Fact]
    public void RechazaRangoDeActivosInvertido()
    {
        var resultado = GrupoCaja.Crear(Guid.NewGuid(), "G1", new Dinero(100), new Dinero(99), 3, 3, Guid.NewGuid(), []);
        Assert.True(resultado.EsFallo);
    }
}
