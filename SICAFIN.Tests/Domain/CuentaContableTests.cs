using SICAFIN.Domain.Contabilidad.Eventos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>Cuenta del plan: código, nombre, cuenta padre, desactivación y asiento manual.</summary>
public sealed class CuentaContableTests
{

    [Fact]
    public void Cuenta_Crear_SinNombre_Lanza()
    {
        Assert.Contains("El nombre de la cuenta es obligatorio", Assert.Throws<DomainException>(() => CuentaContable.Crear("1.1.01", "  ", true)).Message);
    }

    [Fact]
    public void Cuenta_CodigoPadre_RaizYSubnivel()
    {
        Assert.Equal(string.Empty, CuentaContable.Crear("1", "Grupo", false).CodigoPadre());
        Assert.Equal("2.1.01", CuentaContable.Crear("2.1.01.35", "Cuenta", true).CodigoPadre());
    }

    [Fact]
    public void Cuenta_ActualizarNombre_Vacio_Lanza()
    {
        var c = CuentaContable.Crear("1.1.01", "Caja", true);
        Assert.Contains("El nombre de la cuenta es obligatorio", Assert.Throws<DomainException>(() => c.ActualizarNombre("  ")).Message);
    }

    [Fact]
    public void Cuenta_ActualizarNombre_NullConservaDescripcion()
    {
        var c = CuentaContable.Crear("1.1.01", "Caja", true, "Desc");
        c.ActualizarNombre("Efectivo", null);
        Assert.Equal("Efectivo", c.Nombre);
        Assert.Equal("Desc", c.Descripcion);
    }

    [Fact]
    public void Cuenta_DesactivarYReactivar_CambiaLaBandera()
    {
        var c = CuentaContable.Crear("1.1.01", "Caja", true);

        c.Desactivar();
        Assert.False(c.Activa);

        c.Reactivar();
        Assert.True(c.Activa);
    }

    [Fact]
    public void Cuenta_AdmiteAsientoManualPorOmisionYSePuedeApagar()
    {
        var c = CuentaContable.Crear("2.1.01.35.05", "Ahorros", true);
        Assert.True(c.PermiteAsientoManual);

        c.PermitirAsientoManual(false);
        Assert.False(c.PermiteAsientoManual);

        Assert.False(CuentaContable.Crear("1.1.01.05.05", "Caja", true, permiteAsientoManual: false).PermiteAsientoManual);
    }

    [Theory]
    [InlineData("2.1.01.35.05", true, TipoCuenta.Pasivo, 5)]
    [InlineData("1.", true, TipoCuenta.Activo, 1)]
    [InlineData("4.5.03.20.10.05", true, TipoCuenta.Gastos, 6)]
    [InlineData("8.1.01", false, TipoCuenta.Activo, 0)]
    [InlineData("2.1.01.35.05.05.05", false, TipoCuenta.Activo, 0)]
    [InlineData("ABC", false, TipoCuenta.Activo, 0)]
    [InlineData("", false, TipoCuenta.Activo, 0)]
    public void CuentaCodigo_ValidaFormato(string codigo, bool valido, TipoCuenta tipo, int nivel)
    {
        Assert.Equal(valido, CuentaContable.EsCodigoValido(codigo));

        if (valido)
        {
            var cuenta = CuentaContable.Crear(codigo, "Prueba", true);
            Assert.Equal(tipo, cuenta.Tipo);
            Assert.Equal(nivel, cuenta.Nivel);
        }
    }

    [Fact]
    public void Cuenta_DescripcionOpcional()
    {
        var sinDescripcion = CuentaContable.Crear("1.1.01.05.05", "Efectivo", true);
        Assert.Null(sinDescripcion.Descripcion);

        var conDescripcion = CuentaContable.Crear("2.1.01.35.05", "Ahorro", true, "Vista socios");
        Assert.Equal("Vista socios", conDescripcion.Descripcion);

        conDescripcion.ActualizarNombre("Ahorro vista", null);
        Assert.Equal("Vista socios", conDescripcion.Descripcion);
    }
}
