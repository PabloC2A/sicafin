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

    [Fact]
    public async Task CierreDiario_EnDiaDeCierre_OrquestaTodosLosPasos()
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(2));
        CargosVencidos(mediador, cobros: 3, sinSaldo: 1, monto: 9m);
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(5));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(2, r.Valor.CalificadosMora);
        Assert.True(r.Valor.InteresEjecutado);
        Assert.Equal(5, r.Valor.CuentasConInteres);
        Assert.Equal(3, r.Valor.CargosCobrados);
        Assert.Equal(1, r.Valor.CargosSinSaldo);
    }

    [Fact]
    public async Task CierreDiario_CobraLosCargosVencidosAntesDelInteres()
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

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(["mora", "cargos", "interes"], orden);
    }

    [Fact]
    public async Task CierreDiario_SiFallaElCobroDeCargos_NoCalculaInteresYInformaElPaso()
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
    }

    [Fact]
    public async Task CierreDiario_FueraDeCierre_SoloMora()
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(2));
        CargosVencidos(mediador);

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 15)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(2, r.Valor.CalificadosMora);
        Assert.False(r.Valor.InteresEjecutado);
        await mediador.DidNotReceive().Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>());
    }
}
