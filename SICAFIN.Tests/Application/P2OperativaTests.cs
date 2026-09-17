using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// P2 catálogos y operativa: feriados, gracia de mora, cierre diario y DPF.
/// </summary>
public sealed class P2OperativaTests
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

    private static Credito CreditoVencido()
    {
        var c = Credito.Solicitar("CRE-01-000031", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        c.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        c.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return c;
    }

    private static List<RangoMora> Rangos()
    {
        var canasta = Guid.CreateVersion7();
        return
        [
            RangoMora.Crear("A1", "Al día", 0, 0, 1m, canasta),
            RangoMora.Crear("A2", "De 1 a 15", 1, 15, 2m, canasta)
        ];
    }

    private static IConfiguracionRepositorio Gracia(string dias)
    {
        var cfg = Substitute.For<IConfiguracionRepositorio>();
        cfg.ObtenerPorClaveAsync("DIAS_GRACIA_MORA", Arg.Any<CancellationToken>())
            .Returns(ConfiguracionSistema.Crear("DIAS_GRACIA_MORA", dias));
        return cfg;
    }

    private static async Task<Resultado<int>> CalificarConGraciaAsync(string gracia)
    {
        var hoy = new DateOnly(2026, 2, 16);
        var credito = CreditoVencido();
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns([credito]);
        var rangos = Substitute.For<IRangoMoraRepositorio>();
        rangos.ListarAsync(Arg.Any<CancellationToken>()).Returns(Rangos());
        var mapas = Substitute.For<IMapeoProductoCanastaRepositorio>();
        var etiquetas = Substitute.For<IEtiquetaMoraRepositorio>();
        var pausas = Substitute.For<IPausaMoraRepositorio>();

        var handler = new CalificarMoraDiariaHandler(creditos, rangos, mapas, etiquetas, pausas,
            Uow(), Fecha(hoy), null, null, null, Gracia(gracia));
        var r = await handler.Handle(new CalificarMoraDiaria("SISTEMA"), CancellationToken.None);
        Assert.True(r.EsExitoso);
        return r;
    }

    [Fact]
    public async Task MoraDiaria_ConGracia3_Califica41Dias()
    {
        var r = await CalificarConGraciaAsync("3");
        Assert.Equal(1, r.Valor);
    }

    [Fact]
    public async Task MoraDiaria_ConGracia100_Omite41Dias()
    {
        var r = await CalificarConGraciaAsync("100");
        Assert.Equal(0, r.Valor);
    }

    [Fact]
    public async Task ReactivarFeriado_Ok()
    {
        var feriado = Feriado.Crear("Navidad", new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25));
        feriado.Desactivar();
        var repos = Substitute.For<IFeriadoRepositorio>();
        repos.ObtenerPorIdAsync(feriado.Id, Arg.Any<CancellationToken>()).Returns(feriado);

        var r = await new ReactivarFeriadoHandler(repos, Uow())
            .Handle(new ReactivarFeriado(feriado.Id, "ADMIN"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(feriado.Activo);
    }

    [Fact]
    public async Task ReactivarFeriado_Inexistente_NotFound()
    {
        var repos = Substitute.For<IFeriadoRepositorio>();
        var r = await new ReactivarFeriadoHandler(repos, Uow())
            .Handle(new ReactivarFeriado(Guid.CreateVersion7(), "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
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
        var producto = ProductoAhorro.Crear("DPF 12 meses", TipoProductoAhorro.PlazoFijo, 6m, 100m, 12);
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

    private static ConstituirDpfHandler ConstituirHandler(MundoDpf m, DateOnly hoy)
    {
        var turnos = Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>();
        var asientos = Substitute.For<IAsientoRepositorio>();
        var plan = Substitute.For<ICuentaContableRepositorio>();
        var periodos = Substitute.For<IPeriodoRepositorio>();
        var mapeos = Substitute.For<IMapeoContableRepositorio>();
        return new ConstituirDpfHandler(m.Clientes, m.Productos, m.Sucursales, m.Secuencias,
            m.Cuentas, m.Medios, turnos, asientos, plan, periodos, mapeos, Uow(), Fecha(hoy));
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

        Assert.True(r.EsExitoso);
        Assert.NotNull(creada);
        Assert.Equal(360, creada!.PlazoDias);
        Assert.Equal(hoy.AddDays(360), creada.FechaVencimiento);
        Assert.Equal(1000m, creada.Saldo);
    }

    [Fact]
    public async Task LiquidarDpf_PreVencimiento_Falla()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000071", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 6m, new DateOnly(2026, 1, 1), 360);
        cuenta.Depositar(1000m, "T");
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Transferencia", esEfectivo: false));

        var handler = new LiquidarDpfHandler(cuentas, medios,
            Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>(),
            Substitute.For<IGrupoImpuestoRepositorio>(),
            Substitute.For<IAsientoRepositorio>(),
            Substitute.For<ICuentaContableRepositorio>(),
            Substitute.For<IPeriodoRepositorio>(),
            Substitute.For<IMapeoContableRepositorio>(),
            Substitute.For<ICierreContableRepositorio>(),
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
        cuenta.Depositar(1000m, "T");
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
            Substitute.For<IAsientoRepositorio>(),
            Substitute.For<ICuentaContableRepositorio>(),
            Substitute.For<IPeriodoRepositorio>(),
            Substitute.For<IMapeoContableRepositorio>(),
            cierres,
            Uow(), Fecha(new DateOnly(2026, 2, 1)));

        var r = await handler.Handle(
            new LiquidarDpf(cuenta.Id, Guid.CreateVersion7(), null, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(r.Valor >= 1000m);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
        Assert.Equal(0m, cuenta.Saldo);
    }

    [Fact]
    public async Task CierreDiario_EnDiaDeCierre_OrquestaAmbos()
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(2));
        mediador.Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(5));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 30)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(2, r.Valor.CalificadosMora);
        Assert.True(r.Valor.InteresEjecutado);
        Assert.Equal(5, r.Valor.CuentasConInteres);
    }

    [Fact]
    public async Task CierreDiario_FueraDeCierre_SoloMora()
    {
        var mediador = Substitute.For<MediatR.ISender>();
        mediador.Send(Arg.Any<CalificarMoraDiaria>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<int>.Exitoso(2));

        var handler = new ProcesarCierreDiarioSistemaHandler(mediador, Fecha(new DateOnly(2026, 1, 15)));
        var r = await handler.Handle(new ProcesarCierreDiarioSistema("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(2, r.Valor.CalificadosMora);
        Assert.False(r.Valor.InteresEjecutado);
        await mediador.DidNotReceive().Send(Arg.Any<EjecutarInteresMensual>(), Arg.Any<CancellationToken>());
    }
}
