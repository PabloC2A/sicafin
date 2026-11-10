using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Domain;

/// <summary>Roles de crédito: clase de cuenta exigida, nombres y reglas del mapeo por producto.</summary>
public sealed class RolContableCreditoTests
{
    [Fact]
    public void CadaRol_TieneUnaSolaClaseDeCuenta_YUnNombre()
    {
        foreach (var rol in Enum.GetValues<RolContableCredito>())
        {
            Assert.Single(rol.TiposPermitidos());
            Assert.NotEqual(rol.ToString(), rol.Nombre());
        }
    }

    [Theory]
    [InlineData(RolContableCredito.ReferenciaFondos, TipoCuenta.Activo)]
    [InlineData(RolContableCredito.CarteraDeCreditos, TipoCuenta.Activo)]
    [InlineData(RolContableCredito.ProvisionAcumulada, TipoCuenta.Activo)]
    [InlineData(RolContableCredito.InteresSobreCreditos, TipoCuenta.Ingresos)]
    [InlineData(RolContableCredito.InteresDeMora, TipoCuenta.Ingresos)]
    [InlineData(RolContableCredito.IngresosPorComisiones, TipoCuenta.Ingresos)]
    [InlineData(RolContableCredito.SobrepagoAFavorDelSocio, TipoCuenta.Pasivo)]
    [InlineData(RolContableCredito.GastoPorProvision, TipoCuenta.Gastos)]
    public void Clase_ExigidaPorRol(RolContableCredito rol, TipoCuenta esperado) =>
        Assert.Equal(esperado, Assert.Single(rol.TiposPermitidos()));

    [Fact]
    public void Requeridos_SonTodosLosRoles_ParaQueNingunFlujoQuedeSinCuenta() =>
        Assert.Equal(
            Enum.GetValues<RolContableCredito>().Order(),
            RolContableCreditoExtensiones.Requeridos.Order());

    [Fact]
    public void Canal_SoloSeAdmiteEnLosFondos()
    {
        var ex = Assert.Throws<DomainException>(() =>
            MapeoRolCredito.Crear(Guid.CreateVersion7(), RolContableCredito.CarteraDeCreditos, "1.4.02.05", Guid.CreateVersion7()));

        Assert.Contains("canal", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Canal_EnLosFondosSeGuardaComoCanalDelRol()
    {
        var canal = Guid.CreateVersion7();
        var mapeo = MapeoRolCredito.Crear(Guid.CreateVersion7(), RolContableCredito.ReferenciaFondos, "1.1.01.05.05", canal);

        Assert.Equal(canal, mapeo.MedioPagoId);
    }

    [Fact]
    public void SinCanal_QuedaComoCuentaPorDefecto()
    {
        var mapeo = MapeoRolCredito.Crear(Guid.CreateVersion7(), RolContableCredito.ReferenciaFondos, "1.1.01.05.05");

        Assert.Equal(MapeoRolCredito.CanalPorDefecto, mapeo.MedioPagoId);
    }

    [Fact]
    public void Rol_FueraDelEnum_ProductoVacioYCuentaInvalida_SeRechazan()
    {
        Assert.Contains("El rol contable", Assert.Throws<DomainException>(() =>
            MapeoRolCredito.Crear(Guid.CreateVersion7(), (RolContableCredito)99, "1.4.02.05")).Message);
        Assert.Contains("producto de crédito es obligatorio", Assert.Throws<DomainException>(() =>
            MapeoRolCredito.Crear(Guid.Empty, RolContableCredito.CarteraDeCreditos, "1.4.02.05")).Message);
        Assert.Contains("no es válida", Assert.Throws<DomainException>(() =>
            MapeoRolCredito.Crear(Guid.CreateVersion7(), RolContableCredito.CarteraDeCreditos, "")).Message);
    }

    [Fact]
    public void CambiarCuenta_ConservaRolCanalYProducto()
    {
        var productoId = Guid.CreateVersion7();
        var canal = Guid.CreateVersion7();
        var mapeo = MapeoRolCredito.Crear(productoId, RolContableCredito.ReferenciaFondos, "1.1.01.05.05", canal);

        mapeo.CambiarCuenta("1.1.01.10.05");

        Assert.Equal("1.1.01.10.05", mapeo.CuentaCodigo);
        Assert.Equal(RolContableCredito.ReferenciaFondos, mapeo.Rol);
        Assert.Equal(canal, mapeo.MedioPagoId);
        Assert.Equal(productoId, mapeo.ProductoCreditoId);
    }
}
