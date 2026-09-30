using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

public sealed class DesactivarCuentaContableHandlerTests
{
    [Fact]
    public async Task DesactivarCuenta_ConMovimientos_Rechaza()
    {
        var cuenta = CuentaContable.Crear("1.1.01.05.05", "Efectivo", posteable: true);
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cuenta);
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.TieneMovimientosAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarCuentaContableHandler(cuentas, asientos, uow);

        var r = await handler.Handle(new DesactivarCuentaContable("1.1.01.05.05", "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.True(cuenta.Activa);
    }
}
