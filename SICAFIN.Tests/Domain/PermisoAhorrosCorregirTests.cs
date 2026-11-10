using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// El permiso para corregir un depósito o un retiro existe en el catálogo y es distinto del de operar. A qué roles se
/// concede lo fija la siembra (ver <c>SeedRolesTests</c>).
/// </summary>
public sealed class PermisoAhorrosCorregirTests
{
    [Fact]
    public void ElPermisoEstaEnElCatalogo() =>
        Assert.Contains(Permisos.AhorrosCorregir, Permisos.Todos());

    [Fact]
    public void ElPermisoNoSeConfundeConElDeOperar() =>
        Assert.NotEqual(Permisos.AhorrosOperar, Permisos.AhorrosCorregir);
}
