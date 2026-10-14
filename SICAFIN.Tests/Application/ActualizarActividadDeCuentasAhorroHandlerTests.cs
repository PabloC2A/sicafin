using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Proceso nocturno de inactividad: cuándo una cuenta pasa a inactiva, dormida y abandonada según los días de su producto,
/// a qué cuentas no toca, el cobro de los cargos «sin actividad» y el asiento del abandono. Idempotente el mismo día.
/// </summary>
public sealed class ActualizarActividadDeCuentasAhorroHandlerTests
{
    private static readonly DateOnly Apertura = new(2026, 1, 10);
    private const string Usuario = "SISTEMA";
    private static int _numero = 1100;

    private sealed class Mundo
    {
        public ProductoAhorro Producto { get; }
        public List<CuentaAhorro> Cuentas { get; } = [];
        public IAsientoRepositorio Asientos { get; } = ContabilidadPruebas.Asientos();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public ICuentaAhorroRepositorio Repo { get; } = Substitute.For<ICuentaAhorroRepositorio>();
        public ICargoCuentaAhorroRepositorio Cargos { get; } = Substitute.For<ICargoCuentaAhorroRepositorio>();
        public ICargoRepositorio Catalogo { get; } = Substitute.For<ICargoRepositorio>();
        private readonly IFechaOperativa _fecha = Substitute.For<IFechaOperativa>();
        private readonly IProductoAhorroRepositorio _productos = Substitute.For<IProductoAhorroRepositorio>();
        private readonly IMapeoRolProductoRepositorio _roles;

        public Mundo(bool conSeguimiento = true, IMapeoRolProductoRepositorio? roles = null)
        {
            Producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
                inactividad: conSeguimiento ? InactividadAhorro.Crear(true, 30, 60, 90) : null);
            _productos.ObtenerPorIdAsync(Producto.Id, Arg.Any<CancellationToken>()).Returns(Producto);
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
            Repo.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns(_ => Cuentas.Where(c => c.EstaActiva).ToList());
            Cargos.ListarActivosAsync(Arg.Any<Guid>(), Arg.Any<MomentoCargo?>(), Arg.Any<CancellationToken>())
                .Returns(new List<CargoCuentaAhorro>());
            _roles = roles ?? ContabilidadPruebas.RolesDeAhorroCompletos();
        }

        public CuentaAhorro NuevaCuenta(decimal saldo = 500m, int? plazoDias = null)
        {
            var cuenta = CuentaAhorro.Abrir($"AHO-01-{Interlocked.Increment(ref _numero):000000}", Guid.CreateVersion7(),
                Producto.Id, Guid.CreateVersion7(), 12m, Apertura, plazoDias: plazoDias);
            if (saldo > 0)
                cuenta.Depositar(saldo, Apertura, "CAJERO1");
            Cuentas.Add(cuenta);
            return cuenta;
        }

        public Task<Resultado<ResumenActividadDeCuentas>> Correr(int diasDespues)
        {
            _fecha.Hoy.Returns(Apertura.AddDays(diasDespues));
            var handler = new ActualizarActividadDeCuentasAhorroHandler(
                Repo, _productos, Cargos, Catalogo, Substitute.For<IGrupoImpuestoRepositorio>(), Asientos,
                ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), _roles,
                Substitute.For<ICierreContableRepositorio>(), Uow, _fecha);
            return handler.Handle(new ActualizarActividadDeCuentasAhorro(Usuario), CancellationToken.None);
        }

        public List<AsientoContable> AsientosGuardados() =>
            Asientos.ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
                .Select(c => (AsientoContable)c.GetArguments()[0]!)
                .ToList();
    }

    private static string Mensajes<T>(Resultado<T> r) => string.Join(" | ", r.Errores.Select(e => e.Mensaje));

    [Theory]
    [InlineData(29, ActividadDeCuenta.Normal)]
    [InlineData(30, ActividadDeCuenta.Inactiva)]
    [InlineData(59, ActividadDeCuenta.Inactiva)]
    [InlineData(60, ActividadDeCuenta.Dormida)]
    [InlineData(89, ActividadDeCuenta.Dormida)]
    public async Task LaCuentaPasaDeEstadoAlCumplirLosDiasDelProducto(int dias, ActividadDeCuenta esperada)
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta();

        var r = await m.Correr(dias);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(esperada, cuenta.Actividad);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
    }

    [Fact]
    public async Task UnaCuentaMuyAtrasada_PasaPorLosTresPasosEnLaMismaCorrida_YEntregaElSaldo()
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta(saldo: 400m);

        var r = await m.Correr(diasDespues: 120);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenActividadDeCuentas(1, 1, 1, 0, 0, 0), r.Valor);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
        Assert.Equal(ActividadDeCuenta.Abandonada, cuenta.Actividad);
        Assert.Equal(0m, cuenta.Saldo);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ElAbandono_AbonaElInteresYAsientaElSaldoContraElPasivoPorCuentasInactivas()
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta(saldo: 400m);

        var r = await m.Correr(diasDespues: 100);

        Assert.True(r.EsExitoso, Mensajes(r));
        var abandono = cuenta.Movimientos.Single(x => x.Tipo == TipoMovimientoAhorro.Abandono);
        var interes = cuenta.Movimientos.Single(x => x.Tipo == TipoMovimientoAhorro.Interes);
        Assert.Equal(400m + interes.Monto, abandono.Monto);

        var asiento = m.AsientosGuardados().Single(a => a.Origen == "AHORRO_ABANDONO");
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == abandono.Monto);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "2.5.90.90.30" && p.Haber == abandono.Monto);
        Assert.Equal(asiento.TotalDebe, asiento.TotalHaber);
    }

    [Fact]
    public async Task VolverACorrerElMismoDia_NoCambiaNada()
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta();
        await m.Correr(diasDespues: 45);

        var r = await m.Correr(diasDespues: 45);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(new ResumenActividadDeCuentas(0, 0, 0, 0, 0, 0), r.Valor);
        Assert.Equal(ActividadDeCuenta.Inactiva, cuenta.Actividad);
    }

    [Fact]
    public async Task UnProductoSinSeguimiento_NoTocaSusCuentas()
    {
        var m = new Mundo(conSeguimiento: false);
        var cuenta = m.NuevaCuenta();

        var r = await m.Correr(diasDespues: 500);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(ActividadDeCuenta.Normal, cuenta.Actividad);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
    }

    [Fact]
    public async Task NoTocaCuentasBloqueadas_NiDepositosAPlazo()
    {
        var m = new Mundo();
        var bloqueada = m.NuevaCuenta();
        bloqueada.Bloquear(AlcanceDeBloqueo.Creditos, "Orden", "GERENTE1");
        var plazo = m.NuevaCuenta(plazoDias: 30);

        var r = await m.Correr(diasDespues: 500);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(ActividadDeCuenta.Normal, bloqueada.Actividad);
        Assert.Equal(ActividadDeCuenta.Normal, plazo.Actividad);
    }

    [Fact]
    public async Task UnaCuentaDormidaConFondosRetenidos_NoSeAbandona_YSeInforma()
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta();
        cuenta.RetenerFondos(100m, "Garantía", gravamen: false, Apertura, "GERENTE1");

        var r = await m.Correr(diasDespues: 200);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(1, r.Valor.AbandonosOmitidos);
        Assert.Equal(0, r.Valor.Abandonadas);
        Assert.Equal(ActividadDeCuenta.Dormida, cuenta.Actividad);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
    }

    [Fact]
    public async Task ElMovimientoDelSocio_ReiniciaLaCuenta()
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta();
        await m.Correr(diasDespues: 45);
        Assert.Equal(ActividadDeCuenta.Inactiva, cuenta.Actividad);

        cuenta.Depositar(10m, Apertura.AddDays(50), "CAJERO1");
        var r = await m.Correr(diasDespues: 60);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(ActividadDeCuenta.Normal, cuenta.Actividad);
    }

    [Fact]
    public async Task ElCargoSinActividad_SeCobraAlPasarAInactiva_SobreElSaldo()
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta(saldo: 200m);
        var definicion = Cargo.Crear("Sin actividad", 1m, AplicaCargoA.Ahorro, MomentoCargo.SinActividad,
            tipoCalculo: TipoCalculoCargo.PorcentajeDelMonto, cuentaIngresoCodigo: "5.4.90.05.05");
        var cargo = CargoCuentaAhorro.Asignar(cuenta.Id, definicion, Apertura, Apertura);
        m.Cargos.ListarActivosAsync(cuenta.Id, MomentoCargo.SinActividad, Arg.Any<CancellationToken>())
            .Returns(new List<CargoCuentaAhorro> { cargo });
        m.Catalogo.ObtenerPorIdAsync(definicion.Id, Arg.Any<CancellationToken>()).Returns(definicion);

        var r = await m.Correr(diasDespues: 35);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(1, r.Valor.CargosCobrados);
        Assert.Equal(198m, cuenta.Saldo); // 1 % de 200
    }

    [Fact]
    public async Task ElCargoSinActividad_SinSaldoSuficiente_SeOmiteYNoFrenaAlLote()
    {
        var m = new Mundo();
        var cuenta = m.NuevaCuenta(saldo: 5m);
        var definicion = Cargo.Crear("Sin actividad", 10m, AplicaCargoA.Ahorro, MomentoCargo.SinActividad,
            cuentaIngresoCodigo: "5.4.90.05.05");
        var cargo = CargoCuentaAhorro.Asignar(cuenta.Id, definicion, Apertura, Apertura);
        m.Cargos.ListarActivosAsync(cuenta.Id, MomentoCargo.SinActividad, Arg.Any<CancellationToken>())
            .Returns(new List<CargoCuentaAhorro> { cargo });
        m.Catalogo.ObtenerPorIdAsync(definicion.Id, Arg.Any<CancellationToken>()).Returns(definicion);

        var r = await m.Correr(diasDespues: 35);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(1, r.Valor.CargosOmitidos);
        Assert.Equal(5m, cuenta.Saldo);
        Assert.Equal(ActividadDeCuenta.Inactiva, cuenta.Actividad);
    }

    [Fact]
    public async Task SinElRolDelPasivoPorCuentasInactivas_ElAbandonoDetieneElLoteSinGuardar()
    {
        var m = new Mundo(roles: ContabilidadPruebas.RolesDeAhorroSin(RolContableAhorro.PasivoPorEscheat));
        m.NuevaCuenta();

        var r = await m.Correr(diasDespues: 200);

        Assert.False(r.EsExitoso);
        Assert.Contains(RolContableAhorro.PasivoPorEscheat.Nombre(), Mensajes(r));
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
