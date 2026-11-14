using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

public sealed class DpfHandlersTests
{
    private static int _secuencial;

    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static IFechaOperativa Fecha(DateOnly hoy)
    {
        var f = Substitute.For<IFechaOperativa>();
        f.Hoy.Returns(hoy);
        return f;
    }

    private sealed record MundoDpf(
        Cliente Cliente,
        ProductoAhorro Producto,
        Sucursal Sucursal,
        MedioPago Medio,
        IClienteRepositorio Clientes,
        IProductoAhorroRepositorio Productos,
        ISucursalRepositorio Sucursales,
        ISecuenciaCuenta Secuencias,
        ICuentaAhorroRepositorio Cuentas,
        IMedioPagoRepositorio Medios);

    private static MundoDpf Mundo()
    {
        var sucursal = Sucursal.Crear("Matriz", "01");
        var cliente = Cliente.Crear(
            GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencial)),
            "1101010104", TipoDocumento.Cedula, "Juan", "Perez",
            sucursal.Id, new DateOnly(2026, 1, 1), "T");
        cliente.Aprobar("T");
        var producto = ProductoAhorro.Crear("DPF 12 meses", "DPF1", TipoProductoAhorro.PlazoFijo, 6m, 12, terminos: TerminosAhorro.Crear(saldoMinimoApertura: 100m));
        producto.Habilitar(); // el producto nace sin habilitar
        var medio = MedioPago.Crear("Transferencia", esEfectivo: false);

        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(sucursal.Id, Arg.Any<CancellationToken>()).Returns(sucursal);
        var secuencias = Substitute.For<ISecuenciaCuenta>();
        secuencias.SiguienteAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(1);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorNumeroAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((CuentaAhorro?)null);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(medio);

        return new MundoDpf(cliente, producto, sucursal, medio,
            clientes, productos, sucursales, secuencias, cuentas, medios);
    }

    private static ConstituirDpfHandler ConstituirHandler(MundoDpf m, DateOnly hoy, SICAFIN.Domain.Caja.ITurnoCajaRepositorio? turnos = null)
    {
        turnos ??= Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>();
        var asientos = ContabilidadPruebas.Asientos();
        var plan = ContabilidadPruebas.Plan();
        var periodos = ContabilidadPruebas.Periodos();
        return new ConstituirDpfHandler(m.Clientes, m.Productos, m.Sucursales, m.Secuencias,
            m.Cuentas, m.Medios, turnos, asientos, plan, periodos, ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICargoRepositorio>(), Substitute.For<ICargoCuentaAhorroRepositorio>(),
            Substitute.For<ICierreContableRepositorio>(), Uow(), Fecha(hoy));
    }

    [Fact]
    public async Task ConstituirDpf_Efectivo_EnlazaCajaYLibroConLaMismaOperacion()
    {
        var m = Mundo(); var hoy = new DateOnly(2026, 1, 1);
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true);
        m.Medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turno = SICAFIN.Domain.Caja.TurnoCaja.Abrir(Guid.NewGuid(), Guid.NewGuid(), 0m, "T");
        var turnos = Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        CuentaAhorro? cuenta = null;
        await m.Cuentas.AgregarAsync(Arg.Do<CuentaAhorro>(c => cuenta = c), Arg.Any<CancellationToken>());

        var result = await ConstituirHandler(m, hoy, turnos).Handle(
            new ConstituirDpf(m.Cliente.Id, m.Producto.Id, 1000m, 360, efectivo.Id, turno.Id, "T"), CancellationToken.None);

        Assert.True(result.EsExitoso, string.Join("; ", result.Errores.Select(e => e.Mensaje)));
        var movimiento = Assert.Single(cuenta!.Movimientos);
        var caja = Assert.Single(turno.Movimientos);
        Assert.NotNull(movimiento.OperacionId);
        Assert.Equal(movimiento.OperacionId, caja.OperacionId);
        Assert.Equal(movimiento.FechaValor, caja.FechaValor);
        Assert.Equal(movimiento.Monto, caja.Monto);
        Assert.Equal(1000m, turno.SaldoSistema);
    }

    [Fact]
    public async Task ConstituirDpf_PlazoDistinto_Falla()
    {
        var m = Mundo();
        var r = await ConstituirHandler(m, new DateOnly(2026, 1, 1)).Handle(
            new ConstituirDpf(m.Cliente.Id, m.Producto.Id, 1000m, 100, m.Medio.Id, null, "T"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task ConstituirDpf_Ok_ConVencimiento()
    {
        var m = Mundo();
        var hoy = new DateOnly(2026, 1, 1);
        CuentaAhorro? creada = null;
        await m.Cuentas.AgregarAsync(Arg.Do<CuentaAhorro>(c => creada = c), Arg.Any<CancellationToken>());

        var r = await ConstituirHandler(m, hoy).Handle(
            new ConstituirDpf(m.Cliente.Id, m.Producto.Id, 1000m, 360, m.Medio.Id, null, "T"),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.NotNull(creada);
        Assert.Equal(360, creada!.PlazoDias);
        Assert.Equal(hoy.AddDays(360), creada.FechaVencimiento);
        Assert.Equal(1000m, creada.Saldo);
        Assert.Equal(6m, creada.TasaPactada);

        // El depósito copia los términos del producto, como cualquier cuenta de ahorro.
        Assert.Equal(m.Producto.Terminos, creada.Terminos);
        Assert.Equal(100m, creada.Terminos.SaldoMinimoApertura);
        Assert.NotSame(m.Producto.Terminos, creada.Terminos);
    }

    [Fact]
    public async Task LiquidarDpf_PreVencimiento_Falla()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000071", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 6m, new DateOnly(2026, 1, 1), 360);
        cuenta.Depositar(1000m, cuenta.FechaApertura, "T");
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Transferencia", esEfectivo: false));

        var handler = new LiquidarDpfHandler(cuentas, medios,
            Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>(),
            Substitute.For<IGrupoImpuestoRepositorio>(),
            ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICierreContableRepositorio>(),
            CargosDeLaCuenta(),
            Uow(), Fecha(new DateOnly(2026, 2, 1)));

        var r = await handler.Handle(
            new LiquidarDpf(cuenta.Id, Guid.CreateVersion7(), null, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task LiquidarDpf_Vencida_LiquidaYCierra()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000072", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 6m, new DateOnly(2025, 1, 1), 360);
        cuenta.Depositar(1000m, cuenta.FechaApertura, "T");
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Transferencia", esEfectivo: false));
        var impuestos = Substitute.For<IGrupoImpuestoRepositorio>();
        var cierres = Substitute.For<ICierreContableRepositorio>();

        var handler = new LiquidarDpfHandler(cuentas, medios,
            Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>(),
            impuestos,
            ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(),
            cierres,
            CargosDeLaCuenta(),
            Uow(), Fecha(new DateOnly(2026, 2, 1)));

        var r = await handler.Handle(
            new LiquidarDpf(cuenta.Id, Guid.CreateVersion7(), null, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.True(r.Valor >= 1000m);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
        Assert.Equal(0m, cuenta.Saldo);
    }

    // ---- Los cargos de la cuenta al liquidar -------------------------------------------------------

    private static ICargoCuentaAhorroRepositorio CargosDeLaCuenta(params CargoCuentaAhorro[] cargos)
    {
        var repo = Substitute.For<ICargoCuentaAhorroRepositorio>();
        repo.ListarActivosAsync(Arg.Any<Guid>(), Arg.Any<MomentoCargo?>(), Arg.Any<CancellationToken>())
            .Returns(cargos.ToList());
        return repo;
    }

    private static (LiquidarDpfHandler Handler, CuentaAhorro Cuenta, IUnitOfWork Uow) ArmarLiquidacion(
        params CargoCuentaAhorro[] cargosDeLaCuenta)
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000073", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 6m, new DateOnly(2025, 1, 1), 360);
        cuenta.Depositar(1000m, cuenta.FechaApertura, "T");
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Transferencia", esEfectivo: false));
        var uow = Uow();

        var handler = new LiquidarDpfHandler(cuentas, medios,
            Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>(),
            Substitute.For<IGrupoImpuestoRepositorio>(),
            ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICierreContableRepositorio>(),
            CargosDeLaCuenta(cargosDeLaCuenta), uow, Fecha(new DateOnly(2026, 2, 1)));

        return (handler, cuenta, uow);
    }

    /// <summary>Cargo anual de 12,00 asignado en la fecha dada: vence en el primer mes/día que no la precede.</summary>
    private static CargoCuentaAhorro Anual(Guid cuentaId, int mes, int dia, DateOnly asignadoEl) =>
        CargoCuentaAhorro.Asignar(cuentaId,
            Cargo.Crear("Mantenimiento anual", 12m, AplicaCargoA.Ahorro, MomentoCargo.Anual, mesCobro: mes, diaCobro: dia),
            new DateOnly(2025, 1, 1), asignadoEl);

    [Fact]
    public async Task LiquidarDpf_ConUnCargoVencidoSinCobrar_Rechaza_SinTocarLaCuenta()
    {
        // La cuenta liquidada ya no entra al cobro de vencidos: el cargo se cobra o se exonera antes de liquidar.
        var vencido = Anual(Guid.CreateVersion7(), 1, 15, new DateOnly(2025, 1, 1));   // venció el 2025-01-15
        var (handler, cuenta, uow) = ArmarLiquidacion(vencido);

        var r = await handler.Handle(
            new LiquidarDpf(cuenta.Id, Guid.CreateVersion7(), null, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("Mantenimiento anual", r.Errores[0].Mensaje);
        Assert.Contains("Cóbrelos o exonérelos", r.Errores[0].Mensaje);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
        Assert.Equal(1000m, cuenta.Saldo);
        Assert.Equal(12m, vencido.MontoPendiente);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LiquidarDpf_DaDeBajaLosCargosQueSiguenVigentes()
    {
        var futuro = Anual(Guid.CreateVersion7(), 12, 31, new DateOnly(2026, 1, 1));   // vence el 2026-12-31
        var (handler, cuenta, _) = ArmarLiquidacion(futuro);

        var r = await handler.Handle(
            new LiquidarDpf(cuenta.Id, Guid.CreateVersion7(), null, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
        Assert.Equal(EstadoCargoCuenta.Inactivo, futuro.Estado);
        Assert.Equal(new DateOnly(2026, 2, 1), futuro.FechaInactivacion);
        Assert.Equal(0m, futuro.MontoPendiente);
    }
}
