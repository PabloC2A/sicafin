using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// El pago de cuota mueve caja y deja asiento (PCCR/INCR).
/// </summary>
public sealed class PagarCuotaHandlerTests
{
    private const string UsuarioId = "CAJERO1";
    private static readonly DateOnly Hoy = new(2026, 2, 6);

    private static Credito CreditoActivo()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 0m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        credito.LimpiarEventos();
        return credito;
    }

    private static PagarCuotaHandler Handler(
        ICreditoRepositorio creditos,
        IMedioPagoRepositorio medios,
        ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        IUnitOfWork uow,
        IFechaOperativa fecha) =>
        new(creditos, medios, turnos, asientos, cuentas, periodos, mapeos, uow, fecha);

    [Fact]
    public async Task Pagar_Puntual_ContabilizaCapitalEInteres()
    {
        var credito = CreditoActivo();
        var cuota1 = credito.Cuotas[0].Total;
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, UsuarioId);

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(credito);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1));
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.SiguienteNumeroAsync(Arg.Any<CancellationToken>()).Returns(1);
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
                return op switch
                {
                    "PCCR" => MapeoContable.Crear(MapeoContable.Global, op, "1.1.01.05.05", "1.4.02.05"),
                    "INCR" => MapeoContable.Crear(MapeoContable.Global, op, "1.1.01.05.05", "5.1.04.20.05"),
                    _ => null
                };
            });
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        var handler = Handler(creditos, medios, turnos, asientos, cuentas, periodos, mapeos, uow, fecha);
        var resultado = await handler.Handle(
            new PagarCuota(credito.Id, cuota1, Guid.CreateVersion7(), UsuarioId, turno.Id),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);
        Assert.Equal(5000m + cuota1, turno.SaldoSistema);
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Estado == EstadoAsiento.Publicado
                && a.Origen == "PCCR"
                && a.Partidas.Count == 4
                && a.TotalDebe == cuota1),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
