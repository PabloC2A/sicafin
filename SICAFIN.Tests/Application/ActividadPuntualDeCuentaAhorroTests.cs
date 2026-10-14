using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Ahorros.Validadores;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Inactiva, dormida y abandono cuenta por cuenta, fuera del lote nocturno: las dos marcas solo cambian el estado y el
/// abandono liquida el interés, pasa el saldo al pasivo por cuentas inactivas, cierra y da de baja los cargos.
/// </summary>
public sealed class ActividadPuntualDeCuentaAhorroTests
{
    private static readonly DateOnly Hoy = new(2026, 10, 14);
    private const string Usuario = "GERENTE1";
    private static int _numero = 700;

    private sealed class Mundo
    {
        public CuentaAhorro Cuenta { get; }
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public ICuentaAhorroRepositorio Cuentas { get; } = Substitute.For<ICuentaAhorroRepositorio>();
        public ICargoCuentaAhorroRepositorio Cargos { get; } = Substitute.For<ICargoCuentaAhorroRepositorio>();
        public IAsientoRepositorio Asientos { get; } = ContabilidadPruebas.Asientos();
        public DeclararAbandonoCuentaAhorroHandler Abandono { get; }

        public Mundo(decimal saldo = 1000m, bool dormida = false)
        {
            Cuenta = Abrir(saldo);
            if (dormida)
            {
                Cuenta.MarcarInactiva();
                Cuenta.MarcarDormida();
            }

            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
            Cuentas.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(call => call.Arg<Guid>() == Cuenta.Id ? Cuenta : null);
            Cargos.ListarActivosAsync(Arg.Any<Guid>(), Arg.Any<MomentoCargo?>(), Arg.Any<CancellationToken>())
                .Returns(new List<CargoCuentaAhorro>());

            var fecha = Substitute.For<IFechaOperativa>();
            fecha.Hoy.Returns(Hoy);
            Abandono = new DeclararAbandonoCuentaAhorroHandler(
                Cuentas, Cargos, Substitute.For<IGrupoImpuestoRepositorio>(), Asientos,
                ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
                ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICierreContableRepositorio>(),
                Uow, fecha);
        }

        public List<AsientoContable> AsientosGuardados() =>
            Asientos.ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
                .Select(c => (AsientoContable)c.GetArguments()[0]!)
                .ToList();

        private static CuentaAhorro Abrir(decimal saldo)
        {
            var cuenta = CuentaAhorro.Abrir($"AHO-01-{Interlocked.Increment(ref _numero):000000}",
                Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 2m, Hoy);
            if (saldo > 0)
                cuenta.Depositar(saldo, Hoy, Usuario);
            return cuenta;
        }
    }

    private static string Mensajes<T>(Resultado<T> r) => string.Join(" | ", r.Errores.Select(e => e.Mensaje));

    private static MarcarCuentaAhorroInactivaHandler Inactiva(Mundo m) =>
        new(m.Cuentas, m.Uow);

    private static MarcarCuentaAhorroDormidaHandler Dormida(Mundo m) =>
        new(m.Cuentas, m.Uow);

    [Fact]
    public async Task Inactiva_CuentaNormal_PasaAInactivaYGuarda()
    {
        var m = new Mundo();

        var r = await Inactiva(m).Handle(new MarcarCuentaAhorroInactiva(m.Cuenta.Id, Usuario),
            CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(ActividadDeCuenta.Inactiva, m.Cuenta.Actividad);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Inactiva_CuentaInexistente_EsNoEncontradoYSinGuardar()
    {
        var m = new Mundo();

        var r = await Inactiva(m).Handle(new MarcarCuentaAhorroInactiva(Guid.CreateVersion7(), Usuario),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Inactiva_CuentaDormida_RechazaSinGuardar()
    {
        var m = new Mundo(dormida: true);

        var r = await Inactiva(m).Handle(new MarcarCuentaAhorroInactiva(m.Cuenta.Id, Usuario),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Dormida_DesdeInactiva_PasaADormidaYGuarda()
    {
        var m = new Mundo();
        m.Cuenta.MarcarInactiva();

        var r = await Dormida(m).Handle(new MarcarCuentaAhorroDormida(m.Cuenta.Id, Usuario),
            CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(ActividadDeCuenta.Dormida, m.Cuenta.Actividad);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Dormida_DesdeNormal_RechazaSinGuardar()
    {
        var m = new Mundo();

        var r = await Dormida(m).Handle(new MarcarCuentaAhorroDormida(m.Cuenta.Id, Usuario),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Abandono_DormidaConSaldo_CierraConMovimientoYAsiento()
    {
        var m = new Mundo(dormida: true);

        var r = await m.Abandono.Handle(new DeclararAbandonoCuentaAhorro(m.Cuenta.Id, Usuario),
            CancellationToken.None);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(EstadoCuentaAhorro.Cerrada, m.Cuenta.Estado);
        Assert.Equal(ActividadDeCuenta.Abandonada, m.Cuenta.Actividad);
        Assert.Equal(0m, m.Cuenta.Saldo);
        Assert.Contains(m.Cuenta.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Abandono);
        Assert.Contains(m.AsientosGuardados(), a => a.Origen == "AHORRO_ABANDONO");
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Abandono_ConFondosRetenidos_RechazaSinGuardar()
    {
        var m = new Mundo(dormida: true);
        m.Cuenta.RetenerFondos(100m, "Orden judicial", false, Hoy, Usuario);

        var r = await m.Abandono.Handle(new DeclararAbandonoCuentaAhorro(m.Cuenta.Id, Usuario),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal(EstadoCuentaAhorro.Activa, m.Cuenta.Estado);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Abandono_CuentaInexistente_EsNoEncontradoYSinGuardar()
    {
        var m = new Mundo();

        var r = await m.Abandono.Handle(new DeclararAbandonoCuentaAhorro(Guid.CreateVersion7(), Usuario),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validadores_CuentaOVacio_FallaConElCampo()
    {
        var vacio = Guid.Empty;
        Assert.False(new MarcarCuentaAhorroInactivaValidator()
            .Validate(new MarcarCuentaAhorroInactiva(vacio, Usuario)).IsValid);
        Assert.False(new MarcarCuentaAhorroInactivaValidator()
            .Validate(new MarcarCuentaAhorroInactiva(m_Cuenta(), "")).IsValid);
        Assert.False(new MarcarCuentaAhorroDormidaValidator()
            .Validate(new MarcarCuentaAhorroDormida(vacio, Usuario)).IsValid);
        Assert.False(new MarcarCuentaAhorroDormidaValidator()
            .Validate(new MarcarCuentaAhorroDormida(m_Cuenta(), "")).IsValid);
        Assert.False(new DeclararAbandonoCuentaAhorroValidator()
            .Validate(new DeclararAbandonoCuentaAhorro(vacio, Usuario)).IsValid);
        Assert.False(new DeclararAbandonoCuentaAhorroValidator()
            .Validate(new DeclararAbandonoCuentaAhorro(m_Cuenta(), "")).IsValid);

        Assert.True(new MarcarCuentaAhorroInactivaValidator()
            .Validate(new MarcarCuentaAhorroInactiva(m_Cuenta(), Usuario)).IsValid);
        Assert.True(new MarcarCuentaAhorroDormidaValidator()
            .Validate(new MarcarCuentaAhorroDormida(m_Cuenta(), Usuario)).IsValid);
        Assert.True(new DeclararAbandonoCuentaAhorroValidator()
            .Validate(new DeclararAbandonoCuentaAhorro(m_Cuenta(), Usuario)).IsValid);

        static Guid m_Cuenta() => Guid.CreateVersion7();
    }
}
