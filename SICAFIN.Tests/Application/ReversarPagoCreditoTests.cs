using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// La reversión devuelve el efectivo y deja el asiento espejo.
/// </summary>
public sealed class ReversarPagoCreditoTests
{
    private const string UsuarioId = "GERENTE1";

    private static Credito CreditoConUnPago()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 0m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        credito.AplicarPago(credito.Cuotas[0].Total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");
        credito.LimpiarEventos();
        return credito;
    }

    [Fact]
    public async Task Reversar_DevuelveCajaYAsientoEspejo()
    {
        var credito = CreditoConUnPago();
        var cuota1 = credito.Cuotas[0].Total;
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, UsuarioId);

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(credito);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.SiguienteNumeroAsync(Arg.Any<CancellationToken>()).Returns(7);
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => CuentaContable.Crear(call.Arg<string>(), "X", true));
        var periodos = Substitute.For<IPeriodoRepositorio>();
        periodos.ObtenerAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(PeriodoContable.Crear(2026, 2));
        var mapeos = Substitute.For<IMapeoContableRepositorio>();
        mapeos.ObtenerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var op = call.Arg<string>();
                return op is "PCCR" or "INCR"
                    ? MapeoContable.Crear(MapeoContable.Global, op, "1.1.01.05.05", "1.4.02.05")
                    : null;
            });
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 2, 6));

        var handler = new ReversarPagoCreditoHandler(
            creditos, turnos, asientos, cuentas, periodos, mapeos, uow, fecha);
        var resultado = await handler.Handle(
            new ReversarPagoCredito(credito.Id, "Digitación errada", UsuarioId, turno.Id),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoCuota.Pendiente, credito.Cuotas[0].Estado);
        Assert.Equal(5000m - cuota1, turno.SaldoSistema);
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Estado == EstadoAsiento.Publicado
                && a.TotalDebe == cuota1
                && a.Partidas.Any(p => p.CuentaCodigo == "1.4.02.05" && p.Debe == credito.Cuotas[0].Capital)),
            Arg.Any<CancellationToken>());
    }
}
