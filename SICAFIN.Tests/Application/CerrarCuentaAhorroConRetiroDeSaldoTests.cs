using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Ahorros.Validadores;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Cerrar la cuenta entregando el saldo: abona el interés causado, retira todo por ventanilla (con su caja y su asiento,
/// sin comisión ni saldo mínimo) y cierra en la misma operación. Sin la opción, la cuenta debe estar en cero.
/// </summary>
public sealed class CerrarCuentaAhorroConRetiroDeSaldoTests
{
    private static readonly DateOnly Apertura = new(2026, 1, 10);
    private static readonly DateOnly Hoy = new(2026, 2, 10);
    private const string Usuario = "CAJERO1";
    private static int _numero = 1200;

    private sealed class Mundo
    {
        public CuentaAhorro Cuenta { get; }
        public TurnoCaja Turno { get; }
        public MedioPago Efectivo { get; }
        public IAsientoRepositorio Asientos { get; } = ContabilidadPruebas.Asientos();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public CerrarCuentaAhorroHandler Handler { get; }

        public Mundo(decimal saldo = 500m, TerminosAhorro? terminos = null, bool conMedios = true)
        {
            Cuenta = CuentaAhorro.Abrir($"AHO-01-{Interlocked.Increment(ref _numero):000000}", Guid.CreateVersion7(),
                Guid.CreateVersion7(), Guid.CreateVersion7(), 12m, Apertura, terminos: terminos);
            if (saldo > 0)
                Cuenta.Depositar(saldo, Apertura, Usuario);
            Efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
            Turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, Usuario);

            var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
            cuentas.ObtenerPorIdAsync(Cuenta.Id, Arg.Any<CancellationToken>()).Returns(Cuenta);
            var cargos = Substitute.For<ICargoCuentaAhorroRepositorio>();
            cargos.ListarActivosAsync(Arg.Any<Guid>(), Arg.Any<MomentoCargo?>(), Arg.Any<CancellationToken>())
                .Returns(new List<CargoCuentaAhorro>());
            var medios = Substitute.For<IMedioPagoRepositorio>();
            medios.ObtenerPorIdAsync(Efectivo.Id, Arg.Any<CancellationToken>()).Returns(Efectivo);
            var turnos = Substitute.For<ITurnoCajaRepositorio>();
            turnos.ObtenerPorIdAsync(Turno.Id, Arg.Any<CancellationToken>()).Returns(Turno);
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
            var fecha = Substitute.For<IFechaOperativa>();
            fecha.Hoy.Returns(Hoy);

            Handler = new CerrarCuentaAhorroHandler(cuentas, cargos, Substitute.For<IGrupoImpuestoRepositorio>(),
                Asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
                ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICierreContableRepositorio>(), Uow, fecha,
                conMedios ? medios : null, conMedios ? turnos : null);
        }

        public Task<Resultado<Guid>> Cerrar(bool retirarSaldo, Guid? medio = null, Guid? turno = null) =>
            Handler.Handle(new CerrarCuentaAhorro(Cuenta.Id, Usuario, retirarSaldo, medio, turno), CancellationToken.None);
    }

    private static string Mensajes<T>(Resultado<T> r) => string.Join(" | ", r.Errores.Select(e => e.Mensaje));

    [Fact]
    public async Task ConRetirarSaldo_EntregaElSaldoConElInteres_ElEfectivoSaleDeLaCaja_YCierra()
    {
        var m = new Mundo(saldo: 500m);
        var cajaAntes = m.Turno.SaldoSistema;

        var r = await m.Cerrar(retirarSaldo: true, m.Efectivo.Id, m.Turno.Id);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(EstadoCuentaAhorro.Cerrada, m.Cuenta.Estado);
        Assert.Equal(0m, m.Cuenta.Saldo);
        var interes = m.Cuenta.Movimientos.Single(x => x.Tipo == TipoMovimientoAhorro.Interes).Monto;
        var retiro = m.Cuenta.Movimientos.Single(x => x.Tipo == TipoMovimientoAhorro.Retiro);
        Assert.Equal(500m + interes, retiro.Monto);
        Assert.Equal(cajaAntes - retiro.Monto, m.Turno.SaldoSistema);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ElRetiroDelSaldo_DejaSuAsientoContraLosFondos()
    {
        var m = new Mundo(saldo: 500m);

        await m.Cerrar(retirarSaldo: true, m.Efectivo.Id, m.Turno.Id);

        var asientos = m.Asientos.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
            .Select(c => (AsientoContable)c.GetArguments()[0]!)
            .ToList();
        var retiro = asientos.Single(a => a.Origen == "AHORRO_RETIRO");
        Assert.Contains(retiro.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe > 0);
        Assert.Contains(retiro.Partidas, p => p.CuentaCodigo == "1.1.01.05.05" && p.Haber > 0);
    }

    [Fact]
    public async Task NoLimitaElSaldoMinimoRequerido()
    {
        var m = new Mundo(saldo: 500m, terminos: TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 100m));

        var r = await m.Cerrar(retirarSaldo: true, m.Efectivo.Id, m.Turno.Id);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(EstadoCuentaAhorro.Cerrada, m.Cuenta.Estado);
    }

    [Fact]
    public async Task SinRetirarSaldo_UnaCuentaConSaldo_SigueRechazandose()
    {
        var m = new Mundo(saldo: 500m);

        var r = await m.Cerrar(retirarSaldo: false);

        Assert.False(r.EsExitoso);
        Assert.Contains("tiene saldo", Mensajes(r));
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConFondosRetenidos_SeRechazaSinDejarRastro()
    {
        var m = new Mundo(saldo: 500m);
        m.Cuenta.RetenerFondos(100m, "Garantía", gravamen: false, Apertura, "GERENTE1");

        var r = await m.Cerrar(retirarSaldo: true, m.Efectivo.Id, m.Turno.Id);

        Assert.False(r.EsExitoso);
        Assert.Contains("fondos retenidos", Mensajes(r));
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConElMedioDePagoInexistente_SeRechazaAntesDeMoverNada()
    {
        var m = new Mundo(saldo: 500m);

        var r = await m.Cerrar(retirarSaldo: true, Guid.CreateVersion7(), m.Turno.Id);

        Assert.False(r.EsExitoso);
        Assert.Equal(500m, m.Cuenta.Saldo);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validador_ExigeElMedioDePagoSoloSiSeRetiraElSaldo()
    {
        var validador = new CerrarCuentaAhorroValidator();
        var cuenta = Guid.CreateVersion7();

        Assert.True(validador.Validate(new CerrarCuentaAhorro(cuenta, Usuario)).IsValid);
        Assert.False(validador.Validate(new CerrarCuentaAhorro(cuenta, Usuario, RetirarSaldo: true)).IsValid);
        Assert.True(validador.Validate(
            new CerrarCuentaAhorro(cuenta, Usuario, true, Guid.CreateVersion7())).IsValid);
    }
}
