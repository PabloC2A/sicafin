using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Seeds;

namespace SICAFIN.Tests.Infrastructure;

/// <summary>
/// Los roles que siembra la instalación. Quién puede corregir un depósito o un retiro: el cajero que lo registró (en su
/// turno), y el gerente y el administrador. El contador no: no opera la ventanilla.
/// </summary>
public sealed class SeedRolesTests
{
    [Fact]
    public void AdministradorCompletoAnterior_RecuperaInicio_UnaSolaVez()
    {
        var anteriores = Permisos.Todos().Except([Permisos.InicioInstitucional, Permisos.InicioMayoresAhorros]).ToArray();
        var rol = Rol.Crear("Administrador", anteriores);
        var id = rol.Id;
        Assert.True(SeedRoles.ActualizarAdministradorAnterior(rol));
        Assert.Equal(id, rol.Id);
        Assert.True(rol.TienePermiso(Permisos.InicioInstitucional));
        Assert.True(rol.TienePermiso(Permisos.InicioMayoresAhorros));
        Assert.False(SeedRoles.ActualizarAdministradorAnterior(rol));
        Assert.Equal(Permisos.Todos().Count, rol.Permisos.Count);
    }

    [Theory]
    [InlineData("Administrador", false, true)]
    [InlineData("Administrador", true, false)]
    [InlineData("Coordinación", false, false)]
    public void Actualizacion_NoAmpliaRolesRestringidosPersonalizadosOInactivos(string nombre, bool desactivado, bool restringido)
    {
        var permisos = Permisos.Todos().Except([Permisos.InicioInstitucional, Permisos.InicioMayoresAhorros]).ToList();
        if (restringido) permisos.Remove(Permisos.CreditosAprobar);
        var rol = Rol.Crear(nombre, permisos);
        if (desactivado) rol.Desactivar();
        Assert.False(SeedRoles.ActualizarAdministradorAnterior(rol));
        Assert.DoesNotContain(Permisos.InicioInstitucional, rol.Permisos);
        Assert.DoesNotContain(Permisos.InicioMayoresAhorros, rol.Permisos);
    }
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
