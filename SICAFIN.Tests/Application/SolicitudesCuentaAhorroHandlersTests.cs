using NSubstitute;
using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Solicitud, aprobación, rechazo, retiro de la solicitud y activación de la cuenta de ahorro: lo que cada comando
/// valida antes de tocar nada, lo que deja guardado y que un rechazo no mueva dinero ni consuma números.
/// </summary>
public sealed class SolicitudesCuentaAhorroHandlersTests
{
    private const string Cajero = "CAJERO1";
    private const string Supervisor = "SUPERVISOR";
    private static readonly DateOnly Hoy = new(2026, 9, 23);
    private static int _secuencialCliente;

    private static IFechaOperativa FechaFija()
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        return fecha;
    }

    private sealed class Entorno
    {
        public Sucursal Sucursal { get; } = Sucursal.Crear("Matriz", "01");
        public Cliente Cliente { get; }
        public ProductoAhorro Producto { get; }
        public MedioPago Efectivo { get; } = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        public TurnoCaja Turno { get; } = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 500m, Cajero);

        public IClienteRepositorio Clientes { get; } = Substitute.For<IClienteRepositorio>();
        public IProductoAhorroRepositorio Productos { get; } = Substitute.For<IProductoAhorroRepositorio>();
        public ISucursalRepositorio Sucursales { get; } = Substitute.For<ISucursalRepositorio>();
        public ISecuenciaCuenta Secuencias { get; } = Substitute.For<ISecuenciaCuenta>();
        public ICuentaAhorroRepositorio Cuentas { get; } = Substitute.For<ICuentaAhorroRepositorio>();
        public IMedioPagoRepositorio Medios { get; } = Substitute.For<IMedioPagoRepositorio>();
        public ITurnoCajaRepositorio Turnos { get; } = Substitute.For<ITurnoCajaRepositorio>();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public CuentaAhorro? Agregada { get; private set; }

        public Entorno(TerminosAhorro? terminos = null, Func<ProductoAhorro>? producto = null)
        {
            Cliente = Cliente.Crear(
                GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencialCliente)),
                "1101010104", TipoDocumento.Cedula, "Juan", "Perez", Sucursal.Id, new DateOnly(2026, 1, 1), "T");
            Cliente.Aprobar("T");
            Producto = producto?.Invoke()
                ?? ProductoAhorro.Crear("Ahorro vista", "VIST", TipoProductoAhorro.Vista, 2m, terminos: terminos);
            Producto.Habilitar(); // el producto nace sin habilitar; estas pruebas parten de uno que ya opera

            Clientes.ObtenerPorIdAsync(Cliente.Id, Arg.Any<CancellationToken>()).Returns(Cliente);
            Productos.ObtenerPorIdAsync(Producto.Id, Arg.Any<CancellationToken>()).Returns(Producto);
            Sucursales.ObtenerPorIdAsync(Sucursal.Id, Arg.Any<CancellationToken>()).Returns(Sucursal);
            Secuencias.SiguienteAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(1);
            Cuentas.ObtenerPorNumeroAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((CuentaAhorro?)null);
            Cuentas.AgregarAsync(Arg.Do<CuentaAhorro>(c => Agregada = c), Arg.Any<CancellationToken>())
                .Returns(Task.CompletedTask);
            Medios.ObtenerPorIdAsync(Efectivo.Id, Arg.Any<CancellationToken>()).Returns(Efectivo);
            Turnos.ObtenerPorIdAsync(Turno.Id, Arg.Any<CancellationToken>()).Returns(Turno);
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        }

        public SolicitudDeCuentaAhorro Solicitudes() => new(Clientes, Productos, Sucursales, Secuencias, Cuentas);

        public ActivacionDeCuentaAhorro Activacion() => new(
            Cuentas, Turnos, ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICargoRepositorio>(),
            Substitute.For<ICargoCuentaAhorroRepositorio>(), Substitute.For<ICierreContableRepositorio>());

        public SolicitarCuentaAhorroHandler Solicitar() => new(Solicitudes(), Uow, FechaFija());

        public ActivarCuentaAhorroHandler Activar() =>
            new(Cuentas, Productos, Clientes, Medios, Turnos, Activacion(), Uow, FechaFija());

        /// <summary>Una cuenta ya guardada en el estado pedido, tal como la devolvería el repositorio.</summary>
        public CuentaAhorro Existente(EstadoCuentaAhorro estado, TerminosAhorro? terminos = null)
        {
            var cuenta = CuentaAhorro.Solicitar("AHO-01-000009", Cliente.Id, Producto.Id, Sucursal.Id, 2m,
                Hoy.AddDays(-2), terminos: terminos ?? Producto.Terminos);
            switch (estado)
            {
                case EstadoCuentaAhorro.Aprobada:
                    cuenta.Aprobar(Hoy.AddDays(-1), Supervisor);
                    break;
                case EstadoCuentaAhorro.Activa:
                    cuenta.Aprobar(Hoy.AddDays(-1), Supervisor);
                    cuenta.Activar(Hoy.AddDays(-1), Cajero);
                    break;
            }

            Cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
            return cuenta;
        }
    }

    // ---- Solicitar ------------------------------------------------------------------------------

    [Fact]
    public async Task Solicitar_RegistraLaCuentaPendienteConLosTerminosDelProducto()
    {
        var e = new Entorno(TerminosAhorro.Crear(abono: PeriodoAbono.Trimestral, saldoMinimoApertura: 25m));

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        var cuenta = e.Agregada!;
        Assert.Equal(r.Valor, cuenta.Id);
        Assert.Equal(EstadoCuentaAhorro.PendienteAprobacion, cuenta.Estado);
        Assert.Equal(Hoy, cuenta.FechaSolicitud);
        Assert.Equal(0m, cuenta.Saldo);
        Assert.Empty(cuenta.Movimientos);
        Assert.Equal(e.Producto.Terminos, cuenta.Terminos);
        Assert.Equal(2m, cuenta.TasaPactada);
        Assert.Equal(Cajero, cuenta.CreadoPor);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Solicitar_ConAjustes_LaCuentaPactaLoSuyoYElProductoNoCambia()
    {
        var e = new Entorno(TerminosAhorro.Crear(
            permiteSobregiro: true, limiteSobregiro: 200m, saldoMinimoApertura: 25m));
        var ajustes = new TerminosAhorroDto(Abono: "Anual", PermiteSobregiro: true, LimiteSobregiro: 150m);

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero, ajustes, SaldoMinimoApertura: 10m,
                TasaInteresAnual: 3.5m),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        var t = e.Agregada!.Terminos;
        Assert.Equal(PeriodoAbono.Anual, t.Abono);
        Assert.Equal(150m, t.LimiteSobregiro);
        Assert.Equal(10m, t.SaldoMinimoApertura);
        Assert.Equal(3.5m, e.Agregada.TasaPactada);
        Assert.Equal(25m, e.Producto.SaldoMinimoApertura);
        Assert.Equal(200m, e.Producto.Terminos.LimiteSobregiro);
    }

    [Fact]
    public async Task Solicitar_ConSobregiroMayorAlDelProducto_EsInvalidaYNoConsumeNumero()
    {
        var e = new Entorno(TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m));

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero,
                new TerminosAhorroDto(PermiteSobregiro: true, LimiteSobregiro: 101m)),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("no puede superar el del producto", r.Errores[0].Mensaje);
        await e.Secuencias.DidNotReceive().SiguienteAsync(
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        Assert.Null(e.Agregada);
    }

    [Fact]
    public async Task Solicitar_ConSobregiroQueElProductoNoAdmite_EsInvalida()
    {
        var e = new Entorno();

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero,
                new TerminosAhorroDto(PermiteSobregiro: true, LimiteSobregiro: 10m)),
            CancellationToken.None);

        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("El producto no admite sobregiro", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Solicitar_ConUnTerminoInvalido_EsInvalida()
    {
        var e = new Entorno();

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero,
                new TerminosAhorroDto(BloqueoFrecuencia: 3)),
            CancellationToken.None);

        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("exige su unidad", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Solicitar_ClienteInexistenteOInactivo_SeRechaza()
    {
        var e = new Entorno();
        var sinAprobar = Cliente.Crear(
            GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencialCliente)),
            "1701234567", TipoDocumento.Cedula, "Ana", "Mora", e.Sucursal.Id, new DateOnly(2026, 1, 1), "T");
        e.Clientes.ObtenerPorIdAsync(sinAprobar.Id, Arg.Any<CancellationToken>()).Returns(sinAprobar);

        var inexistente = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(Guid.CreateVersion7(), e.Producto.Id, Cajero), CancellationToken.None);
        var sinAprobacion = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(sinAprobar.Id, e.Producto.Id, Cajero), CancellationToken.None);

        Assert.Equal("NOT_FOUND", inexistente.Errores[0].Codigo);
        Assert.Equal("BUSINESS_RULE", sinAprobacion.Errores[0].Codigo);
        Assert.Contains("clientes activos", sinAprobacion.Errores[0].Mensaje);
        Assert.Null(e.Agregada);
    }

    [Fact]
    public async Task Solicitar_ProductoInexistenteInactivoOPlazoFijo_SeRechaza()
    {
        var e = new Entorno();
        var inactivo = ProductoAhorro.Crear("Inactivo", "INAC", TipoProductoAhorro.Vista, 1m); // sin habilitar
        var plazo = ProductoAhorro.Crear("DPF", "DPF1", TipoProductoAhorro.PlazoFijo, 6m, 12);
        plazo.Habilitar();
        e.Productos.ObtenerPorIdAsync(inactivo.Id, Arg.Any<CancellationToken>()).Returns(inactivo);
        e.Productos.ObtenerPorIdAsync(plazo.Id, Arg.Any<CancellationToken>()).Returns(plazo);

        var sinProducto = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, Guid.CreateVersion7(), Cajero), CancellationToken.None);
        var porInactivo = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, inactivo.Id, Cajero), CancellationToken.None);
        var porPlazo = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, plazo.Id, Cajero), CancellationToken.None);

        Assert.Equal("NOT_FOUND", sinProducto.Errores[0].Codigo);
        Assert.Contains("no está activo", porInactivo.Errores[0].Mensaje);
        Assert.Contains("se constituye como DPF", porPlazo.Errores[0].Mensaje);
        Assert.Null(e.Agregada);
    }

    [Fact]
    public async Task Solicitar_Retencion_LaCuentaHeredaLaDelProducto()
    {
        var grupo = Guid.CreateVersion7();
        var e = new Entorno(producto: () =>
            ProductoAhorro.Crear("Con retención", "CRET", TipoProductoAhorro.Vista, 2m,
                retieneImpuesto: true, grupoImpuestoId: grupo));

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(e.Agregada!.RetieneImpuesto);
        Assert.Equal(grupo, e.Agregada.GrupoImpuestoId);
    }

    [Fact]
    public async Task Solicitar_Retencion_NoSePuedeEncenderSiElProductoNoRetiene()
    {
        var e = new Entorno(producto: () =>
            ProductoAhorro.Crear("Sin retención", "SRET", TipoProductoAhorro.Vista, 2m, retieneImpuesto: false));

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero, RetieneImpuesto: true),
            CancellationToken.None);

        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("no retiene impuesto", r.Errores[0].Mensaje);
        Assert.Null(e.Agregada);
    }

    [Fact]
    public async Task Solicitar_RetencionApagadaPorLaCuenta_NoGuardaGrupo()
    {
        var grupo = Guid.CreateVersion7();
        var e = new Entorno(producto: () =>
            ProductoAhorro.Crear("Con retención", "CRET", TipoProductoAhorro.Vista, 2m,
                retieneImpuesto: true, grupoImpuestoId: grupo));

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero, RetieneImpuesto: false),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.False(e.Agregada!.RetieneImpuesto);
        Assert.Null(e.Agregada.GrupoImpuestoId);
    }

    [Fact]
    public async Task Solicitar_ProductoProgramadoConTerminosDeLibreta_EsInvalida()
    {
        var e = new Entorno(producto: () =>
            ProductoAhorro.Crear("Programado", "PROG", TipoProductoAhorro.Programado, 4m));

        var r = await e.Solicitar().Handle(
            new SolicitarCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero,
                new TerminosAhorroDto(ComisionRetiroEnTransferencias: true)),
            CancellationToken.None);

        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("no admite la comisión de retiro en transferencias", r.Errores[0].Mensaje);
        Assert.Null(e.Agregada);
    }

    // ---- Apertura en un solo paso --------------------------------------------------------------

    private static AbrirCuentaAhorroHandler Abrir(Entorno e) =>
        new(e.Solicitudes(), e.Activacion(), e.Medios, e.Turnos, e.Uow, FechaFija());

    [Fact]
    public async Task Abrir_SolicitaApruebaYActivaElMismoDia_ConSuDepositoEnElTurno()
    {
        var e = new Entorno();

        var r = await Abrir(e).Handle(
            new AbrirCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero, 75m, e.Efectivo.Id, e.Turno.Id),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        var cuenta = e.Agregada!;
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
        Assert.Equal(Hoy, cuenta.FechaSolicitud);
        Assert.Equal(Hoy, cuenta.FechaAprobacion);
        Assert.Equal(Hoy, cuenta.FechaApertura);
        Assert.Equal(Cajero, cuenta.AprobadaPor);
        Assert.Equal(75m, cuenta.Saldo);
        Assert.Equal(575m, e.Turno.SaldoSistema);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Abrir_ConDepositoBajoElMinimo_NoConsumeNumeroNiMueveLaCaja()
    {
        var e = new Entorno(TerminosAhorro.Crear(saldoMinimoApertura: 50m));

        var r = await Abrir(e).Handle(
            new AbrirCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero, 10m, e.Efectivo.Id, e.Turno.Id),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("depósito inicial mínimo", r.Errores[0].Mensaje);
        await e.Secuencias.DidNotReceive().SiguienteAsync(
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        Assert.Equal(500m, e.Turno.SaldoSistema);
        Assert.Null(e.Agregada);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Abrir_ConElDepositoEnEfectivoSinTurno_NoConsumeNumero()
    {
        var e = new Entorno();

        var r = await Abrir(e).Handle(
            new AbrirCuentaAhorro(e.Cliente.Id, e.Producto.Id, Cajero, 10m, e.Efectivo.Id, TurnoId: null),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        await e.Secuencias.DidNotReceive().SiguienteAsync(
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        Assert.Null(e.Agregada);
    }

    // ---- Aprobación y las demás transiciones ---------------------------------------------------

    [Fact]
    public async Task Aprobar_DejaLaCuentaAprobadaConLaFechaOperativaYGuarda()
    {
        var e = new Entorno();
        var cuenta = e.Existente(EstadoCuentaAhorro.PendienteAprobacion);
        var handler = new AprobarCuentaAhorroHandler(e.Cuentas, e.Uow, FechaFija());

        var r = await handler.Handle(new AprobarCuentaAhorro(cuenta.Id, Supervisor), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoCuentaAhorro.Aprobada, cuenta.Estado);
        Assert.Equal(Hoy, cuenta.FechaAprobacion);
        Assert.Equal(Supervisor, cuenta.ModificadoPor);
        e.Cuentas.Received(1).Actualizar(cuenta);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Aprobar_CuentaInexistente_EsNoEncontrada_YYaAprobada_EsReglaDeNegocio()
    {
        var e = new Entorno();
        var aprobada = e.Existente(EstadoCuentaAhorro.Aprobada);
        var handler = new AprobarCuentaAhorroHandler(e.Cuentas, e.Uow, FechaFija());

        var noExiste = await handler.Handle(
            new AprobarCuentaAhorro(Guid.CreateVersion7(), Supervisor), CancellationToken.None);
        var yaAprobada = await handler.Handle(new AprobarCuentaAhorro(aprobada.Id, Supervisor), CancellationToken.None);

        Assert.Equal("NOT_FOUND", noExiste.Errores[0].Codigo);
        Assert.Equal("BUSINESS_RULE", yaAprobada.Errores[0].Codigo);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeshacerAprobacion_VuelveAPendiente()
    {
        var e = new Entorno();
        var cuenta = e.Existente(EstadoCuentaAhorro.Aprobada);
        var handler = new DeshacerAprobacionCuentaAhorroHandler(e.Cuentas, e.Uow);

        var r = await handler.Handle(
            new DeshacerAprobacionCuentaAhorro(cuenta.Id, Supervisor), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoCuentaAhorro.PendienteAprobacion, cuenta.Estado);
    }

    [Fact]
    public async Task Rechazar_ExigeMotivo_YDejaLaCuentaRechazada()
    {
        var e = new Entorno();
        var cuenta = e.Existente(EstadoCuentaAhorro.PendienteAprobacion);
        var handler = new RechazarCuentaAhorroHandler(e.Cuentas, e.Uow, FechaFija());

        var sinMotivo = await handler.Handle(
            new RechazarCuentaAhorro(cuenta.Id, Supervisor, "  "), CancellationToken.None);
        var r = await handler.Handle(
            new RechazarCuentaAhorro(cuenta.Id, Supervisor, "Firma no coincide"), CancellationToken.None);

        Assert.Equal("BUSINESS_RULE", sinMotivo.Errores[0].Codigo);
        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoCuentaAhorro.Rechazada, cuenta.Estado);
        Assert.Equal("Firma no coincide", cuenta.MotivoCierre);
        Assert.Equal(Hoy, cuenta.FechaCierre);
    }

    [Fact]
    public async Task RetirarSolicitud_DejaLaCuentaDesistida()
    {
        var e = new Entorno();
        var cuenta = e.Existente(EstadoCuentaAhorro.Aprobada);
        cuenta.DeshacerAprobacion(Supervisor);
        var handler = new RetirarSolicitudCuentaAhorroHandler(e.Cuentas, e.Uow, FechaFija());

        var r = await handler.Handle(
            new RetirarSolicitudCuentaAhorro(cuenta.Id, Cajero, "El socio desistió"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoCuentaAhorro.Desistida, cuenta.Estado);
    }

    // ---- Activación ----------------------------------------------------------------------------

    [Fact]
    public async Task Activar_SinDepositoMinimo_ActivaYCreaLaCuentaOperable()
    {
        var e = new Entorno();
        var cuenta = e.Existente(EstadoCuentaAhorro.Aprobada);

        var r = await e.Activar().Handle(new ActivarCuentaAhorro(cuenta.Id, Cajero), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
        Assert.Equal(Hoy, cuenta.FechaApertura);
        Assert.Equal(Cajero, cuenta.ActivadaPor);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Activar_ConDepositoMinimo_ExigeElDepositoYLoRegistraEnElTurno()
    {
        var e = new Entorno(TerminosAhorro.Crear(saldoMinimoApertura: 50m));
        var cuenta = e.Existente(EstadoCuentaAhorro.Aprobada);

        var sinDeposito = await e.Activar().Handle(
            new ActivarCuentaAhorro(cuenta.Id, Cajero), CancellationToken.None);
        var corto = await e.Activar().Handle(
            new ActivarCuentaAhorro(cuenta.Id, Cajero, 49.99m, e.Efectivo.Id, e.Turno.Id), CancellationToken.None);
        var r = await e.Activar().Handle(
            new ActivarCuentaAhorro(cuenta.Id, Cajero, 80m, e.Efectivo.Id, e.Turno.Id), CancellationToken.None);

        Assert.Contains("depósito inicial mínimo", sinDeposito.Errores[0].Mensaje);
        Assert.Contains("depósito inicial mínimo", corto.Errores[0].Mensaje);
        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.Equal(80m, cuenta.Saldo);
        Assert.Equal(580m, e.Turno.SaldoSistema);
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
    }

    [Fact]
    public async Task Activar_UsaElMinimoPactadoPorLaCuentaYNoElDelProducto()
    {
        var e = new Entorno(TerminosAhorro.Crear(saldoMinimoApertura: 50m));
        var cuenta = e.Existente(EstadoCuentaAhorro.Aprobada, TerminosAhorro.Crear(saldoMinimoApertura: 5m));

        var r = await e.Activar().Handle(
            new ActivarCuentaAhorro(cuenta.Id, Cajero, 5m, e.Efectivo.Id, e.Turno.Id), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.Equal(5m, cuenta.Saldo);
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.PendienteAprobacion)]
    [InlineData(EstadoCuentaAhorro.Activa)]
    public async Task Activar_SoloLaAprobada_YSinMoverDinero(EstadoCuentaAhorro estado)
    {
        // Con un mínimo de apertura que el depósito no cubre: el motivo que se informa es el estado de la cuenta.
        var e = new Entorno(TerminosAhorro.Crear(saldoMinimoApertura: 50m));
        var cuenta = e.Existente(estado);

        var r = await e.Activar().Handle(
            new ActivarCuentaAhorro(cuenta.Id, Cajero, 10m, e.Efectivo.Id, e.Turno.Id), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("aprobada", r.Errores[0].Mensaje);
        Assert.Equal(500m, e.Turno.SaldoSistema);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Activar_ConElDepositoEnEfectivoSinTurno_NoActiva()
    {
        var e = new Entorno();
        var cuenta = e.Existente(EstadoCuentaAhorro.Aprobada);

        var r = await e.Activar().Handle(
            new ActivarCuentaAhorro(cuenta.Id, Cajero, 10m, e.Efectivo.Id, TurnoId: null), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal(EstadoCuentaAhorro.Aprobada, cuenta.Estado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Activar_CuentaInexistente_EsNoEncontrada()
    {
        var e = new Entorno();

        var r = await e.Activar().Handle(
            new ActivarCuentaAhorro(Guid.CreateVersion7(), Cajero), CancellationToken.None);

        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Activar_ConElSocioYaNoActivo_Rechaza()
    {
        var e = new Entorno();
        var cuenta = e.Existente(EstadoCuentaAhorro.Aprobada);
        e.Cliente.Suspender("SUPERVISOR", "Mora");

        var r = await e.Activar().Handle(new ActivarCuentaAhorro(cuenta.Id, Cajero), CancellationToken.None);

        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("clientes activos", r.Errores[0].Mensaje);
        Assert.Equal(EstadoCuentaAhorro.Aprobada, cuenta.Estado);
    }

    // ---- Bandeja -------------------------------------------------------------------------------

    [Fact]
    public async Task Listar_SinEstado_TraeLasSolicitudesEnTramite()
    {
        var e = new Entorno();
        var pendiente = e.Existente(EstadoCuentaAhorro.PendienteAprobacion);
        e.Cuentas.ListarPorEstadosAsync(
                Arg.Is<IReadOnlyCollection<EstadoCuentaAhorro>>(s =>
                    s.Contains(EstadoCuentaAhorro.PendienteAprobacion) && s.Contains(EstadoCuentaAhorro.Aprobada)
                    && s.Count == 2),
                Arg.Any<CancellationToken>())
            .Returns([pendiente]);
        var handler = new ListarSolicitudesCuentaAhorroHandler(e.Cuentas);

        var r = await handler.Handle(new ListarSolicitudesCuentaAhorro(), CancellationToken.None);

        Assert.True(r.EsExitoso);
        var dto = Assert.Single(r.Valor);
        Assert.True(dto.EstaPendienteAprobacion);
        Assert.Equal(Hoy.AddDays(-2), dto.FechaSolicitud);
    }

    [Fact]
    public async Task Listar_ConEstadoInvalido_EsInvalido_YConEstadoValidoFiltra()
    {
        var e = new Entorno();
        e.Cuentas.ListarPorEstadosAsync(
                Arg.Is<IReadOnlyCollection<EstadoCuentaAhorro>>(s =>
                    s.Count == 1 && s.Contains(EstadoCuentaAhorro.Rechazada)),
                Arg.Any<CancellationToken>())
            .Returns([]);
        var handler = new ListarSolicitudesCuentaAhorroHandler(e.Cuentas);

        var invalido = await handler.Handle(new ListarSolicitudesCuentaAhorro("Inventada"), CancellationToken.None);
        var numerico = await handler.Handle(new ListarSolicitudesCuentaAhorro("99"), CancellationToken.None);
        var valido = await handler.Handle(new ListarSolicitudesCuentaAhorro("rechazada"), CancellationToken.None);

        Assert.Equal("INVALID", invalido.Errores[0].Codigo);
        Assert.Equal("INVALID", numerico.Errores[0].Codigo);
        Assert.True(valido.EsExitoso);
        Assert.Empty(valido.Valor);
    }
}
