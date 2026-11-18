using NSubstitute;
using SICAFIN.Application.Aportes;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Pruebas adversariales del ciclo completo de aportes: apertura, compra de certificados,
/// prorrateo determinista de excedentes sin pérdida de centavos, pago de dividendos y devolución al cerrar.
/// </summary>
public sealed class AportesHandlersTests
{
    private static readonly DateOnly Hoy = new(2026, 3, 15);
    private const string Cajero = "CAJERO1";

    private static IMapeoRolAporteRepositorio RolesAporte()
    {
        var roles = Substitute.For<IMapeoRolAporteRepositorio>();
        roles.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableAporte>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => MapeoRolAporte.Crear((Guid)call[0]!, (RolContableAporte)call[1]!,
                PlanContablePrueba.RolesAporte.FirstOrDefault(r => r.Rol == (RolContableAporte)call[1]!).CuentaCodigo ?? "1.1.01.05.05"));
        return roles;
    }

    private static IMapeoActividadFinancieraRepositorio ActividadesAporte() =>
        ContabilidadPruebas.Actividades(
            MapeoActividadFinanciera.Crear(ActividadFinanciera.ExcedentesPorDistribuir, "3.6.01.05"),
            MapeoActividadFinanciera.Crear(ActividadFinanciera.DividendosPorPagar, "2.5.90.90.30"));

    private static (IAsientoRepositorio Asientos, List<AsientoContable> Guardados) CapturarAsientos()
    {
        var guardados = new List<AsientoContable>();
        var asientos = ContabilidadPruebas.Asientos();
        asientos.AgregarAsync(Arg.Do<AsientoContable>(guardados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        return (asientos, guardados);
    }

    [Fact]
    public async Task AbrirCuentaAporte_ClienteInactivoOProductoInactivo_RechazaConReglaDeNegocio()
    {
        var sucursal = Sucursal.Crear("Matriz", "01");
        var cliente = Cliente.Crear("CLI-01-000501", "1101010104", TipoDocumento.Cedula, "Ana", "Paz",
            sucursal.Id, Hoy, Cajero);
        var producto = ProductoAporte.Crear("Certificados", 20m);

        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        var productos = Substitute.For<IProductoAporteRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(sucursal.Id, Arg.Any<CancellationToken>()).Returns(sucursal);
        var secuencias = Substitute.For<ISecuenciaCuenta>();
        secuencias.SiguienteAsync("APO", sucursal.Id, Arg.Any<CancellationToken>()).Returns(1);
        var cuentas = Substitute.For<ICuentaAporteRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        var handler = new AbrirCuentaAporteHandler(clientes, productos, sucursales, secuencias, cuentas, uow, fecha);

        // Cliente pendiente
        var rPendiente = await handler.Handle(new AbrirCuentaAporte(cliente.Id, producto.Id, Cajero), CancellationToken.None);
        Assert.False(rPendiente.EsExitoso);
        Assert.Equal("BUSINESS_RULE", rPendiente.Errores[0].Codigo);

        // Cliente activo pero producto sin habilitar
        cliente.Aprobar(Cajero);
        var rSinHabilitar = await handler.Handle(new AbrirCuentaAporte(cliente.Id, producto.Id, Cajero), CancellationToken.None);
        Assert.False(rSinHabilitar.EsExitoso);
        Assert.Equal("BUSINESS_RULE", rSinHabilitar.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());

        // Ambos activos: abre y guarda
        producto.Habilitar();
        var rOk = await handler.Handle(new AbrirCuentaAporte(cliente.Id, producto.Id, Cajero), CancellationToken.None);
        Assert.True(rOk.EsExitoso, string.Join(" | ", rOk.Errores.Select(e => e.Mensaje)));
        await cuentas.Received(1).AgregarAsync(
            Arg.Is<CuentaAporte>(c => c.NumeroCuenta == "APO-01-000001" && c.ValorNominal == 20m),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ComprarCertificados_Efectivo_ActualizaCertificadosMueveCajaYContabiliza()
    {
        var cuenta = CuentaAporte.Abrir("APO-01-000002", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 20m, Hoy);
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, Cajero);

        var cuentas = Substitute.For<ICuentaAporteRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        var (asientos, guardados) = CapturarAsientos();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        var handler = new ComprarCertificadosHandler(
            cuentas, medios, turnos, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            RolesAporte(), ActividadesAporte(), uow, fecha, Substitute.For<ICierreContableRepositorio>());

        var res = await handler.Handle(new ComprarCertificados(cuenta.Id, 3, efectivo.Id, Cajero, turno.Id), CancellationToken.None);

        Assert.True(res.EsExitoso, string.Join(" | ", res.Errores.Select(e => e.Mensaje)));
        Assert.Equal(3, cuenta.Certificados);
        Assert.Equal(60m, cuenta.Total);
        Assert.Equal(160m, turno.SaldoSistema);
        var asiento = Assert.Single(guardados);
        Assert.Equal(ContabilizadorDeAportes.OrigenCompra, asiento.Origen);
        Assert.True(asiento.EstaBalanceado);
        Assert.Equal(60m, asiento.TotalDebe);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DistribuirExcedentes_ProrrateaSinPerderCentavosYAsignaElPicoALaCuentaMayor_YBloqueaSegundoReparto()
    {
        var prodId = Guid.CreateVersion7();
        var sucId = Guid.CreateVersion7();
        var c0 = CuentaAporte.Abrir("APO-01-000010", Guid.CreateVersion7(), prodId, sucId, 20m, Hoy);
        var c1 = CuentaAporte.Abrir("APO-01-000011", Guid.CreateVersion7(), prodId, sucId, 20m, Hoy);
        var c2 = CuentaAporte.Abrir("APO-01-000012", Guid.CreateVersion7(), prodId, sucId, 20m, Hoy);
        c0.Comprar(1, Cajero, fechaValor: Hoy);
        c1.Comprar(2, Cajero, fechaValor: Hoy);
        c2.Comprar(3, Cajero, fechaValor: Hoy);

        var cuentas = Substitute.For<ICuentaAporteRepositorio>();
        cuentas.ExisteDividendoDelEjercicioAsync(2025, Arg.Any<CancellationToken>()).Returns(false);
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns([c0, c1, c2]);
        var (asientos, guardados) = CapturarAsientos();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        var handler = new DistribuirExcedentesHandler(
            cuentas, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ActividadesAporte(), Substitute.For<ICierreContableRepositorio>(), uow, fecha);

        var res = await handler.Handle(new DistribuirExcedentes(2025, 10.00m, "CONTADOR1"), CancellationToken.None);

        Assert.True(res.EsExitoso, string.Join(" | ", res.Errores.Select(e => e.Mensaje)));
        Assert.Equal(3, res.Valor);
        Assert.Equal(1.66m, c0.ExcedentePorPagar);
        Assert.Equal(3.33m, c1.ExcedentePorPagar);
        Assert.Equal(5.01m, c2.ExcedentePorPagar);
        Assert.Equal(10.00m, c0.ExcedentePorPagar + c1.ExcedentePorPagar + c2.ExcedentePorPagar);
        var asiento = Assert.Single(guardados);
        Assert.Equal(ContabilizadorDeAportes.OrigenExcedenteDeclarado, asiento.Origen);
        Assert.True(asiento.EstaBalanceado);
        Assert.Equal(10.00m, asiento.TotalDebe);

        // Segundo reparto del mismo ejercicio se rechaza
        cuentas.ExisteDividendoDelEjercicioAsync(2025, Arg.Any<CancellationToken>()).Returns(true);
        var repetido = await handler.Handle(new DistribuirExcedentes(2025, 10.00m, "CONTADOR1"), CancellationToken.None);
        Assert.False(repetido.EsExitoso);
        Assert.Equal("BUSINESS_RULE", repetido.Errores[0].Codigo);
    }

    [Fact]
    public async Task PagarDividendoYCerrarCuentaAporte_MuevenCajaYGeneranAsientosBalanceados()
    {
        var cuenta = CuentaAporte.Abrir("APO-01-000020", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 25m, Hoy);
        cuenta.Comprar(2, Cajero, fechaValor: Hoy);
        cuenta.AcreditarDividendo(12.50m, "CONTADOR1", 2025, fechaValor: Hoy);

        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 500m, Cajero);

        var cuentas = Substitute.For<ICuentaAporteRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        var (asientos, guardados) = CapturarAsientos();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        var cierres = Substitute.For<ICierreContableRepositorio>();

        var pagar = new PagarDividendoHandler(
            cuentas, medios, turnos, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            RolesAporte(), ActividadesAporte(), cierres, uow, fecha);
        var rPago = await pagar.Handle(new PagarDividendo(cuenta.Id, efectivo.Id, Cajero, turno.Id), CancellationToken.None);

        Assert.True(rPago.EsExitoso, string.Join(" | ", rPago.Errores.Select(e => e.Mensaje)));
        Assert.Equal(12.50m, rPago.Valor);
        Assert.Equal(0m, cuenta.ExcedentePorPagar);
        Assert.Equal(487.50m, turno.SaldoSistema);

        var cerrar = new CerrarCuentaAporteHandler(
            cuentas, medios, turnos, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            RolesAporte(), ActividadesAporte(), uow, fecha, cierres);
        var rCierre = await cerrar.Handle(new CerrarCuentaAporte(cuenta.Id, efectivo.Id, Cajero, turno.Id), CancellationToken.None);

        Assert.True(rCierre.EsExitoso, string.Join(" | ", rCierre.Errores.Select(e => e.Mensaje)));
        Assert.Equal(EstadoCuentaAporte.Cerrada, cuenta.Estado);
        Assert.Equal(437.50m, turno.SaldoSistema);
        Assert.Equal(2, guardados.Count);
        Assert.Contains(guardados, a => a.Origen == ContabilizadorDeAportes.OrigenExcedentePagado && a.EstaBalanceado && a.TotalDebe == 12.50m);
        Assert.Contains(guardados, a => a.Origen == ContabilizadorDeAportes.OrigenDevolucion && a.EstaBalanceado && a.TotalDebe == 50m);
    }

    [Fact]
    public async Task PagarDividendo_FechaBloqueadaPorCierreContable_RechazaYNoGuarda()
    {
        var cuenta = CuentaAporte.Abrir("APO-01-000021", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 25m, Hoy);
        cuenta.Comprar(2, Cajero, fechaValor: Hoy);
        cuenta.AcreditarDividendo(12.50m, "CONTADOR1", 2025, fechaValor: Hoy);

        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 500m, Cajero);
        var cuentas = Substitute.For<ICuentaAporteRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(cuenta.SucursalId, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(cuenta.SucursalId, Hoy, "CONTADOR1"));
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);

        var pagar = new PagarDividendoHandler(
            cuentas, medios, turnos, ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            RolesAporte(), ActividadesAporte(), cierres, uow, fecha);
        var res = await pagar.Handle(new PagarDividendo(cuenta.Id, efectivo.Id, Cajero, turno.Id), CancellationToken.None);

        Assert.False(res.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", res.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
