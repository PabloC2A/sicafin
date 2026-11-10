using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Seeds;

namespace SICAFIN.Tests.Infrastructure;

/// <summary>
/// Los roles que siembra la instalación. Quién puede corregir un depósito o un retiro: el cajero que lo registró (en su
/// turno), y el gerente y el administrador. El contador no: no opera la ventanilla.
/// </summary>
public sealed class SeedRolesTests
{
    private static string[] PermisosDe(string rol) => SeedRoles.Roles.Single(r => r.Nombre == rol).Permisos;

    [Theory]
    [InlineData("Administrador", true)]
    [InlineData("Gerente", true)]
    [InlineData("Cajero", true)]
    [InlineData("Contador", false)]
    public void ElPermisoSeConcedeSoloAQuienOperaLaVentanilla(string rol, bool concedido) =>
        Assert.Equal(concedido, PermisosDe(rol).Contains(Permisos.AhorrosCorregir));

    [Theory]
    [InlineData("Administrador", true)]
    [InlineData("Gerente", true)]
    [InlineData("Cajero", false)]
    [InlineData("Contador", false)]
    public void BloquearCuentasYRetenerFondos_LoHacenQuienesControlan_NoLaVentanilla(string rol, bool concedido) =>
        Assert.Equal(concedido, PermisosDe(rol).Contains(Permisos.AhorrosBloquear));
}
