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
        IMapeoRolCreditoRepositorio roles,
        IUnitOfWork uow,
        IFechaOperativa fecha) =>
        new(creditos, medios, turnos, asientos, cuentas, periodos, roles, uow, fecha);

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
        var roles = ContabilidadPruebas.RolesDeCreditoCompletos();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        var handler = Handler(creditos, medios, turnos, asientos, cuentas, periodos, roles, uow, fecha);
        var resultado = await handler.Handle(
            new PagarCuota(credito.Id, cuota1, Guid.CreateVersion7(), UsuarioId, turno.Id),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);
        Assert.Equal(5000m + cuota1, turno.SaldoSistema);
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Estado == EstadoAsiento.Publicado
                && a.EstaBalanceado
                && a.Origen == "CREDITO_PAGO"
                && a.Partidas.Count == 4
                && a.TotalDebe == cuota1),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_FechaBloqueadaPorCierreContable_RechazaYNoGuarda()
    {
        var credito = CreditoActivo();
        var cuota1 = credito.Cuotas[0].Total;
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, UsuarioId);

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1));
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(credito.SucursalId, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(credito.SucursalId, Hoy, "CONTADOR1"));

        var handler = new PagarCuotaHandler(
            creditos, medios, turnos, ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeCreditoCompletos(), uow, fecha, cierres);

        var res = await handler.Handle(new PagarCuota(credito.Id, cuota1, Guid.CreateVersion7(), UsuarioId, turno.Id), CancellationToken.None);

        Assert.False(res.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", res.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_ConSobrepagoEnCulturaConComa_AsientaSobrepagoYGeneraJsonAuditoriaValido()
    {
        var culturaAnterior = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("es-EC");

            var credito = CreditoActivo();
            var totalAdeudado = credito.TotalAdeudado(Hoy);
            var sobrepago = 25.50m;
            var montoTotal = totalAdeudado + sobrepago;
            var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, UsuarioId);

            var creditos = Substitute.For<ICreditoRepositorio>();
            creditos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(credito);
            var medios = Substitute.For<IMedioPagoRepositorio>();
            medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1));
            var turnos = Substitute.For<ITurnoCajaRepositorio>();
            turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);

            var agregados = new List<AsientoContable>();
            var asientos = ContabilidadPruebas.Asientos();
            asientos.AgregarAsync(Arg.Do<AsientoContable>(agregados.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

            var auditoria = Substitute.For<SICAFIN.Domain.Auditoria.IAuditoriaRepositorio>();
            SICAFIN.Domain.Auditoria.AuditoriaComando? registroAuditoria = null;
            auditoria.AgregarAsync(Arg.Do<SICAFIN.Domain.Auditoria.AuditoriaComando>(a => registroAuditoria = a), Arg.Any<CancellationToken>())
                .Returns(Task.CompletedTask);

            var uow = Substitute.For<IUnitOfWork>();
            uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
            var fecha = Substitute.For<IFechaOperativa>();
            fecha.Hoy.Returns(Hoy);

            var handler = new PagarCuotaHandler(
                creditos, medios, turnos, asientos,
                ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
                ContabilidadPruebas.RolesDeCreditoCompletos(), uow, fecha,
                auditoria: auditoria);

            var resultado = await handler.Handle(
                new PagarCuota(credito.Id, montoTotal, Guid.CreateVersion7(), UsuarioId, turno.Id, PermitirExcedente: true),
                CancellationToken.None);

            Assert.True(resultado.EsExitoso, string.Join(" | ", resultado.Errores.Select(e => e.Mensaje)));
            Assert.Equal(2, agregados.Count);
            Assert.Contains(agregados, a => a.Origen == "CREDITO_PAGO" && a.EstaBalanceado && a.TotalDebe == totalAdeudado);
            Assert.Contains(agregados, a => a.Origen == "CREDITO_SOBREPAGO" && a.EstaBalanceado && a.TotalDebe == sobrepago);
            Assert.Equal(agregados[0].GrupoTransaccionId, agregados[1].GrupoTransaccionId);
            Assert.NotNull(registroAuditoria?.Trama);
            using var doc = System.Text.Json.JsonDocument.Parse(registroAuditoria.Trama);
            Assert.Equal(sobrepago, doc.RootElement.GetProperty("favor").GetDecimal());
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culturaAnterior;
        }
    }
}
