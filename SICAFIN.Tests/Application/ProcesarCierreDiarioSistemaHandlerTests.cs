using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Tests.Application;

public sealed class ProcesarCierreDiarioSistemaHandlerTests
{
    private static IFechaOperativa Fecha(DateOnly hoy)
    {
        var f = Substitute.For<IFechaOperativa>();
        f.Hoy.Returns(hoy);
        return f;
    }

    private static void CargosVencidos(MediatR.ISender mediador, int cobros = 0, int sinSaldo = 0, decimal monto = 0m) =>
        mediador.Send(Arg.Any<PagarCargosVencidosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<ResumenCargosVencidos>.Exitoso(
                new ResumenCargosVencidos(cobros, sinSaldo, monto)));

    /// <summary>Un cierre sano: mora, cargos, interés y provisión responden bien.</summary>
    private static MediatR.ISender CierreSano(int calificados = 0, int cuentasConInteres = 0)
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(calificados));
        CargosVencidos(mediador);
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(cuentasConInteres));
        mediador.Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(0));
        return mediador;
    }

    [Fact]
    public async Task CierreDiario_CorreTodosLosPasos()
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(2));
        CargosVencidos(mediador, cobros: 3, sinSaldo: 1, monto: 9m);
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(5));
        mediador.Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(4));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(2, r.Valor.CalificadosMora);
        Assert.True(r.Valor.InteresEjecutado);
        Assert.Equal(5, r.Valor.CuentasConInteres);
        Assert.Equal(3, r.Valor.CargosCobrados);
        Assert.Equal(1, r.Valor.CargosSinSaldo);
        await mediador.Received(1).Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]  // falla el interés de ahorros
    [InlineData(false)] // falla la provisión de cartera
    public async Task CierreDiario_SiFaltaLaCuentaDeUnRolDeUnProducto_ElMensajeNombraProductoYRolYDiceQueHacer(
        bool fallaElInteres)
    {
        const string causa = "El producto «Ahorro a la vista» no tiene cuenta contable para el rol «intereses causados " +
                             "por pagar». Configúrela en el producto antes de operar.";
        var mediador = CierreSano();
        var error = SICAFIN.Domain.Common.DomainError.BusinessRule(causa);
        if (fallaElInteres)
            mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
                .Returns(SICAFIN.Domain.Common.Resultado<int>.Fallido(error));
        else
            mediador.Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>())
                .Returns(SICAFIN.Domain.Common.Resultado<int>.Fallido(error));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        var mensaje = r.Errores[0].Mensaje;
        Assert.Contains("«Ahorro a la vista»", mensaje);
        Assert.Contains("intereses causados por pagar", mensaje);
        Assert.Contains("El cierre quedó detenido en este paso", mensaje);
        Assert.Contains("productos pendientes de habilitar", mensaje);
        // Detenido en su paso: si falló el interés, la provisión no corre sobre una noche a medias.
        if (fallaElInteres)
            await mediador.DidNotReceive().Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CierreDiario_ConUnFalloQueNoEsDeCuenta_NoAgregaLaSugerencia()
    {
        var mediador = CierreSano();
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Fallido(
                SICAFIN.Domain.Common.DomainError.BusinessRule("La fecha está bloqueada por el cierre contable.")));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.DoesNotContain("El cierre quedó detenido", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task CierreDiario_OrdenMoraCargosInteresProvision()
    {
        var orden = new List<string>();
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(call => { orden.Add("mora"); return SICAFIN.Domain.Common.Resultado<int>.Exitoso(0); });
        mediador.Send(Arg.Any<PagarCargosVencidosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                orden.Add("cargos");
                return SICAFIN.Domain.Common.Resultado<ResumenCargosVencidos>.Exitoso(new ResumenCargosVencidos(0, 0, 0m));
            });
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(call => { orden.Add("interes"); return SICAFIN.Domain.Common.Resultado<int>.Exitoso(0); });
        mediador.Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>())
            .Returns(call => { orden.Add("provision"); return SICAFIN.Domain.Common.Resultado<int>.Exitoso(0); });

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(["mora", "cargos", "interes", "provision"], orden);
    }

    [Fact]
    public async Task CierreDiario_SiFallaElCobroDeCargos_NiCalculaInteresNiProvisiona()
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(0));
        mediador.Send(Arg.Any<PagarCargosVencidosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<ResumenCargosVencidos>.Fallido(
                SICAFIN.Domain.Common.DomainError.BusinessRule("No hay mapeo contable para la operación 'NDAH'.")));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("CARGOS-AHORRO-VENCIDOS falló", r.Errores[0].Mensaje);
        await mediador.DidNotReceive().Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CierreDiario_SiFallaLaProvision_InformaElPaso()
    {
        var mediador = CierreSano();
        mediador.Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Fallido(
                SICAFIN.Domain.Common.DomainError.BusinessRule("No hay mapeo contable para la operación 'PRCR'.")));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 15)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("PROVISION-MENSUAL falló", r.Errores[0].Mensaje);
    }

    [Theory]
    [InlineData(2026, 1, 15)]
    [InlineData(2026, 2, 28)]
    [InlineData(2026, 4, 30)]
    [InlineData(2026, 12, 31)]
    [InlineData(2028, 2, 29)]
    public async Task CierreDiario_CadaNocheCorreElInteresYLaProvision_SinDependerDelDiaDelMes(int anio, int mes, int dia)
    {
        var mediador = CierreSano(calificados: 2, cuentasConInteres: 1);

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(anio, mes, dia)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(r.Valor.InteresEjecutado);
        await mediador.Received(1).Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>());
        await mediador.Received(1).Send(Arg.Any<GenerarProvisionDiaria>(), Arg.Any<CancellationToken>());
    }
}
