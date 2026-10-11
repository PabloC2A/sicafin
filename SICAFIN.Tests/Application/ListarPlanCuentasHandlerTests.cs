using NSubstitute;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

public sealed class ListarPlanCuentasHandlerTests
{
    [Fact]
    public async Task Listar_IndicaQueCuentasAdmitenAsientosManuales()
    {
        var libre = CuentaContable.Crear("1.1.01.05.05", "Efectivo", posteable: true);
        var controlada = CuentaContable.Crear("2.1.01.35.05", "Ahorros", posteable: true, permiteAsientoManual: false);
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<CuentaContable> { controlada, libre });

        var r = await new ListarPlanCuentasHandler(cuentas)
            .Handle(new ListarPlanCuentas(SoloActivas: false), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(r.Valor.Single(c => c.Codigo == "1.1.01.05.05").PermiteAsientoManual);
        Assert.False(r.Valor.Single(c => c.Codigo == "2.1.01.35.05").PermiteAsientoManual);
    }
}
