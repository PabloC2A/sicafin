using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// La entidad que asigna una cuenta a un rol de un producto de ahorro (y la de las actividades financieras): el canal de
/// pago solo vale para los fondos, el rol y la actividad deben existir y cambiar la cuenta conserva todo lo demás.
/// </summary>
public sealed class MapeoRolProductoTests
{
    private static readonly Guid Ventanilla = Guid.CreateVersion7();

    [Fact]
    public void Canal_SoloSeAdmiteEnLaReferenciaDeFondos()
    {
        var ex = Assert.Throws<DomainException>(() =>
            MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05", Ventanilla));

        Assert.Contains("canal", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Canal_EnReferenciaDeFondosSeGuardaComoCanalDelRol()
    {
        var mapeo = MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla);

        Assert.Equal(Ventanilla, mapeo.MedioPagoId);
        Assert.Equal(RolContableAhorro.ReferenciaFondos, mapeo.Rol);
    }

    [Fact]
    public void Rol_FueraDelEnum_SeRechazaEnLaEntidad()
    {
        Assert.Contains("El rol contable", Assert.Throws<DomainException>(() =>
            MapeoRolProducto.Crear(Guid.CreateVersion7(), (RolContableAhorro)99, "2.1.01.35.05")).Message);
    }

    [Fact]
    public void Actividad_FueraDelEnum_SeRechazaEnLaEntidad()
    {
        Assert.Contains("La actividad financiera", Assert.Throws<DomainException>(() =>
            MapeoActividadFinanciera.Crear((ActividadFinanciera)7, "1.1.01.05.05")).Message);
    }

    [Fact]
    public void CambiarCuenta_NormalizaYConservaElRolYElCanal()
    {
        var productoId = Guid.CreateVersion7();
        var mapeo = MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla);

        mapeo.CambiarCuenta("1.1.01.10.05");

        Assert.Equal("1.1.01.10.05", mapeo.CuentaCodigo);
        Assert.Equal(RolContableAhorro.ReferenciaFondos, mapeo.Rol);
        Assert.Equal(Ventanilla, mapeo.MedioPagoId);
        Assert.Equal(productoId, mapeo.ProductoId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1..01")]
    [InlineData("abc")]
    public void CambiarCuenta_CodigoInvalido_Lanza(string codigo)
    {
        var mapeo = MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05");

        Assert.Contains("no es válida", Assert.Throws<DomainException>(() => mapeo.CambiarCuenta(codigo)).Message);
        Assert.Equal("2.1.01.35.05", mapeo.CuentaCodigo);
    }
}
