using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Pruebas adversariales para PROVISION-MENSUAL: cálculo diferencial por rango, liberación al pagar,
/// idempotencia diaria, notificaciones y rollback completo ante fallo contable a mitad de lote.
/// </summary>
public sealed class GenerarProvisionDiariaHandlerTests
{
    private static readonly DateOnly Hoy = new(2026, 3, 15);
    private static readonly Guid CanastaId = Guid.CreateVersion7();

    private static Credito CreditoActivo(string numero = "CRE-01-000101", decimal monto = 1000m, Guid? productoId = null)
    {
        var c = Credito.Solicitar(numero, Guid.CreateVersion7(), productoId ?? Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            monto, 12, new DateOnly(2026, 1, 5));
        c.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        c.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return c;
    }

    private static IReadOnlyList<RangoMora> Rangos() =>
    [
        RangoMora.Crear("A1", "Normal", 0, 0, 1m, CanastaId),
        RangoMora.Crear("A2", "Riesgo potencial", 1, 30, 3m, CanastaId),
    ];

    [Fact]
    public async Task ProvisionDiaria_CicloIncrementalBajadaYLiberacionAlPagar_AsientaDiferenciasYNotifica()
    {
        var credito = CreditoActivo();
        var etiqueta = EtiquetaMoraCredito.Crear(credito.Id, "A1", 0, Hoy);
        var etiquetas = Substitute.For<IEtiquetaMoraRepositorio>();
        etiquetas.ObtenerPorCreditoAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(etiqueta);

        var rangos = Substitute.For<IRangoMoraRepositorio>();
        rangos.ListarAsync(Arg.Any<CancellationToken>()).Returns(Rangos());

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns([credito]);
        creditos.ListarConProvisionNoActivaAsync(Arg.Any<CancellationToken>()).Returns([]);

        var provisiones = Substitute.For<IProvisionCarteraRepositorio>();
        var asientosAgregados = new List<AsientoContable>();
        var asientos = ContabilidadPruebas.Asientos();
        asientos.AgregarAsync(Arg.Do<AsientoContable>(asientosAgregados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var cierres = Substitute.For<ICierreContableRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        var buzon = Substitute.For<INotificacionRepositorio>();

        var handler = new GenerarProvisionDiariaHandler(
            creditos, etiquetas, rangos, provisiones, asientos,
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeCreditoCompletos(), cierres, uow, fecha, buzon: buzon);

        // 1. Primera corrida en A1 (1% de $1000 = $10): asienta $10 y notifica.
        var r1 = await handler.Handle(new GenerarProvisionDiaria("SISTEMA"), CancellationToken.None);
        Assert.True(r1.EsExitoso, string.Join(" | ", r1.Errores.Select(e => e.Mensaje)));
        Assert.Equal(1, r1.Valor);
        Assert.Equal(10m, credito.ProvisionAcumulada);
        Assert.Single(asientosAgregados);
        Assert.True(asientosAgregados[0].EstaBalanceado);
        Assert.Equal(10m, asientosAgregados[0].TotalDebe);
        Assert.Contains(asientosAgregados[0].Partidas, p => p.CuentaCodigo == "4.4.02.05" && p.Debe == 10m);
        Assert.Contains(asientosAgregados[0].Partidas, p => p.CuentaCodigo == "1.4.99.05" && p.Haber == 10m);
        await buzon.Received(1).AgregarAsync(
            Arg.Is<Notificacion>(n => n.Tipo == TipoNotificacion.ProvisionGenerada && n.ReferenciaId == credito.Id),
            Arg.Any<CancellationToken>());

        // 2. Segunda corrida mismo día: diferencial cero, no duplica asiento.
        var r2 = await handler.Handle(new GenerarProvisionDiaria("SISTEMA"), CancellationToken.None);
        Assert.True(r2.EsExitoso);
        Assert.Equal(0, r2.Valor);
        Assert.Single(asientosAgregados);

        // 3. Degrada a A2 (3% de $1000 = $30): asienta solo el diferencial (+$20).
        etiqueta.Actualizar("A2", 15, Hoy);
        var r3 = await handler.Handle(new GenerarProvisionDiaria("SISTEMA"), CancellationToken.None);
        Assert.True(r3.EsExitoso);
        Assert.Equal(1, r3.Valor);
        Assert.Equal(30m, credito.ProvisionAcumulada);
        Assert.Equal(2, asientosAgregados.Count);
        Assert.Equal(20m, asientosAgregados[1].TotalDebe);

        // 4. El crédito se cancela totalmente: libera los $30 acumulados con asiento invertido.
        credito.AplicarPago(credito.TotalAdeudado(Hoy), Hoy, Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns([]);
        creditos.ListarConProvisionNoActivaAsync(Arg.Any<CancellationToken>()).Returns([credito]);

        var r4 = await handler.Handle(new GenerarProvisionDiaria("SISTEMA"), CancellationToken.None);
        Assert.True(r4.EsExitoso);
        Assert.Equal(1, r4.Valor);
        Assert.Equal(0m, credito.ProvisionAcumulada);
        Assert.Equal(3, asientosAgregados.Count);
        var liberacion = asientosAgregados[2];
        Assert.True(liberacion.EstaBalanceado);
        Assert.Equal(30m, liberacion.TotalDebe);
        Assert.Contains(liberacion.Partidas, p => p.CuentaCodigo == "1.4.99.05" && p.Debe == 30m);
        Assert.Contains(liberacion.Partidas, p => p.CuentaCodigo == "4.4.02.05" && p.Haber == 30m);
    }

    [Fact]
    public async Task ProvisionDiaria_FalloContableEnSegundoCredito_DescartaCambiosYRegistraFalloEnBitacora()
    {
        var productoOk = Guid.CreateVersion7();
        var productoSinRol = Guid.CreateVersion7();
        var credito1 = CreditoActivo("CRE-01-000102", 1000m, productoOk);
        var credito2 = CreditoActivo("CRE-01-000103", 2000m, productoSinRol);

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns([credito1, credito2]);
        creditos.ListarConProvisionNoActivaAsync(Arg.Any<CancellationToken>()).Returns([]);

        var etiquetas = Substitute.For<IEtiquetaMoraRepositorio>();
        var rangos = Substitute.For<IRangoMoraRepositorio>();
        rangos.ListarAsync(Arg.Any<CancellationToken>()).Returns(Rangos());

        var roles = Substitute.For<IMapeoRolCreditoRepositorio>();
        roles.ObtenerAsync(productoOk, Arg.Any<RolContableCredito>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => MapeoRolCredito.Crear(productoOk, (RolContableCredito)call[1]!,
                PlanContablePrueba.RolesCredito.FirstOrDefault(r => r.Rol == (RolContableCredito)call[1]!).CuentaCodigo ?? "1.1.01.05.05"));
        roles.ObtenerAsync(productoSinRol, Arg.Any<RolContableCredito>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => (RolContableCredito)call[1]! == RolContableCredito.GastoPorProvision
                ? null
                : MapeoRolCredito.Crear(productoSinRol, (RolContableCredito)call[1]!,
                    PlanContablePrueba.RolesCredito.FirstOrDefault(r => r.Rol == (RolContableCredito)call[1]!).CuentaCodigo ?? "1.1.01.05.05"));

        var proceso = ProcesoProgramado.Crear("PROVISION-MENSUAL", "0 23 * * *");
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        procesos.ObtenerPorNombreAsync("PROVISION-MENSUAL", Arg.Any<CancellationToken>()).Returns(proceso);
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();
        EjecucionProceso? ejecucionRegistrada = null;
        ejecuciones.AgregarAsync(Arg.Do<EjecucionProceso>(e => ejecucionRegistrada = e), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        var handler = new GenerarProvisionDiariaHandler(
            creditos, etiquetas, rangos, Substitute.For<IProvisionCarteraRepositorio>(),
            ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            roles, Substitute.For<ICierreContableRepositorio>(), uow, fecha,
            procesos: procesos, ejecuciones: ejecuciones);

        var resultado = await handler.Handle(new GenerarProvisionDiaria("SISTEMA"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        uow.Received(1).DescartarCambios();
        Assert.NotNull(ejecucionRegistrada);
        Assert.Equal(EstadoEjecucion.Fallo, ejecucionRegistrada.Estado);
        Assert.Contains("gasto por provisión de cartera", ejecucionRegistrada.Error);
    }

    [Fact]
    public async Task ProvisionDiaria_FechaBloqueadaPorCierreContable_RechazaSinAsentar()
    {
        var credito = CreditoActivo("CRE-01-000104");
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns([credito]);
        creditos.ListarConProvisionNoActivaAsync(Arg.Any<CancellationToken>()).Returns([]);

        var rangos = Substitute.For<IRangoMoraRepositorio>();
        rangos.ListarAsync(Arg.Any<CancellationToken>()).Returns(Rangos());
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(credito.SucursalId, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(credito.SucursalId, Hoy, "CONTADOR1"));

        var handler = new GenerarProvisionDiariaHandler(
            creditos, Substitute.For<IEtiquetaMoraRepositorio>(), rangos,
            Substitute.For<IProvisionCarteraRepositorio>(), ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeCreditoCompletos(), cierres, uow, fecha);

        var r = await handler.Handle(new GenerarProvisionDiaria("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", r.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
