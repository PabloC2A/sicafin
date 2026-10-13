using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Seeds;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Quién puede corregir un depósito o un retiro: el cajero que lo registró (en su turno), y el gerente y el administrador.
/// El contador no: no opera la ventanilla.
/// </summary>
public sealed class PermisoAhorrosCorregirTests
{
    private static string[] PermisosDe(string rol) => SeedRoles.Roles.Single(r => r.Nombre == rol).Permisos;

    [Theory]
    [InlineData("Administrador", true)]
    [InlineData("Gerente", true)]
    [InlineData("Cajero", true)]
    [InlineData("Contador", false)]
    public void ElPermisoSeConcedeSoloAQuienOperaLaVentanilla(string rol, bool concedido) =>
        Assert.Equal(concedido, PermisosDe(rol).Contains(Permisos.AhorrosCorregir));

    [Fact]
    public void ElPermisoEstaEnElCatalogo() =>
        Assert.Contains(Permisos.AhorrosCorregir, Permisos.Todos());

    [Fact]
    public void ElPermisoNoSeConfundeConElDeOperar() =>
        Assert.NotEqual(Permisos.AhorrosOperar, Permisos.AhorrosCorregir);
}
