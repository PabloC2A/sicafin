using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-63")]
public sealed class FeriadoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-7")]
    public void Corregir_CierraVersionAnteriorYGeneraNuevaVersion()
    {
        var original = Feriado.Crear(
            Guid.CreateVersion7(),
            new DateOnly(2026, 12, 6),
            "Fundación de Quito",
            AmbitoFeriado.Local,
            new DateOnly(2026, 1, 1)).Valor;

        var correccion = original.Corregir(
            Guid.CreateVersion7(),
            new DateOnly(2026, 12, 4),
            "Fundación de Quito (trasladado)",
            AmbitoFeriado.Local,
            new DateOnly(2026, 11, 26),
            null,
            null);

        Assert.True(correccion.EsExito);
        Assert.Equal(new DateOnly(2026, 11, 25), original.VigenteHasta);
        Assert.Equal(new DateOnly(2026, 12, 4), correccion.Valor.NuevoFeriado.Fecha);
        Assert.Null(correccion.Valor.NuevoFeriado.VigenteHasta);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-7")]
    public void DarDeBaja_FijaVigenteHastaYRechazaSegundaBaja()
    {
        var feriado = Feriado.Crear(
            Guid.CreateVersion7(),
            new DateOnly(2026, 8, 10),
            "Primer Grito de Independencia",
            AmbitoFeriado.Nacional,
            new DateOnly(2026, 1, 1)).Valor;

        var primeraBaja = feriado.DarDeBaja(new DateOnly(2026, 7, 1));
        Assert.True(primeraBaja.EsExito);
        Assert.Equal(new DateOnly(2026, 7, 1), feriado.VigenteHasta);
        Assert.False(feriado.EstaVigenteEnSuFecha());

        var segundaBaja = feriado.DarDeBaja(new DateOnly(2026, 7, 15));
        Assert.True(segundaBaja.EsFallo);
        Assert.Equal(CodigosError.Dat004, segundaBaja.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-9")]
    public void RequiereAvisoAnioSiguiente_DesdePrimeroDeDiciembreSinFeriadosDelAnioSiguiente_DevuelveTrue()
    {
        var feriado2026 = Feriado.Crear(
            Guid.CreateVersion7(),
            new DateOnly(2026, 12, 25),
            "Navidad",
            AmbitoFeriado.Nacional,
            new DateOnly(2026, 1, 1)).Valor;

        Assert.False(Feriado.RequiereAvisoAnioSiguiente(new DateOnly(2026, 11, 30), [feriado2026]));
        Assert.True(Feriado.RequiereAvisoAnioSiguiente(new DateOnly(2026, 12, 1), [feriado2026]));

        var feriado2027 = Feriado.Crear(
            Guid.CreateVersion7(),
            new DateOnly(2027, 1, 1),
            "Año Nuevo",
            AmbitoFeriado.Nacional,
            new DateOnly(2027, 1, 1)).Valor;

        Assert.False(Feriado.RequiereAvisoAnioSiguiente(new DateOnly(2026, 12, 1), [feriado2026, feriado2027]));
    }
}
