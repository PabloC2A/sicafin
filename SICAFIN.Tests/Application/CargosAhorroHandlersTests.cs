using NSubstitute;
using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Cargos de la cuenta de ahorros en los flujos que mueven dinero: apertura (activación), retiro (comisión) y cobro de
/// vencidos. Invariante en todos: cada cobro descuenta la libreta, deja constancia en el cargo y asienta lo mismo;
/// ninguno deja la cuenta con saldo negativo ni un cobro a medias.
/// </summary>
public sealed class CargosAhorroHandlersTests
{
    private const string Usuario = "CAJERO1";
    private const string CuentaIngreso = "5.4.90.05.15";
    private static readonly DateOnly Hoy = new(2026, 11, 20);

    // ---- Armado ---------------------------------------------------------------------------------

    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static IFechaOperativa Fecha(DateOnly? hoy = null)
    {
        var f = Substitute.For<IFechaOperativa>();
        f.Hoy.Returns(hoy ?? Hoy);
        return f;
    }

    private static int _numero;

    private static CuentaAhorro Cuenta(decimal saldo, TerminosAhorro? terminos = null)
    {
        var n = Interlocked.Increment(ref _numero);
        var cuenta = CuentaAhorro.Abrir($"AHO-01-{n:D6}", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, new DateOnly(2026, 10, 1), terminos: terminos);
        if (saldo > 0)
            cuenta.Depositar(saldo, cuenta.FechaApertura, Usuario);
        return cuenta;
    }

    private static Cargo Catalogo(MomentoCargo momento, decimal monto, string nombre,
        TipoCalculoCargo calculo = TipoCalculoCargo.Fijo, int? mes = null, int? dia = null, int? intervalo = null,
        string? cuentaIngreso = null) =>
        Cargo.Crear(nombre, monto, AplicaCargoA.Ahorro, momento, tipoCalculo: calculo,
            mesCobro: mes, diaCobro: dia, intervalo: intervalo, cuentaIngresoCodigo: cuentaIngreso);

    private static ICargoRepositorio Definiciones(params Cargo[] cargos)
    {
        var repo = Substitute.For<ICargoRepositorio>();
        repo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => cargos.FirstOrDefault(c => c.Id == (Guid)call[0]!));
        return repo;
    }

    private static ContextoCobroCargo Contexto(
        ICuentaAhorroRepositorio cuentas, ICargoCuentaAhorroRepositorio cargosCuenta, ICargoRepositorio catalogo,
        IAsientoRepositorio asientos) =>
        new(cuentas, cargosCuenta, catalogo, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICierreContableRepositorio>());

    private static ProductoAhorro ProductoConCargos(params Cargo[] cargos)
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);
        var asociados = new List<Cargo>();
        foreach (var cargo in cargos)
        {
            producto.AsociarCargo(cargo, asociados);
            asociados.Add(cargo);
        }

        return producto;
    }

    private static string Mensajes<T>(Resultado<T> r) => string.Join(" | ", r.Errores.Select(e => e.Mensaje));

    // ---- Apertura: los cargos del producto --------------------------------------------------------

    [Fact]
    public async Task Apertura_SinCargosEnElProducto_NoHaceNada()
    {
        var cuenta = Cuenta(100m);
        var cargosCuenta = Substitute.For<ICargoCuentaAhorroRepositorio>();
        var asientos = ContabilidadPruebas.Asientos();

        var r = await CargosDeApertura.AplicarAsync(
            Contexto(Substitute.For<ICuentaAhorroRepositorio>(), cargosCuenta, Definiciones(), asientos),
            ProductoConCargos(), cuenta, Usuario, Hoy, CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(100m, cuenta.Saldo);
        await cargosCuenta.DidNotReceive().AgregarAsync(Arg.Any<CargoCuentaAhorro>(), Arg.Any<CancellationToken>());
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apertura_AsignaLosCargosDelProductoYCobraLaActivacion()
    {
        var activacion = Catalogo(MomentoCargo.ActivacionCuenta, 2.50m, "Activación", cuentaIngreso: CuentaIngreso);
        var mensual = Catalogo(MomentoCargo.Mensual, 1m, "Mantenimiento", mes: 1, dia: 15, intervalo: 1);
        var retiro = Catalogo(MomentoCargo.Retiro, 1m, "Retiro", TipoCalculoCargo.PorcentajeDelMonto);
        var puntual = Catalogo(MomentoCargo.FechaEspecifica, 9m, "Puntual");
        var producto = ProductoConCargos(activacion, mensual, retiro, puntual);
        var cuenta = Cuenta(100m);

        var asignados = new List<CargoCuentaAhorro>();
        var cargosCuenta = Substitute.For<ICargoCuentaAhorroRepositorio>();
        await cargosCuenta.AgregarAsync(Arg.Do<CargoCuentaAhorro>(asignados.Add), Arg.Any<CancellationToken>());
        var asientos = ContabilidadPruebas.Asientos();

        var r = await CargosDeApertura.AplicarAsync(
            Contexto(Substitute.For<ICuentaAhorroRepositorio>(), cargosCuenta,
                Definiciones(activacion, mensual, retiro, puntual), asientos),
            producto, cuenta, Usuario, Hoy, CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        // Los de fecha específica piden fecha propia: no se asignan solos.
        Assert.Equal(3, asignados.Count);
        Assert.DoesNotContain(asignados, c => c.Momento == MomentoCargo.FechaEspecifica);

        var cobrada = asignados.Single(c => c.Momento == MomentoCargo.ActivacionCuenta);
        Assert.Equal(EstadoCargoCuenta.Pagado, cobrada.Estado);
        Assert.Equal(2.50m, cobrada.MontoPagado);
        Assert.Equal(97.50m, cuenta.Saldo);
        Assert.Contains(cuenta.Movimientos,
            m => m.Tipo == TipoMovimientoAhorro.Cargo && m.Monto == 2.50m && m.Descripcion == "Activación");

        // La mensual queda con su primer vencimiento calculado desde hoy (20-nov): el 15 de diciembre.
        Assert.Equal(new DateOnly(2026, 12, 15), asignados.Single(c => c.Momento == MomentoCargo.Mensual).FechaVencimiento);

        // Un solo asiento (la activación), balanceado: debita el control de depósitos del socio y acredita la cuenta de ingreso
        // propia del cargo.
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado
                && a.Partidas.Any(p => p.CuentaCodigo == CuentaIngreso && p.Haber == 2.50m)
                && a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 2.50m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apertura_SinCuentaDeIngresoPropia_AcreditaLaDelMapeoDeLaOperacion()
    {
        var activacion = Catalogo(MomentoCargo.ActivacionCuenta, 2m, "Activación");
        var cuenta = Cuenta(50m);
        var asientos = ContabilidadPruebas.Asientos();

        var r = await CargosDeApertura.AplicarAsync(
            Contexto(Substitute.For<ICuentaAhorroRepositorio>(), Substitute.For<ICargoCuentaAhorroRepositorio>(),
                Definiciones(activacion), asientos),
            ProductoConCargos(activacion), cuenta, Usuario, Hoy, CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        // Sin cuenta de ingreso propia, acredita el rol de ingresos por cargos del producto y debita el control del socio.
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.Partidas.Any(p => p.CuentaCodigo == "5.4.90.05.05" && p.Haber == 2m)
                && a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 2m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apertura_ConUnDepositoQueNoCubreLaActivacion_Rechaza_SinTocarLaCuenta()
    {
        var activacion = Catalogo(MomentoCargo.ActivacionCuenta, 2.50m, "Activación");
        var cuenta = Cuenta(1m);
        var cargosCuenta = Substitute.For<ICargoCuentaAhorroRepositorio>();
        var asientos = ContabilidadPruebas.Asientos();

        var r = await CargosDeApertura.AplicarAsync(
            Contexto(Substitute.For<ICuentaAhorroRepositorio>(), cargosCuenta, Definiciones(activacion), asientos),
            ProductoConCargos(activacion), cuenta, Usuario, Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("no cubre los cargos de activación", r.Errores[0].Mensaje);
        Assert.Equal(1m, cuenta.Saldo);
        await cargosCuenta.DidNotReceive().AgregarAsync(Arg.Any<CargoCuentaAhorro>(), Arg.Any<CancellationToken>());
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apertura_ElDepositoInicialNoPuedeGastarseEnLosCargosPasandoElPiso()
    {
        // Saldo 5 con saldo mínimo requerido de 4: solo 1 queda disponible y el cargo de activación cuesta 2,50. El saldo
        // total lo cubre, pero el piso no: la cuenta no se abre.
        var activacion = Catalogo(MomentoCargo.ActivacionCuenta, 2.50m, "Activación");
        var cuenta = Cuenta(5m, TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 4m));
        var cargosCuenta = Substitute.For<ICargoCuentaAhorroRepositorio>();
        var asientos = ContabilidadPruebas.Asientos();

        var r = await CargosDeApertura.AplicarAsync(
            Contexto(Substitute.For<ICuentaAhorroRepositorio>(), cargosCuenta, Definiciones(activacion), asientos),
            ProductoConCargos(activacion), cuenta, Usuario, Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("no cubre los cargos de activación", r.Errores[0].Mensaje);
        Assert.Equal(5m, cuenta.Saldo);
        await cargosCuenta.DidNotReceive().AgregarAsync(Arg.Any<CargoCuentaAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apertura_UnCargoQueYaNoExisteEnElCatalogo_Rechaza()
    {
        var activacion = Catalogo(MomentoCargo.ActivacionCuenta, 2m, "Activación");
        var producto = ProductoConCargos(activacion);

        var r = await CargosDeApertura.AplicarAsync(
            Contexto(Substitute.For<ICuentaAhorroRepositorio>(), Substitute.For<ICargoCuentaAhorroRepositorio>(),
                Definiciones(), ContabilidadPruebas.Asientos()),
            producto, Cuenta(50m), Usuario, Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("ya no existe en el catálogo", r.Errores[0].Mensaje);
    }

    // ---- Retiro: la comisión --------------------------------------------------------------------

    private sealed record MundoRetiro(
        CuentaAhorro Cuenta, RetirarAhorroHandler Handler, IAsientoRepositorio Asientos, IUnitOfWork Uow,
        MedioPago Efectivo, TurnoCaja Turno, ICargoCuentaAhorroRepositorio Cargos);

    private static MundoRetiro ArmarRetiro(decimal saldo, params (Cargo Definicion, CargoCuentaAhorro Cargo)[] comisiones) =>
        ArmarRetiroCon(Substitute.For<ICierreContableRepositorio>(), saldo, comisiones);

    private static MundoRetiro ArmarRetiroCon(
        ICierreContableRepositorio cierres, decimal saldo, params (Cargo Definicion, CargoCuentaAhorro Cargo)[] comisiones) =>
        ArmarRetiroDeCuenta(Cuenta(saldo), cierres, comisiones);

    private static MundoRetiro ArmarRetiroDeCuenta(
        CuentaAhorro cuenta, ICierreContableRepositorio cierres, params (Cargo Definicion, CargoCuentaAhorro Cargo)[] comisiones)
    {
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, Usuario);

        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);

        var cargos = Substitute.For<ICargoCuentaAhorroRepositorio>();
        cargos.ListarActivosAsync(cuenta.Id, MomentoCargo.Retiro, Arg.Any<CancellationToken>())
            .Returns(comisiones.Select(c => c.Cargo).ToList());

        var asientos = ContabilidadPruebas.Asientos();
        var uow = Uow();
        var handler = new RetirarAhorroHandler(
            cuentas, medios, turnos, asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), Definiciones(comisiones.Select(c => c.Definicion).ToArray()), cargos,
            cierres, uow, Fecha());

        return new MundoRetiro(cuenta, handler, asientos, uow, efectivo, turno, cargos);
    }

    /// <summary>Último cierre contable de cualquier agencia con la fecha dada (bloquea esa fecha y las anteriores).</summary>
    private static ICierreContableRepositorio CierreHasta(DateOnly fecha)
    {
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => CierreContable.Crear((Guid)call[0]!, fecha, "T"));
        return cierres;
    }

    private static (Cargo, CargoCuentaAhorro) Comision(
        decimal valor, TipoCalculoCargo calculo = TipoCalculoCargo.Fijo, string nombre = "Comisión de retiro",
        string? cuentaIngreso = null)
    {
        var definicion = Catalogo(MomentoCargo.Retiro, valor, nombre, calculo, cuentaIngreso: cuentaIngreso);
        var cargo = CargoCuentaAhorro.Asignar(Guid.CreateVersion7(), definicion, new DateOnly(2026, 10, 1), Hoy);
        return (definicion, cargo);
    }

    private static Task<Resultado<Guid>> Retirar(MundoRetiro m, decimal monto) =>
        m.Handler.Handle(new RetirarAhorro(m.Cuenta.Id, monto, m.Efectivo.Id, Usuario, m.Turno.Id),
            CancellationToken.None);

    [Fact]
    public async Task Retiro_ConComisionFija_CobraRetiroYComisionYAsientaAmbos()
    {
        var (definicion, comision) = Comision(1.50m, cuentaIngreso: CuentaIngreso);
        var m = ArmarRetiro(100m, (definicion, comision));

        var r = await Retirar(m, 40m);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(58.50m, m.Cuenta.Saldo);   // 100 − 40 − 1,50
        Assert.Contains(m.Cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Retiro && x.Monto == 40m);
        Assert.Contains(m.Cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Cargo && x.Monto == 1.50m);
        Assert.Equal(1.50m, comision.MontoPagado);
        Assert.Equal(EstadoCargoCuenta.Activo, comision.Estado);
        Assert.Single(comision.Abonos);

        // El retiro (REAH) y la comisión (NDAH) quedan asentados, cada uno balanceado; la comisión, a su cuenta de ingreso.
        await m.Asientos.Received(2).AgregarAsync(Arg.Is<AsientoContable>(a => a.EstaBalanceado), Arg.Any<CancellationToken>());
        await m.Asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Origen == "AHORRO_CARGO" && a.Partidas.Any(p => p.CuentaCodigo == CuentaIngreso && p.Haber == 1.50m)),
            Arg.Any<CancellationToken>());
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("615", "15.38")]   // 2,5 % de 615 = 15,375 → 15,38 (empate en el último centavo)
    [InlineData("24", "0.60")]
    [InlineData("20", "0.50")]
    public async Task Retiro_ConComisionPorcentual_RedondeaAlCentavo(string retiro, string comisionEsperada)
    {
        var monto = decimal.Parse(retiro, System.Globalization.CultureInfo.InvariantCulture);
        var esperada = decimal.Parse(comisionEsperada, System.Globalization.CultureInfo.InvariantCulture);
        var (definicion, comision) = Comision(2.5m, TipoCalculoCargo.PorcentajeDelMonto);
        var m = ArmarRetiro(1000m, (definicion, comision));

        var r = await Retirar(m, monto);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(1000m - monto - esperada, m.Cuenta.Saldo);
        Assert.Equal(esperada, comision.MontoPagado);
    }

    [Fact]
    public async Task Retiro_LaComisionTambienRespetaElPisoDeLaCuenta()
    {
        // Con un saldo mínimo requerido de 50, la cuenta tiene 50 disponibles aunque su saldo sea 100. Un retiro de 50 con
        // comisión de 1 cabe en el saldo, pero no en lo disponible: se rechaza antes de mover nada.
        var (definicion, comision) = Comision(1m);
        var terminos = TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 50m);
        var m = ArmarRetiroDeCuenta(Cuenta(100m, terminos), Substitute.For<ICierreContableRepositorio>(),
            (definicion, comision));

        var r = await Retirar(m, 50m);

        Assert.False(r.EsExitoso);
        Assert.Contains("no cubre el retiro", r.Errores[0].Mensaje);
        Assert.Equal(100m, m.Cuenta.Saldo);
        Assert.DoesNotContain(m.Cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Retiro);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retiro_QueCabeEnLoDisponibleConLaComision_CobraAmbos()
    {
        var (definicion, comision) = Comision(1m);
        var terminos = TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 50m);
        var m = ArmarRetiroDeCuenta(Cuenta(100m, terminos), Substitute.For<ICierreContableRepositorio>(),
            (definicion, comision));

        var r = await Retirar(m, 49m);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(50m, m.Cuenta.Saldo);
        Assert.Equal(1m, comision.MontoPagado);
    }

    [Fact]
    public async Task Retiro_ConComisionQueRedondeaACero_NoCobraNada()
    {
        // Una comisión porcentual que redondea a cero no se cobra.
        var (definicion, comision) = Comision(2.5m, TipoCalculoCargo.PorcentajeDelMonto);
        var m = ArmarRetiro(100m, (definicion, comision));

        var r = await Retirar(m, 0.01m);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(99.99m, m.Cuenta.Saldo);
        Assert.DoesNotContain(m.Cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Cargo);
        Assert.Equal(0m, comision.MontoPagado);
        Assert.Empty(comision.Abonos);
        await m.Asientos.Received(1).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retiro_SiElSaldoNoCubreRetiroMasComision_RechazaSinMoverNada()
    {
        var (definicion, comision) = Comision(1m);
        var m = ArmarRetiro(40m, (definicion, comision));

        var r = await Retirar(m, 40m);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("no cubre el retiro", r.Errores[0].Mensaje);
        Assert.Equal(40m, m.Cuenta.Saldo);
        Assert.DoesNotContain(m.Cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Retiro);
        Assert.DoesNotContain(m.Cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Cargo);
        await m.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retiro_ConVariasComisiones_CobraCadaUna()
    {
        var (d1, c1) = Comision(1m, nombre: "Comisión A");
        var (d2, c2) = Comision(2m, nombre: "Comisión B");
        var m = ArmarRetiro(100m, (d1, c1), (d2, c2));

        var r = await Retirar(m, 10m);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(87m, m.Cuenta.Saldo);
        Assert.Equal(1m, c1.MontoPagado);
        Assert.Equal(2m, c2.MontoPagado);
        await m.Asientos.Received(3).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retiro_SinComisiones_SeComportaComoAntes()
    {
        var m = ArmarRetiro(100m);

        var r = await Retirar(m, 30m);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(70m, m.Cuenta.Saldo);
        await m.Asientos.Received(1).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retiro_ConElDiaCerradoPorElCierreContable_SeRechazaConOSinComision(bool conComision)
    {
        // Antes el candado alcanzaba solo al asiento de la comisión: el retiro sin comisión se asentaba en la fecha
        // cerrada y el de una cuenta con comisión se rechazaba, según el producto.
        var comisiones = conComision ? new[] { Comision(1m) } : Array.Empty<(Cargo, CargoCuentaAhorro)>();
        var m = ArmarRetiroCon(CierreHasta(Hoy), 100m, comisiones);

        var r = await Retirar(m, 10m);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("bloqueada por el cierre contable", r.Errores[0].Mensaje);
        await m.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retiro_ConElCierreDeAyer_SeAsienta()
    {
        var m = ArmarRetiroCon(CierreHasta(Hoy.AddDays(-1)), 100m);

        var r = await Retirar(m, 10m);

        Assert.True(r.EsExitoso, Mensajes(r));
        await m.Asientos.Received(1).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deposito_ConElDiaCerradoPorElCierreContable_SeRechaza()
    {
        var cuenta = Cuenta(0m);
        var asientos = ContabilidadPruebas.Asientos();

        var r = await DepositoAhorro.AplicarAsync(
            cuenta, 10m, MedioPago.Crear("Transferencia", esEfectivo: false), null, null, null, Usuario,
            Substitute.For<ITurnoCajaRepositorio>(), asientos, ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(), CierreHasta(Hoy), Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", r.Errores[0].Mensaje);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    // ---- Asignar con un valor distinto del catálogo ------------------------------------------------

    private static (AsignarCargoACuentaAhorroHandler Handler, CuentaAhorro Cuenta, Cargo Definicion, IUnitOfWork Uow)
        ArmarAsignacion(bool conPermisoContable)
    {
        var cuenta = Cuenta(50m);
        var definicion = Catalogo(MomentoCargo.Manual, 5m, "Reposición de libreta");
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var cargos = Substitute.For<ICargoCuentaAhorroRepositorio>();
        cargos.ListarActivosAsync(cuenta.Id, Arg.Any<MomentoCargo?>(), Arg.Any<CancellationToken>())
            .Returns(new List<CargoCuentaAhorro>());
        var usuario = Substitute.For<SICAFIN.Application.Common.Autorizacion.IUsuarioActual>();
        usuario.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar).Returns(conPermisoContable);
        var uow = Uow();

        var handler = new AsignarCargoACuentaAhorroHandler(
            cuentas, Definiciones(definicion), cargos, uow, Fecha(), usuario);
        return (handler, cuenta, definicion, uow);
    }

    [Fact]
    public async Task Asignar_ConUnValorDistintoDelCatalogo_ExigeElPermisoContable()
    {
        var (handler, cuenta, definicion, uow) = ArmarAsignacion(conPermisoContable: false);

        var r = await handler.Handle(
            new AsignarCargoACuentaAhorro(cuenta.Id, definicion.Id, Usuario, Valor: 0.01m), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("distinto del catálogo", r.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Asignar_ConUnValorDistintoDelCatalogo_ConElPermisoContable_Asigna()
    {
        var (handler, cuenta, definicion, _) = ArmarAsignacion(conPermisoContable: true);

        var r = await handler.Handle(
            new AsignarCargoACuentaAhorro(cuenta.Id, definicion.Id, Usuario, Valor: 3m), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(5)]   // el mismo valor del catálogo no es un descuento
    public async Task Asignar_ConElValorDelCatalogo_NoExigePermisoContable(int? valor)
    {
        var (handler, cuenta, definicion, _) = ArmarAsignacion(conPermisoContable: false);

        var r = await handler.Handle(
            new AsignarCargoACuentaAhorro(cuenta.Id, definicion.Id, Usuario, Valor: valor), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
    }

    // ---- Cerrar la cuenta con cargos --------------------------------------------------------------

    private static (CerrarCuentaAhorroHandler Handler, CuentaAhorro Cuenta, IUnitOfWork Uow) ArmarCierre(
        decimal saldo, params CargoCuentaAhorro[] vigentes)
    {
        var cuenta = Cuenta(saldo);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var cargos = Substitute.For<ICargoCuentaAhorroRepositorio>();
        cargos.ListarActivosAsync(cuenta.Id, Arg.Any<MomentoCargo?>(), Arg.Any<CancellationToken>())
            .Returns(vigentes.ToList());
        var uow = Uow();
        var handler = new CerrarCuentaAhorroHandler(cuentas, cargos, Substitute.For<IGrupoImpuestoRepositorio>(),
            ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICierreContableRepositorio>(),
            uow, Fecha());
        return (handler, cuenta, uow);
    }

    [Fact]
    public async Task Cerrar_ConUnCargoVencidoSinCobrar_SeRechaza_ParaQueNoSePierdaElIngreso()
    {
        // Una cuenta cerrada ya no entra al cobro de vencidos: el cargo quedaba Activo con pendiente para siempre.
        var vencido = Puntual(Cuenta(0m), Catalogo(MomentoCargo.FechaEspecifica, 3m, "Seguro"), new DateOnly(2026, 11, 1));
        var (handler, cuenta, uow) = ArmarCierre(0m, vencido);

        var r = await handler.Handle(new CerrarCuentaAhorro(cuenta.Id, Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("Seguro", r.Errores[0].Mensaje);
        Assert.Contains("Cóbrelos o exonérelos", r.Errores[0].Mensaje);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
        Assert.Equal(3m, vencido.MontoPendiente);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cerrar_ConElCargoDeCierreSinCobrar_SeRechaza()
    {
        var cierre = Puntual(Cuenta(0m), Catalogo(MomentoCargo.CierreCuenta, 2m, "Cierre"), new DateOnly(2027, 1, 1));
        var (handler, cuenta, _) = ArmarCierre(0m, cierre);

        var r = await handler.Handle(new CerrarCuentaAhorro(cuenta.Id, Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("Cierre", r.Errores[0].Mensaje);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
    }

    [Fact]
    public async Task Cerrar_DaDeBajaLosCargosVigentesQueNoVencieron()
    {
        var porEvento = CargoCuentaAhorro.Asignar(
            Guid.CreateVersion7(), Catalogo(MomentoCargo.Retiro, 1m, "Comisión de retiro"),
            new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 1));
        var futuro = Puntual(Cuenta(0m), Catalogo(MomentoCargo.FechaEspecifica, 3m, "Seguro"), new DateOnly(2027, 1, 15));
        var (handler, cuenta, uow) = ArmarCierre(0m, porEvento, futuro);

        var r = await handler.Handle(new CerrarCuentaAhorro(cuenta.Id, Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
        Assert.All(new[] { porEvento, futuro }, c =>
        {
            Assert.Equal(EstadoCargoCuenta.Inactivo, c.Estado);
            Assert.Equal(Hoy, c.FechaInactivacion);
            Assert.Equal(0m, c.MontoPendiente);
        });
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cerrar_ConSaldo_SigueRechazandoPorElSaldo_SinDarDeBajaNada()
    {
        var futuro = Puntual(Cuenta(0m), Catalogo(MomentoCargo.FechaEspecifica, 3m, "Seguro"), new DateOnly(2027, 1, 15));
        var (handler, cuenta, _) = ArmarCierre(10m, futuro);

        var r = await handler.Handle(new CerrarCuentaAhorro(cuenta.Id, Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("tiene saldo", r.Errores[0].Mensaje);
        Assert.Equal(EstadoCargoCuenta.Activo, futuro.Estado);
        Assert.Equal(3m, futuro.MontoPendiente);
    }

    // ---- Catálogo --------------------------------------------------------------------------------

    [Fact]
    public async Task Apertura_NoVuelveAConsultarElCatalogoParaCobrarLaActivacion()
    {
        var activacion = Catalogo(MomentoCargo.ActivacionCuenta, 2m, "Activación");
        var catalogo = Definiciones(activacion);

        var r = await CargosDeApertura.AplicarAsync(
            Contexto(Substitute.For<ICuentaAhorroRepositorio>(), Substitute.For<ICargoCuentaAhorroRepositorio>(),
                catalogo, ContabilidadPruebas.Asientos()),
            ProductoConCargos(activacion), Cuenta(50m), Usuario, Hoy, CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        await catalogo.Received(1).ObtenerPorIdAsync(activacion.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CrearCargo_ConUnaReglaDelDominioQueFalla_DevuelveReglaDeNegocio()
    {
        // Mismo código que ActualizarCargo y los cargos de cuenta y de producto para la misma clase de regla.
        var cargos = Substitute.For<ICargoRepositorio>();
        cargos.ObtenerPorNombreAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Cargo?)null);
        var handler = new SICAFIN.Application.Catalogos.Handlers.CrearCargoHandler(
            cargos, Substitute.For<ICuentaContableRepositorio>(), Uow());

        // Un cargo anual sin mes ni día: lo rechaza el dominio, no el validador.
        var r = await handler.Handle(
            new SICAFIN.Application.Catalogos.Comandos.CrearCargo("Anual", 5m, "Ahorro", "Anual", Usuario),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("mes", r.Errores[0].Mensaje);
    }

    // ---- Cobro de cargos vencidos -----------------------------------------------------------------

    private sealed record MundoVencidos(
        PagarCargosVencidosAhorroHandler Handler, IAsientoRepositorio Asientos, IUnitOfWork Uow);

    private static MundoVencidos ArmarVencidos(
        IReadOnlyList<CargoCuentaAhorro> vencidos, IEnumerable<CuentaAhorro> cuentasDelLote, IEnumerable<Cargo> definiciones,
        IMapeoRolProductoRepositorio? roles = null, DateOnly? hoy = null, ICuentaContableRepositorio? plan = null,
        ICierreContableRepositorio? cierres = null)
    {
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        foreach (var cuenta in cuentasDelLote)
            cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);

        var cargos = Substitute.For<ICargoCuentaAhorroRepositorio>();
        cargos.ListarVencidosAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(vencidos);

        var asientos = ContabilidadPruebas.Asientos();
        var uow = Uow();
        var handler = new PagarCargosVencidosAhorroHandler(
            cargos, cuentas, Definiciones(definiciones.ToArray()), asientos, plan ?? ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(), roles ?? ContabilidadPruebas.RolesDeAhorroCompletos(),
            cierres ?? Substitute.For<ICierreContableRepositorio>(), uow, Fecha(hoy));

        return new MundoVencidos(handler, asientos, uow);
    }

    private static CargoCuentaAhorro Puntual(CuentaAhorro cuenta, Cargo definicion, DateOnly vence) =>
        CargoCuentaAhorro.Asignar(cuenta.Id, definicion, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 1), vence);

    [Fact]
    public async Task Vencidos_NoCobranPorDebajoDelPisoDeLaCuenta()
    {
        // Con un saldo mínimo requerido de 50, la cuenta tiene 10 disponibles aunque su saldo sea 60: un cargo de 12 vencido
        // no cabe en lo disponible. Se omite sin tocar la cuenta, como cualquier cargo sin fondos.
        var cuenta = Cuenta(60m, TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 50m));
        var seguro = Catalogo(MomentoCargo.FechaEspecifica, 12m, "Seguro", cuentaIngreso: CuentaIngreso);
        var cargo = Puntual(cuenta, seguro, new DateOnly(2026, 11, 1));
        var m = ArmarVencidos([cargo], [cuenta], [seguro]);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(0, 1, 0m), r.Valor);
        Assert.Equal(60m, cuenta.Saldo);
        Assert.Equal(EstadoCargoCuenta.Activo, cargo.Estado);
        await m.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Vencidos_CobraElPendienteYLoAsienta()
    {
        var cuenta = Cuenta(50m);
        var definicion = Catalogo(MomentoCargo.FechaEspecifica, 12m, "Seguro", cuentaIngreso: CuentaIngreso);
        var cargo = Puntual(cuenta, definicion, new DateOnly(2026, 11, 1));
        var m = ArmarVencidos([cargo], [cuenta], [definicion]);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(1, 0, 12m), r.Valor);
        Assert.Equal(38m, cuenta.Saldo);
        Assert.Equal(EstadoCargoCuenta.Pagado, cargo.Estado);
        await m.Asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.EstaBalanceado && a.Partidas.Any(p => p.CuentaCodigo == CuentaIngreso && p.Haber == 12m)),
            Arg.Any<CancellationToken>());
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Vencidos_SinSaldo_SeOmiteYNoFrenaAlRestoDelLote()
    {
        var pobre = Cuenta(5m);
        var holgada = Cuenta(100m);
        var seguro = Catalogo(MomentoCargo.FechaEspecifica, 12m, "Seguro");
        var otro = Catalogo(MomentoCargo.FechaEspecifica, 10m, "Otro");
        var sinFondos = Puntual(pobre, seguro, new DateOnly(2026, 11, 1));
        var conFondos = Puntual(holgada, otro, new DateOnly(2026, 11, 2));
        var m = ArmarVencidos([sinFondos, conFondos], [pobre, holgada], [seguro, otro]);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(1, 1, 10m), r.Valor);

        // El que no tenía fondos queda intacto y vencido para la próxima corrida.
        Assert.Equal(5m, pobre.Saldo);
        Assert.Equal(12m, sinFondos.MontoPendiente);
        Assert.True(sinFondos.EstaVencido(Hoy));
        Assert.Equal(90m, holgada.Saldo);
    }

    [Fact]
    public async Task Vencidos_UnRecurrenteAtrasado_SePoneAlDiaPeriodoPorPeriodo()
    {
        // Cobro de vencidos: mientras el cargo siga vencido se cobra el pendiente. Hoy es el 20 de noviembre y el cargo
        // mensual del 15 venía debiéndose desde septiembre: se cobran septiembre, octubre y noviembre.
        var cuenta = Cuenta(100m);
        var definicion = Catalogo(MomentoCargo.Mensual, 3m, "Mantenimiento", mes: 1, dia: 15, intervalo: 1);
        var cargo = CargoCuentaAhorro.Asignar(
            cuenta.Id, definicion, new DateOnly(2026, 8, 1), hoy: new DateOnly(2026, 9, 1));
        Assert.Equal(new DateOnly(2026, 9, 15), cargo.FechaVencimiento);
        var m = ArmarVencidos([cargo], [cuenta], [definicion]);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(3, 0, 9m), r.Valor);
        Assert.Equal(91m, cuenta.Saldo);
        Assert.Equal(new DateOnly(2026, 12, 15), cargo.FechaVencimiento);
        Assert.Equal(EstadoCargoCuenta.Activo, cargo.Estado);
        Assert.Equal(9m, cargo.MontoPagado);
        await m.Asientos.Received(3).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Vencidos_ElSaldoAlcanzaParaAlgunosPeriodos_CobraLosQuePuedeYDejaElResto()
    {
        var cuenta = Cuenta(7m);   // alcanza para 2 de 3 períodos de 3,00
        var definicion = Catalogo(MomentoCargo.Mensual, 3m, "Mantenimiento", mes: 1, dia: 15, intervalo: 1);
        var cargo = CargoCuentaAhorro.Asignar(
            cuenta.Id, definicion, new DateOnly(2026, 8, 1), hoy: new DateOnly(2026, 9, 1));
        var m = ArmarVencidos([cargo], [cuenta], [definicion]);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(2, 1, 6m), r.Valor);
        Assert.Equal(1m, cuenta.Saldo);
        Assert.Equal(new DateOnly(2026, 11, 15), cargo.FechaVencimiento);   // el de noviembre sigue vencido
        Assert.True(cargo.EstaVencido(Hoy));
    }

    [Fact]
    public async Task Vencidos_UnaCuentaCerrada_NoSeCobra()
    {
        var cuenta = Cuenta(0m);
        var definicion = Catalogo(MomentoCargo.FechaEspecifica, 5m, "Seguro");
        var cargo = Puntual(cuenta, definicion, new DateOnly(2026, 11, 1));
        cuenta.Cerrar(cuenta.FechaApertura, Usuario);
        var m = ArmarVencidos([cargo], [cuenta], [definicion]);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(0, 0, 0m), r.Valor);
        Assert.Equal(5m, cargo.MontoPendiente);
    }

    [Fact]
    public async Task Vencidos_SinMapeoContable_SeOmiteSinMoverNada()
    {
        // Contabilización estricta: sin mapeo no hay asiento, y sin asiento no hay cobro. El cargo queda vencido,
        // intacto, y se cuenta como rechazado; ya no tumba al lote ni al cierre diario.
        var cuenta = Cuenta(50m);
        var definicion = Catalogo(MomentoCargo.FechaEspecifica, 12m, "Seguro");
        var cargo = Puntual(cuenta, definicion, new DateOnly(2026, 11, 1));
        var sinRoles = ContabilidadPruebas.MapeosRol();
        var m = ArmarVencidos([cargo], [cuenta], [definicion], sinRoles);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(0, 0, 0m, Rechazados: 1), r.Valor);
        Assert.Equal(50m, cuenta.Saldo);
        Assert.Equal(12m, cargo.MontoPendiente);
        Assert.True(cargo.EstaVencido(Hoy));
        Assert.DoesNotContain(cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Cargo);
        await m.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Vencidos_UnAsientoQueSeRechazaria_NoFrenaAlRestoDelLote()
    {
        // Una cuenta de ingreso inactiva rechazaría el asiento de ese cargo: antes abortaba todo el lote (y con él el
        // interés mensual del cierre diario). Ahora se omite ese cargo y se cobran los demás.
        const string CuentaInactiva = "5.4.90.05.99";
        var conCuentaMala = Cuenta(50m);
        var normal = Cuenta(50m);
        var seguro = Catalogo(MomentoCargo.FechaEspecifica, 12m, "Seguro", cuentaIngreso: CuentaInactiva);
        var otro = Catalogo(MomentoCargo.FechaEspecifica, 10m, "Otro");
        var rechazado = Puntual(conCuentaMala, seguro, new DateOnly(2026, 11, 1));
        var cobrado = Puntual(normal, otro, new DateOnly(2026, 11, 2));

        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var cuenta = CuentaContable.Crear((string)call[0]!, "Cuenta", posteable: true);
            if ((string)call[0]! == CuentaInactiva)
                cuenta.Desactivar();
            return cuenta;
        });
        var m = ArmarVencidos([rechazado, cobrado], [conCuentaMala, normal], [seguro, otro], plan: plan);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(1, 0, 10m, Rechazados: 1), r.Valor);

        // El omitido no se movió: sin movimiento, sin pendiente cobrado y sigue vencido para la próxima corrida.
        Assert.Equal(50m, conCuentaMala.Saldo);
        Assert.Equal(12m, rechazado.MontoPendiente);
        Assert.True(rechazado.EstaVencido(Hoy));
        Assert.DoesNotContain(conCuentaMala.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Cargo);

        Assert.Equal(40m, normal.Saldo);
        Assert.Equal(EstadoCargoCuenta.Pagado, cobrado.Estado);
        await m.Asientos.Received(1).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Vencidos_ConElDiaCerradoPorElCierreContable_SeOmitenSinMoverNada()
    {
        var cuenta = Cuenta(50m);
        var definicion = Catalogo(MomentoCargo.FechaEspecifica, 12m, "Seguro");
        var cargo = Puntual(cuenta, definicion, new DateOnly(2026, 11, 1));
        var m = ArmarVencidos([cargo], [cuenta], [definicion], cierres: CierreHasta(Hoy));

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenCargosVencidos(0, 0, 0m, Rechazados: 1), r.Valor);
        Assert.Equal(50m, cuenta.Saldo);
        Assert.Equal(12m, cargo.MontoPendiente);
    }

    [Fact]
    public async Task Vencidos_SinVencidos_NoHaceNada()
    {
        var m = ArmarVencidos([], [], []);

        var r = await m.Handler.Handle(new PagarCargosVencidosAhorro(Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(new ResumenCargosVencidos(0, 0, 0m), r.Valor);
    }
}
