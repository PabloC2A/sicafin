using NSubstitute;
using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Casos de uso que antes la UI encadenaba en varios comandos (con resultados
/// ignorados) y ahora son UNA transacción: o se confirma todo o nada.
/// </summary>
public sealed class OperacionesAtomicasTests
{
    private const string Usuario = "CAJERO1";
    private static readonly DateOnly Hoy = new(2026, 9, 23);
    private static int _secuencial;

    private static Cliente ClienteActivo(Guid sucursalId, string cedula = "1101010104")
    {
        var cliente = Cliente.Crear(
            GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencial)),
            cedula, TipoDocumento.Cedula, "Juan", "Perez", sucursalId, new DateOnly(2026, 1, 1), "T");
        cliente.Aprobar("T");
        return cliente;
    }

    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static IFechaOperativa Fecha()
    {
        var f = Substitute.For<IFechaOperativa>();
        f.Hoy.Returns(Hoy);
        return f;
    }

    // ── Apertura de libreta con depósito inicial ─────────────────────────

    private sealed record MundoAhorro(
        Cliente Cliente, ProductoAhorro Producto, MedioPago Efectivo, TurnoCaja Turno,
        ISecuenciaCuenta Secuencias, ICuentaAhorroRepositorio Cuentas, ITurnoCajaRepositorio Turnos,
        IUnitOfWork Uow, AbrirCuentaAhorroHandler Handler);

    private static MundoAhorro Ahorro(ProductoAhorro? productoDado = null)
    {
        var sucursal = Sucursal.Crear("Matriz", "01");
        var cliente = ClienteActivo(sucursal.Id);
        var producto = productoDado ?? ProductoAhorro.Crear("Ahorro a la vista", "AHOR", TipoProductoAhorro.Vista, 2m);
        producto.Habilitar(); // el producto nace sin habilitar
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 500m, Usuario);

        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(sucursal.Id, Arg.Any<CancellationToken>()).Returns(sucursal);
        var secuencias = Substitute.For<ISecuenciaCuenta>();
        secuencias.SiguienteAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(1);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorNumeroAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((CuentaAhorro?)null);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Uow();

        var solicitudes = new SolicitudDeCuentaAhorro(clientes, productos, sucursales, secuencias, cuentas);
        var activacion = new ActivacionDeCuentaAhorro(
            cuentas, turnos, ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICargoRepositorio>(), Substitute.For<ICargoCuentaAhorroRepositorio>(),
            Substitute.For<ICierreContableRepositorio>());
        var handler = new AbrirCuentaAhorroHandler(solicitudes, activacion, medios, turnos, uow, Fecha());

        return new MundoAhorro(cliente, producto, efectivo, turno, secuencias, cuentas, turnos, uow, handler);
    }

    [Fact]
    public async Task AbrirCuentaAhorro_ConDepositoInicial_AbreYDepositaEnUnSoloGuardado()
    {
        var m = Ahorro();
        CuentaAhorro? creada = null;
        await m.Cuentas.AgregarAsync(Arg.Do<CuentaAhorro>(c => creada = c), Arg.Any<CancellationToken>());

        var r = await m.Handler.Handle(
            new AbrirCuentaAhorro(m.Cliente.Id, m.Producto.Id, Usuario, 150m, m.Efectivo.Id, m.Turno.Id),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.NotNull(creada);
        Assert.Equal(150m, creada.Saldo);
        Assert.Equal(650m, m.Turno.SaldoSistema);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbrirCuentaAhorro_DepositoEnEfectivoSinTurno_NoAbreLaCuenta()
    {
        var m = Ahorro();

        var r = await m.Handler.Handle(
            new AbrirCuentaAhorro(m.Cliente.Id, m.Producto.Id, Usuario, 150m, m.Efectivo.Id, TurnoId: null),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        await m.Cuentas.DidNotReceive().AgregarAsync(Arg.Any<CuentaAhorro>(), Arg.Any<CancellationToken>());
        await m.Secuencias.DidNotReceive().SiguienteAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbrirCuentaAhorro_MedioInexistente_NoAbreLaCuenta()
    {
        var m = Ahorro();

        var r = await m.Handler.Handle(
            new AbrirCuentaAhorro(m.Cliente.Id, m.Producto.Id, Usuario, 150m, Guid.CreateVersion7(), m.Turno.Id),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbrirCuentaAhorro_ConUnProductoDePlazoFijo_SeRechazaYNoGastaElSecuencial()
    {
        // Abierto como libreta, una cuenta a la vista ganaría la tasa de un depósito: el plazo fijo se constituye.
        var m = Ahorro(ProductoAhorro.Crear("DPF 12 meses", "DPF1", TipoProductoAhorro.PlazoFijo, 6m, 12));

        var r = await m.Handler.Handle(
            new AbrirCuentaAhorro(m.Cliente.Id, m.Producto.Id, Usuario, 150m, m.Efectivo.Id, m.Turno.Id),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("plazo fijo", r.Errores[0].Mensaje);
        await m.Cuentas.DidNotReceive().AgregarAsync(Arg.Any<CuentaAhorro>(), Arg.Any<CancellationToken>());
        await m.Secuencias.DidNotReceive().SiguienteAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbrirCuentaAhorro_SinDeposito_SoloAbre()
    {
        var m = Ahorro();
        CuentaAhorro? creada = null;
        await m.Cuentas.AgregarAsync(Arg.Do<CuentaAhorro>(c => creada = c), Arg.Any<CancellationToken>());

        var r = await m.Handler.Handle(
            new AbrirCuentaAhorro(m.Cliente.Id, m.Producto.Id, Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(0m, creada!.Saldo);
        Assert.Equal(500m, m.Turno.SaldoSistema);
        m.Turnos.DidNotReceive().Actualizar(Arg.Any<TurnoCaja>());
    }

    // ── Solicitud de crédito con garantes y garantías ────────────────────

    private sealed record MundoCredito(
        Cliente Solicitante, ProductoCredito Producto, IClienteRepositorio Clientes,
        ICreditoRepositorio Creditos, IUnitOfWork Uow, SolicitarCreditoHandler Handler);

    private static MundoCredito Credito()
    {
        var sucursal = Sucursal.Crear("Matriz", "01");
        var solicitante = ClienteActivo(sucursal.Id);
        var producto = ProductoCredito.Crear("Consumo", 18m, 100m, 5000m, 24, requiereGarante: true);
        producto.Habilitar(); // el producto nace sin habilitar

        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.ObtenerPorIdAsync(solicitante.Id, Arg.Any<CancellationToken>()).Returns(solicitante);
        var productos = Substitute.For<IProductoCreditoRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(sucursal.Id, Arg.Any<CancellationToken>()).Returns(sucursal);
        var secuencias = Substitute.For<ISecuenciaCuenta>();
        secuencias.SiguienteAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(1);
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorNumeroAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Credito?)null);
        var uow = Uow();

        var handler = new SolicitarCreditoHandler(
            clientes, productos, sucursales, secuencias, creditos, uow, Fecha());
        return new MundoCredito(solicitante, producto, clientes, creditos, uow, handler);
    }

    [Fact]
    public async Task SolicitarCredito_ConGarantesYGarantias_RegistraTodoEnUnSoloGuardado()
    {
        var m = Credito();
        var garante = ClienteActivo(m.Solicitante.SucursalId, "1710034065");
        m.Clientes.ObtenerPorIdAsync(garante.Id, Arg.Any<CancellationToken>()).Returns(garante);
        Credito? creado = null;
        await m.Creditos.AgregarAsync(Arg.Do<Credito>(c => creado = c), Arg.Any<CancellationToken>());

        var r = await m.Handler.Handle(new SolicitarCredito(
            m.Solicitante.Id, m.Producto.Id, 1200m, 12, Usuario,
            [new GaranteSolicitado(garante.Id, 600m)],
            [new GarantiaSolicitada("Vehículo", 3000m)]), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.NotNull(creado);
        Assert.Single(creado.Garantes);
        Assert.Single(creado.Garantias);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SolicitarCredito_GaranteInactivo_NoRegistraLaSolicitud()
    {
        var m = Credito();
        var inactivo = Cliente.Crear(
            GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencial)),
            "1710034065", TipoDocumento.Cedula, "Ana", "Mora", m.Solicitante.SucursalId,
            new DateOnly(2026, 1, 1), "T");
        m.Clientes.ObtenerPorIdAsync(inactivo.Id, Arg.Any<CancellationToken>()).Returns(inactivo);

        var r = await m.Handler.Handle(new SolicitarCredito(
            m.Solicitante.Id, m.Producto.Id, 1200m, 12, Usuario,
            [new GaranteSolicitado(inactivo.Id, 600m)]), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await m.Creditos.DidNotReceive().AgregarAsync(Arg.Any<Credito>(), Arg.Any<CancellationToken>());
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SolicitarCredito_SolicitanteComoSuPropioGarante_NoRegistraLaSolicitud()
    {
        var m = Credito();

        var r = await m.Handler.Handle(new SolicitarCredito(
            m.Solicitante.Id, m.Producto.Id, 1200m, 12, Usuario,
            [new GaranteSolicitado(m.Solicitante.Id, 600m)]), CancellationToken.None);

        Assert.False(r.EsExitoso);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
