using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Ahorros.Validadores;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Transferencia entre dos cuentas de ahorro como la ve la aplicación: los dos movimientos, los dos asientos contra el
/// pasivo de transferencias, la comisión de retiro (solo si el producto la cobra en transferencias) y todo o nada.
/// </summary>
public sealed class TransferirEntreCuentasAhorroHandlerTests
{
    private static readonly DateOnly Hoy = new(2026, 10, 14);
    private const string Pasivo = "2.5.90.90.30";
    private const string Usuario = "CAJERO1";
    private static int _numero = 900;

    private sealed class Mundo
    {
        public CuentaAhorro Origen { get; }
        public CuentaAhorro Destino { get; }
        public IAsientoRepositorio Asientos { get; } = ContabilidadPruebas.Asientos();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public ICuentaAhorroRepositorio Cuentas { get; } = Substitute.For<ICuentaAhorroRepositorio>();
        public ICargoCuentaAhorroRepositorio Cargos { get; } = Substitute.For<ICargoCuentaAhorroRepositorio>();
        public TransferirEntreCuentasAhorroHandler Handler { get; }

        public Mundo(
            decimal saldoOrigen = 1000m,
            TerminosAhorro? terminosOrigen = null,
            bool conPasivo = true,
            IMapeoRolProductoRepositorio? roles = null,
            (Cargo Definicion, CargoCuentaAhorro Cargo)? comision = null)
        {
            Origen = Abrir(saldoOrigen, terminosOrigen);
            Destino = Abrir(0m, null);
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
            Cuentas.ObtenerPorIdAsync(Origen.Id, Arg.Any<CancellationToken>()).Returns(Origen);
            Cuentas.ObtenerPorIdAsync(Destino.Id, Arg.Any<CancellationToken>()).Returns(Destino);

            var catalogo = Substitute.For<ICargoRepositorio>();
            if (comision is { } c)
            {
                Cargos.ListarActivosAsync(Origen.Id, MomentoCargo.Retiro, Arg.Any<CancellationToken>())
                    .Returns(new List<CargoCuentaAhorro> { c.Cargo });
                catalogo.ObtenerPorIdAsync(c.Definicion.Id, Arg.Any<CancellationToken>()).Returns(c.Definicion);
            }
            else
            {
                Cargos.ListarActivosAsync(Origen.Id, MomentoCargo.Retiro, Arg.Any<CancellationToken>())
                    .Returns(new List<CargoCuentaAhorro>());
            }

            var actividades = conPasivo
                ? ContabilidadPruebas.Actividades(
                    MapeoActividadFinanciera.Crear(ActividadFinanciera.PasivoTransferencia, Pasivo))
                : ContabilidadPruebas.Actividades();
            var fecha = Substitute.For<IFechaOperativa>();
            fecha.Hoy.Returns(Hoy);

            Handler = new TransferirEntreCuentasAhorroHandler(
                Cuentas, Cargos, catalogo, Asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
                roles ?? ContabilidadPruebas.RolesDeAhorroCompletos(), actividades,
                Substitute.For<ICierreContableRepositorio>(), Uow, fecha);
        }

        public Task<Resultado<Guid>> Transferir(decimal monto, string? concepto = null) =>
            Handler.Handle(new TransferirEntreCuentasAhorro(Origen.Id, Destino.Id, monto, Usuario, concepto),
                CancellationToken.None);

        public List<AsientoContable> AsientosGuardados() =>
            Asientos.ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
                .Select(c => (AsientoContable)c.GetArguments()[0]!)
                .ToList();

        private static CuentaAhorro Abrir(decimal saldo, TerminosAhorro? terminos)
        {
            var cuenta = CuentaAhorro.Abrir($"AHO-01-{Interlocked.Increment(ref _numero):000000}", Guid.CreateVersion7(),
                Guid.CreateVersion7(), Guid.CreateVersion7(), 2m, Hoy, terminos: terminos);
            if (saldo > 0)
                cuenta.Depositar(saldo, Hoy, Usuario);
            return cuenta;
        }
    }

    private static string Mensajes<T>(Resultado<T> r) => string.Join(" | ", r.Errores.Select(e => e.Mensaje));

    [Fact]
    public async Task Transferir_MueveLosDosSaldos_ConLaMismaOperacion_YGuardaUnaVez()
    {
        var m = new Mundo();

        var r = await m.Transferir(250m, "Pago de la renta");

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(750m, m.Origen.Saldo);
        Assert.Equal(250m, m.Destino.Saldo);
        var salida = m.Origen.Movimientos.Single(x => x.Tipo == TipoMovimientoAhorro.TransferenciaSalida);
        var entrada = m.Destino.Movimientos.Single(x => x.Tipo == TipoMovimientoAhorro.TransferenciaEntrada);
        Assert.Equal(r.Valor, salida.OperacionId);
        Assert.Equal(r.Valor, entrada.OperacionId);
        Assert.Contains(m.Destino.NumeroCuenta, salida.Descripcion);
        Assert.Contains("Pago de la renta", entrada.Descripcion);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transferir_AsientaCadaLadoContraElPasivoDeTransferencias()
    {
        var m = new Mundo();

        var r = await m.Transferir(250m);

        Assert.True(r.EsExitoso, Mensajes(r));
        var asientos = m.AsientosGuardados();
        Assert.Equal(2, asientos.Count);

        var salida = asientos.Single(a => a.Origen == "AHORRO_TRANSFERENCIA_SALIDA");
        Assert.Contains(salida.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 250m);
        Assert.Contains(salida.Partidas, p => p.CuentaCodigo == Pasivo && p.Haber == 250m);

        var entrada = asientos.Single(a => a.Origen == "AHORRO_TRANSFERENCIA_ENTRADA");
        Assert.Contains(entrada.Partidas, p => p.CuentaCodigo == Pasivo && p.Debe == 250m);
        Assert.Contains(entrada.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 250m);
        Assert.All(asientos, a => Assert.Equal(a.TotalDebe, a.TotalHaber));
    }

    [Fact]
    public async Task Transferir_SinElPasivoDeTransferenciasConfigurado_NoMueveNada()
    {
        var m = new Mundo(conPasivo: false);

        var r = await m.Transferir(100m);

        Assert.False(r.EsExitoso);
        Assert.Contains("PasivoTransferencia", Mensajes(r));
        Assert.Equal(1000m, m.Origen.Saldo);
        Assert.Equal(0m, m.Destino.Saldo);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        Assert.Empty(m.AsientosGuardados());
    }

    [Fact]
    public async Task Transferir_ConUnProductoSinSusRoles_SeRechazaNombrandoElRol_SinGuardar()
    {
        var m = new Mundo(roles: ContabilidadPruebas.RolesDeAhorroSin(RolContableAhorro.Control));

        var r = await m.Transferir(100m);

        Assert.False(r.EsExitoso);
        Assert.Contains(RolContableAhorro.Control.Nombre(), Mensajes(r));
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        Assert.Empty(m.AsientosGuardados());
    }

    [Fact]
    public async Task Transferir_MasDeLoDisponible_SeRechazaYNoTocaLaCuentaDeDestino()
    {
        var m = new Mundo(saldoOrigen: 100m);

        var r = await m.Transferir(101m);

        Assert.False(r.EsExitoso);
        Assert.Contains("Saldo insuficiente para la transferencia", Mensajes(r));
        Assert.Equal(0m, m.Destino.Saldo);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transferir_ADestinoConCreditosBloqueados_SeRechaza_SinGuardar()
    {
        var m = new Mundo();
        m.Destino.Bloquear(AlcanceDeBloqueo.Creditos, "Orden judicial", "GERENTE1");

        var r = await m.Transferir(100m);

        Assert.False(r.EsExitoso);
        Assert.Contains("créditos bloqueados", Mensajes(r));
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transferir_ALaMismaCuenta_SeRechaza()
    {
        var m = new Mundo();

        var r = await m.Handler.Handle(
            new TransferirEntreCuentasAhorro(m.Origen.Id, m.Origen.Id, 10m, Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transferir_UnaCuentaInexistente_EsNoEncontrada()
    {
        var m = new Mundo();

        var r = await m.Handler.Handle(
            new TransferirEntreCuentasAhorro(m.Origen.Id, Guid.CreateVersion7(), 10m, Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    // ---- Comisión de retiro ------------------------------------------------------------------------

    private static (Cargo, CargoCuentaAhorro) Comision(decimal monto)
    {
        var definicion = Cargo.Crear("Comisión de retiro", monto, AplicaCargoA.Ahorro, MomentoCargo.Retiro,
            cuentaIngresoCodigo: "5.4.90.05.05");
        var cargo = CargoCuentaAhorro.Asignar(Guid.CreateVersion7(), definicion, Hoy, Hoy);
        return (definicion, cargo);
    }

    [Fact]
    public async Task Transferir_ConUnProductoQueCobraLaComisionEnTransferencias_LaCobraEnLaMismaOperacion()
    {
        var m = new Mundo(
            terminosOrigen: TerminosAhorro.Crear(comisionRetiroEnTransferencias: true), comision: Comision(1.50m));

        var r = await m.Transferir(100m);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(1000m - 100m - 1.50m, m.Origen.Saldo);
        Assert.Equal(100m, m.Destino.Saldo);
        var comision = m.Origen.Movimientos.Single(x => x.Tipo == TipoMovimientoAhorro.Cargo);
        Assert.Equal(r.Valor, comision.OperacionId);
        Assert.Equal(1.50m, comision.Monto);
    }

    [Fact]
    public async Task Transferir_ConUnProductoQueNoLaCobra_NoCobraComision()
    {
        var m = new Mundo(comision: Comision(1.50m));

        var r = await m.Transferir(100m);

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(900m, m.Origen.Saldo);
        Assert.DoesNotContain(m.Origen.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Cargo);
    }

    [Fact]
    public async Task Transferir_ElSaldoDebeCubrirElMontoMasLaComision()
    {
        var m = new Mundo(
            saldoOrigen: 100m,
            terminosOrigen: TerminosAhorro.Crear(comisionRetiroEnTransferencias: true), comision: Comision(1.50m));

        var r = await m.Transferir(100m);

        Assert.False(r.EsExitoso);
        Assert.Contains("comisiones de retiro", Mensajes(r));
        Assert.Equal(100m, m.Origen.Saldo);
        Assert.Equal(0m, m.Destino.Saldo);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // ---- Validador ----------------------------------------------------------------------------------

    [Fact]
    public void Validador_ExigeCuentasDistintasMontoPositivoYUsuario()
    {
        var validador = new TransferirEntreCuentasAhorroValidator();
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();

        Assert.True(validador.Validate(new TransferirEntreCuentasAhorro(a, b, 10m, Usuario)).IsValid);
        Assert.False(validador.Validate(new TransferirEntreCuentasAhorro(a, a, 10m, Usuario)).IsValid);
        Assert.False(validador.Validate(new TransferirEntreCuentasAhorro(a, b, 0m, Usuario)).IsValid);
        Assert.False(validador.Validate(new TransferirEntreCuentasAhorro(a, b, 10m, "")).IsValid);
        Assert.False(validador.Validate(
            new TransferirEntreCuentasAhorro(a, b, 10m, Usuario, new string('x', 201))).IsValid);
    }
}
