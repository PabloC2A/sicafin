using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Pruebas adversariales para el flujo de reestructura de cartera, ejecución de garante con sobrepago
/// y reembolso de saldo a favor en efectivo con asiento contable invertido.
/// </summary>
public sealed class ReestructuraCarteraHandlersTests
{
    private static readonly DateOnly Hoy = new(2026, 3, 15);
    private const string Cajero = "CAJERO1";

    private static Credito CreditoConGaranteActivo()
    {
        var c = Credito.Solicitar("CRE-01-000701", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: true,
            600m, 6, new DateOnly(2026, 1, 5));
        c.AgregarGarante(Guid.CreateVersion7(), "María Garante", "1101010104", 2000m);
        c.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        c.Desembolsar(Cajero, new DateOnly(2026, 1, 6));
        return c;
    }

    [Fact]
    public async Task CicloCompletoReestructura_SolicitaNotificaApruebaYAplicaMarcandoSolicitudAplicada()
    {
        var credito = CreditoConGaranteActivo();
        var solicitudCreada = (SolicitudReestructura?)null;

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);
        var solicitudes = Substitute.For<ISolicitudReestructuraRepositorio>();
        solicitudes.AgregarAsync(Arg.Do<SolicitudReestructura>(s => solicitudCreada = s), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        solicitudes.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => solicitudCreada);

        var buzon = Substitute.For<INotificacionRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        // Solicitar
        var solicitar = new SolicitarReestructuraHandler(creditos, solicitudes, buzon, uow, fecha);
        var rSol = await solicitar.Handle(
            new SolicitarReestructura(credito.Id, TipoReestructura.ExtensionPlazo, 3, 0, null, "Alivio temporal", "OFICIAL1"),
            CancellationToken.None);

        Assert.True(rSol.EsExitoso, string.Join(" | ", rSol.Errores.Select(e => e.Mensaje)));
        Assert.NotNull(solicitudCreada);
        Assert.Equal(EstadoSolicitudReestructura.Solicitada, solicitudCreada.Estado);
        await buzon.Received(1).AgregarAsync(
            Arg.Is<Notificacion>(n => n.Tipo == TipoNotificacion.CreditoPorAprobar && n.ReferenciaId == solicitudCreada.Id),
            Arg.Any<CancellationToken>());

        // Aprobar
        var aprobar = new AprobarReestructuraHandler(solicitudes, uow, fecha);
        var rApr = await aprobar.Handle(new AprobarReestructura(solicitudCreada.Id, "GERENTE1"), CancellationToken.None);
        Assert.True(rApr.EsExitoso);
        Assert.Equal(EstadoSolicitudReestructura.Aprobada, solicitudCreada.Estado);

        // Aplicar
        var cal = Substitute.For<ICalendarioRepositorio>();
        var fer = Substitute.For<IFeriadoRepositorio>();
        var aplicar = new AplicarReestructuraHandler(creditos, solicitudes, cal, fer, uow, fecha);
        var rApl = await aplicar.Handle(new AplicarReestructura(solicitudCreada.Id, "GERENTE1"), CancellationToken.None);

        Assert.True(rApl.EsExitoso, string.Join(" | ", rApl.Errores.Select(e => e.Mensaje)));
        Assert.Equal(EstadoSolicitudReestructura.Aplicada, solicitudCreada.Estado);
        Assert.Equal(9, credito.Cuotas.Count);
    }

    [Fact]
    public async Task EjecutarGarante_YReembolsarFavor_MuevenCajaYGeneranAsientosBalanceados()
    {
        var credito = CreditoConGaranteActivo();
        var totalAdeudado = credito.TotalAdeudado(Hoy);
        var excedente = 15m;

        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, Cajero);

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);

        var guardados = new List<AsientoContable>();
        var asientos = ContabilidadPruebas.Asientos();
        asientos.AgregarAsync(Arg.Do<AsientoContable>(guardados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        var cierres = Substitute.For<ICierreContableRepositorio>();
        var roles = ContabilidadPruebas.RolesDeCreditoCompletos();

        // 1. Ejecutar garante por encima del total adeudado se rechaza por regla de negocio sin guardar
        var ejecutar = new EjecutarGaranteHandler(
            creditos, medios, turnos, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            roles, cierres, uow, fecha);
        var rExceso = await ejecutar.Handle(
            new EjecutarGarante(credito.Id, 0, totalAdeudado + excedente, efectivo.Id, Cajero, turno.Id),
            CancellationToken.None);
        Assert.False(rExceso.EsExitoso);
        Assert.Equal("BUSINESS_RULE", rExceso.Errores[0].Codigo);
        Assert.Empty(guardados);

        // 2. Ejecutar garante por el total adeudado: paga el crédito, sube caja y asienta CREDITO_GARANTE
        var rEjec = await ejecutar.Handle(
            new EjecutarGarante(credito.Id, 0, totalAdeudado, efectivo.Id, Cajero, turno.Id),
            CancellationToken.None);

        Assert.True(rEjec.EsExitoso, string.Join(" | ", rEjec.Errores.Select(e => e.Mensaje)));
        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
        Assert.Equal(100m + totalAdeudado, turno.SaldoSistema);
        Assert.Single(guardados);
        Assert.Equal(ContabilizadorDeCartera.OrigenEjecucionGarante, guardados[0].Origen);
        Assert.True(guardados[0].EstaBalanceado);
        Assert.Equal(totalAdeudado, guardados[0].TotalDebe);

        // 3. Reembolsar saldo a favor en otro crédito con excedente: resta SaldoAFavor, saca $15 de caja y asienta CREDITO_DEVOLUCION_FAVOR invertido
        var creditoFavor = CreditoConGaranteActivo();
        var adeudadoFavor = creditoFavor.TotalAdeudado(Hoy);
        creditoFavor.AplicarPagoConCargos(adeudadoFavor + excedente, Hoy, efectivo.Id, Cajero, permiteExcedente: true);
        Assert.Equal(excedente, creditoFavor.SaldoAFavor);
        creditos.ObtenerPorIdAsync(creditoFavor.Id, Arg.Any<CancellationToken>()).Returns(creditoFavor);

        var reembolsar = new ReembolsarFavorHandler(
            creditos, medios, turnos, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            roles, uow, fecha, cierres);
        var rReemb = await reembolsar.Handle(
            new ReembolsarFavor(creditoFavor.Id, excedente, efectivo.Id, Cajero, turno.Id),
            CancellationToken.None);

        Assert.True(rReemb.EsExitoso, string.Join(" | ", rReemb.Errores.Select(e => e.Mensaje)));
        Assert.Equal(0m, creditoFavor.SaldoAFavor);
        Assert.Equal(100m + totalAdeudado - excedente, turno.SaldoSistema);
        Assert.Equal(2, guardados.Count);
        var dev = guardados[1];
        Assert.Equal(ContabilizadorDeCartera.OrigenDevolucionFavor, dev.Origen);
        Assert.True(dev.EstaBalanceado);
        Assert.Equal(excedente, dev.TotalDebe);
        Assert.Contains(dev.Partidas, p => p.CuentaCodigo == "2.5.90.90.20" && p.Debe == excedente);
        Assert.Contains(dev.Partidas, p => p.CuentaCodigo == "1.1.01.05.05" && p.Haber == excedente);
    }

    [Fact]
    public async Task RechazarReestructuraReasignarOficialYBuro_CubrenCaminosPrincipales()
    {
        var credito = CreditoConGaranteActivo();
        var solicitudes = Substitute.For<ISolicitudReestructuraRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var rechazar = new RechazarReestructuraHandler(solicitudes, uow);

        var notFound = await rechazar.Handle(new RechazarReestructura(Guid.CreateVersion7(), "No aplica", "GERENTE1"), CancellationToken.None);
        Assert.False(notFound.EsExitoso);
        Assert.Equal("NOT_FOUND", notFound.Errores[0].Codigo);

        var sol = SolicitudReestructura.Solicitar(credito.Id, TipoReestructura.ExtensionPlazo, 2, 0, null, "Alivio", "OFICIAL1", Hoy);
        solicitudes.ObtenerPorIdAsync(sol.Id, Arg.Any<CancellationToken>()).Returns(sol);
        var rRechazo = await rechazar.Handle(new RechazarReestructura(sol.Id, "Capacidad insuficiente", "GERENTE1"), CancellationToken.None);
        Assert.True(rRechazo.EsExitoso);
        Assert.Equal(EstadoSolicitudReestructura.Rechazada, sol.Estado);

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);
        var historial = Substitute.For<IHistorialOficialRepositorio>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        var nuevoOficial = Guid.CreateVersion7();

        var reasignar = new ReasignarOficialHandler(creditos, historial, uow, fecha);
        var rReasig = await reasignar.Handle(new ReasignarOficial(credito.Id, nuevoOficial, "Rotación", "GERENTE1"), CancellationToken.None);
        Assert.True(rReasig.EsExitoso);
        Assert.Equal(nuevoOficial, credito.OficialId);
        await historial.Received(1).AgregarAsync(
            Arg.Is<HistorialOficialCredito>(h => h.CreditoId == credito.Id && h.OficialNuevoId == nuevoOficial),
            Arg.Any<CancellationToken>());

        var buroRepo = Substitute.For<IVerificacionBuroRepositorio>();
        var buro = new RegistrarVerificacionBuroHandler(creditos, buroRepo, uow, fecha);
        var rBuro = await buro.Handle(new RegistrarVerificacionBuro(credito.Id, "Equifax", 740, "{\"score\":740}", 650, "GERENTE1"), CancellationToken.None);
        Assert.True(rBuro.EsExitoso);
        await buroRepo.Received(1).AgregarAsync(
            Arg.Is<VerificacionBuro>(v => v.CreditoId == credito.Id && v.Score == 740),
            Arg.Any<CancellationToken>());
    }
}
