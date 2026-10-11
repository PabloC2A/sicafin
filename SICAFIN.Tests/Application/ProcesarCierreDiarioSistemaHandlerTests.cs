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

    [Fact]
    public async Task CierreDiario_ElInteresMensualCorreUnaSolaVezAlMes()
    {
        // Con «día >= 30» el 30 y el 31 de octubre capitalizaban dos veces (reproducido: 1000 → 1009,86 → 1020,15).
        var dias = new List<int>();
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(0));
        CargosVencidos(mediador);
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                dias.Add(call.Arg<EjecutarInteresMensual>().Dias);
                return SICAFIN.Domain.Common.Resultado<int>.Exitoso(0);
            });

        for (var dia = 1; dia <= 31; dia++)
        {
            var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 10, dia)));
            var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);
            Assert.True(r.EsExitoso);
        }

        Assert.Equal([30], dias);
    }

    [Theory]
    [InlineData(2026, 2, 27, false)]
    [InlineData(2026, 2, 28, true)]    // febrero no tiene día 30: cierra el último día del mes
    [InlineData(2028, 2, 28, false)]
    [InlineData(2028, 2, 29, true)]    // bisiesto
    [InlineData(2026, 4, 30, true)]
    [InlineData(2026, 12, 31, false)]
    public async Task CierreDiario_ElDiaDeCierreSeAcotaAlUltimoDiaDelMes(int anio, int mes, int dia, bool corre)
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(0));
        CargosVencidos(mediador);
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(1));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(anio, mes, dia)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(corre, r.Valor.InteresEjecutado);
        if (corre)
            await mediador.Received(1).Send(
                Arg.Is<EjecutarInteresMensual>(c => c.Dias == dia), Arg.Any<CancellationToken>());
        else
            await mediador.DidNotReceive().Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>());
    }
}
