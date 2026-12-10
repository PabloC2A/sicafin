using System.Reflection;
using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.CajaOperativa;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-49")]
public sealed class ServicioMoverEfectivoConLaBovedaPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolSupervisorId = "6a31bf94-9685-5d93-bf99-96592be6a4ce";
    private const string TipoOrdenIngresoId = "2a744222-232a-5092-840a-4308c3cb2721";
    private const string TipoEgresoGastoId = "feb4477b-2052-5dc9-b28f-dacf70522cfb";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-1")]
    [Trait("Criterio", "SCRUM-49/CA-8")]
    public async Task MoverEfectivo_DotacionYDevolucion_ActualizaTurnoContabilizaYEncadenaBitacora()
    {
        var esc = Preparar(limiteCajaCentavos: 500_000L, saldoInicialTurnoCentavos: 100_000L);
        var exportador = new ExportadorStub();
        var servicio = CrearServicio(exportador);
        var ct = TestContext.Current.CancellationToken;

        using var ambito = Establecer(esc.Cajero);

        // Dotación desde bóveda hacia ventanilla: 100_000 + 250_000 = 350_000 (<= 500_000).
        var dotacion = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DOTACION",
                250_000L,
                TurnoId: esc.TurnoId,
                BovedaId: esc.BovedaId,
                DocumentoSoporte: "BOV-DOT-001"),
            ct);

        Assert.True(dotacion.Exito);
        Assert.NotNull(dotacion.Datos);
        Assert.False(dotacion.Datos.PendienteDobleFirma);
        Assert.Equal("DOTACION", dotacion.Datos.Sentido);
        Assert.Equal(esc.BovedaId, dotacion.Datos.BovedaId);
        Assert.Equal(100_000L, dotacion.Datos.SaldoTurnoAnteriorCentavos);
        Assert.Equal(350_000L, dotacion.Datos.SaldoTurnoResultanteCentavos);
        Assert.NotNull(dotacion.Datos.TransaccionId);
        Assert.NotNull(dotacion.Datos.AsientoId);
        Assert.NotNull(dotacion.Datos.ComprobantePdf);
        Assert.Equal(1, exportador.Invocaciones);

        // Devolución desde ventanilla hacia bóveda (EGRESO_GASTO exige doble firma en semilla, se aprueba primero).
        var solicitudDevolucion = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DEVOLUCION",
                150_000L,
                TurnoId: esc.TurnoId,
                BovedaId: esc.BovedaId,
                DocumentoSoporte: "BOV-DEV-001"),
            ct);

        Assert.True(solicitudDevolucion.Exito);
        Assert.NotNull(solicitudDevolucion.Datos);
        Assert.True(solicitudDevolucion.Datos.PendienteDobleFirma);
        Assert.NotNull(solicitudDevolucion.Datos.SolicitudAprobacionId);

        var solicitudId = solicitudDevolucion.Datos.SolicitudAprobacionId.Value;
        AprobarSolicitud(solicitudId, esc.Supervisor);

        var devolucion = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DEVOLUCION",
                150_000L,
                TurnoId: esc.TurnoId,
                BovedaId: esc.BovedaId,
                DocumentoSoporte: "BOV-DEV-001",
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);

        Assert.True(devolucion.Exito);
        Assert.NotNull(devolucion.Datos);
        Assert.False(devolucion.Datos.PendienteDobleFirma);
        Assert.Equal("DEVOLUCION", devolucion.Datos.Sentido);
        Assert.Equal(350_000L, devolucion.Datos.SaldoTurnoAnteriorCentavos);
        Assert.Equal(200_000L, devolucion.Datos.SaldoTurnoResultanteCentavos);
        Assert.Equal(esc.Supervisor.Id, devolucion.Datos.SupervisorAprobadorId);

        // Devolución superior al saldo del turno se rechaza en dominio sin afectar la base.
        var excesoDevolucion = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DEVOLUCION",
                250_000L,
                TurnoId: esc.TurnoId),
            ct);

        Assert.True(excesoDevolucion.EsFallo);
        Assert.NotNull(excesoDevolucion.Error);
        Assert.Equal("E-TES-TURNO-SALDO-INSUFICIENTE", excesoDevolucion.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(200_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable WHERE estado = 'APROBADO';"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-2")]
    public void Dominio_ValidarDotacion_RechazaSiSuperaLimiteYPermiteExacto()
    {
        var caja = Caja.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), TipoCaja.Ventanilla, Dinero.DeCentavos(500_000L)).Valor;

        var exceso = caja.ValidarDotacion(Dinero.DeCentavos(400_000L), Dinero.DeCentavos(100_001L));
        Assert.True(exceso.EsFallo);
        Assert.Equal("E-TES-CAJA-LIMITE-SUPERADO", exceso.Error.Codigo);

        var exacto = caja.ValidarDotacion(Dinero.DeCentavos(400_000L), Dinero.DeCentavos(100_000L));
        Assert.True(exacto.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-2")]
    public async Task MoverEfectivo_DotacionSobreLimiteCaja_RechazaYNoModificaTurnoNiAsientos()
    {
        var esc = Preparar(limiteCajaCentavos: 500_000L, saldoInicialTurnoCentavos: 400_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var rechazo = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DOTACION",
                150_000L,
                TurnoId: esc.TurnoId,
                BovedaId: esc.BovedaId),
            ct);

        Assert.True(rechazo.EsFallo);
        Assert.NotNull(rechazo.Error);
        Assert.Equal("E-TES-CAJA-LIMITE-SUPERADO", rechazo.Error.Codigo);

        // El límite exacto (400_000 + 100_000 = 500_000) sí se acepta.
        var exacto = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DOTACION",
                100_000L,
                TurnoId: esc.TurnoId,
                BovedaId: esc.BovedaId),
            ct);

        Assert.True(exacto.Exito);
        Assert.NotNull(exacto.Datos);
        Assert.Equal(500_000L, exacto.Datos.SaldoTurnoResultanteCentavos);

        using var cn = AbrirConexion();
        Assert.Equal(500_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-3")]
    public async Task MoverEfectivo_RechazosDisparadoresBase_RetornanCodigoFuncionalSinTextoSql()
    {
        var esc = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        // MULTA tiene permitida_norma = 0 en semilla (JPRF Art. 316 / trg_tes_transaccion__tipo_permitido).
        var noPermitido = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DOTACION",
                10_000L,
                TurnoId: esc.TurnoId,
                CodigoTipoTransaccion: "MULTA"),
            ct);

        Assert.True(noPermitido.EsFallo);
        Assert.NotNull(noPermitido.Error);
        Assert.Equal(CodigosError.Tes010, noPermitido.Error.Codigo);
        Assert.DoesNotContain("SQLite", noPermitido.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tes_transaccion", noPermitido.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // Traducción directa de los 6 disparadores listados en (sin texto SQL expuesto).
        var traductor = new TraductorErrores();
        var erroresEsperados = new (string Codigo, string MensajeMotor)[]
        {
            (CodigosError.Con002, "E-CON-002: con_asiento_contable: transicion de estado no permitida"),
            (CodigosError.Con017, "E-CON-017: con_asiento_contable: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable"),
            (CodigosError.Con005, "E-CON-005: con_asiento_contable: el asiento no cuadra o no tiene aprobador"),
            (CodigosError.Con008, "E-CON-008: con_asiento_contable: el periodo contable no esta abierto"),
            (CodigosError.Tes005, "E-TES-005: tes_transaccion: la transaccion nace con su asiento aprobado"),
            (CodigosError.Tes010, "E-TES-010: tes_transaccion: operacion no permitida por la JPRF (Art. 316)"),
        };

        foreach (var (codigo, mensajeMotor) in erroresEsperados)
        {
            var err = traductor.Traducir(new SqliteException(mensajeMotor, 19, 19));
            Assert.Equal(codigo, err.Codigo);
            Assert.Equal(TipoError.Funcional, err.Tipo);
            Assert.DoesNotContain("SQLite Error", err.Mensaje, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("con_asiento_contable", err.Mensaje, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("tes_transaccion", err.Mensaje, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-4")]
    public async Task MoverEfectivo_SinTurnoAbiertoDelCajero_RechazaYNoRegistra()
    {
        var esc = Preparar(conTurnoAbierto: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var rechazo = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(Guid.CreateVersion7(), "DOTACION", 10_000L), ct);

        Assert.True(rechazo.EsFallo);
        Assert.NotNull(rechazo.Error);
        Assert.Equal("E-TES-TURNO-NO-ABIERTO", rechazo.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-5")]
    [Trait("Criterio", "SCRUM-49/CA-8")]
    public async Task MoverEfectivo_DesdeMontoDobleFirma_EsperaAprobacionSupervisorYLuegoEjecuta()
    {
        var esc = Preparar(
            limiteCajaCentavos: 500_000L,
            saldoInicialTurnoCentavos: 100_000L,
            requiereDobleFirmaIngreso: true,
            montoDobleFirmaIngresoCentavos: 50_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        // Bajo el umbral (30_000 < 50_000) se ejecuta sin requerir doble firma.
        var directo = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(Guid.CreateVersion7(), "DOTACION", 30_000L, esc.TurnoId, esc.BovedaId), ct);
        Assert.True(directo.Exito);
        Assert.NotNull(directo.Datos);
        Assert.False(directo.Datos.PendienteDobleFirma);
        Assert.Equal(130_000L, directo.Datos.SaldoTurnoResultanteCentavos);

        // Desde el umbral (60_000 >= 50_000) queda pendiente de aprobación del supervisor.
        var pendiente = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(Guid.CreateVersion7(), "DOTACION", 60_000L, esc.TurnoId, esc.BovedaId), ct);

        Assert.True(pendiente.Exito);
        Assert.NotNull(pendiente.Datos);
        Assert.True(pendiente.Datos.PendienteDobleFirma);
        Assert.NotNull(pendiente.Datos.SolicitudAprobacionId);
        Assert.Null(pendiente.Datos.TransaccionId);

        var solicitudId = pendiente.Datos.SolicitudAprobacionId.Value;

        using (var cn = AbrirConexion())
        {
            Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
            Assert.Equal(130_000L, cn.ExecuteScalar<long>(
                "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
                new { id = esc.TurnoId.ToString("D") }));
        }

        AprobarSolicitud(solicitudId, esc.Supervisor);

        // Alterar el monto respecto a la intención aprobada debe fallar.
        var alterado = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DOTACION",
                70_000L,
                esc.TurnoId,
                esc.BovedaId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(alterado.EsFallo);
        Assert.NotNull(alterado.Error);
        Assert.Equal("E-AUD-INTENCION-DISTINTA", alterado.Error.Codigo);

        // Ejecución válida con la solicitud aprobada.
        var confirmado = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                Guid.CreateVersion7(),
                "DOTACION",
                60_000L,
                esc.TurnoId,
                esc.BovedaId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);

        Assert.True(confirmado.Exito);
        Assert.NotNull(confirmado.Datos);
        Assert.False(confirmado.Datos.PendienteDobleFirma);
        Assert.NotNull(confirmado.Datos.TransaccionId);
        Assert.Equal(190_000L, confirmado.Datos.SaldoTurnoResultanteCentavos);
        Assert.Equal(esc.Supervisor.Id, confirmado.Datos.SupervisorAprobadorId);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-6")]
    [Trait("Criterio", "SCRUM-49/CA-8")]
    public async Task MoverEfectivo_PeriodoCerrado_RevierteTodoYDejaVistasLimpias()
    {
        var esc = Preparar(saldoInicialTurnoCentavos: 100_000L, periodoCerrado: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var fallo = await servicio.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(Guid.CreateVersion7(), "DOTACION", 25_000L, esc.TurnoId, esc.BovedaId), ct);

        Assert.True(fallo.EsFallo);
        Assert.NotNull(fallo.Error);
        Assert.Equal(CodigosError.Con008, fallo.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable;"));
        Assert.Equal(100_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-7")]
    public async Task MoverEfectivo_ComandoRepetido_DevuelveResultadoOriginalSinDuplicarYDetectaConflicto()
    {
        var esc = Preparar(limiteCajaCentavos: 500_000L, saldoInicialTurnoCentavos: 100_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var comando = new MoverEfectivoConLaBovedaComando(comandoId, "DOTACION", 40_000L, esc.TurnoId, esc.BovedaId);

        using var ambito = Establecer(esc.Cajero);
        var primera = await servicio.MoverEfectivo(comando, ct);
        var repetida = await servicio.MoverEfectivo(comando, ct);
        var conflicto = await servicio.MoverEfectivo(comando with { MontoCentavos = 50_000L }, ct);

        Assert.True(primera.Exito);
        Assert.NotNull(primera.Datos);
        Assert.True(repetida.Exito);
        Assert.NotNull(repetida.Datos);
        Assert.Equal(primera.Datos.TransaccionId, repetida.Datos.TransaccionId);
        Assert.Equal(primera.Datos.AsientoId, repetida.Datos.AsientoId);
        Assert.Equal(primera.Datos.SaldoTurnoResultanteCentavos, repetida.Datos.SaldoTurnoResultanteCentavos);
        Assert.True(conflicto.EsFallo);
        Assert.NotNull(conflicto.Error);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(140_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-49/CA-1")]
    public async Task VentanillaGrpc_YRegistroHost_ExponenMoverEfectivoConLaBoveda()
    {
        var esc = Preparar(limiteCajaCentavos: 500_000L, saldoInicialTurnoCentavos: 100_000L);
        var servicio = CrearServicio();
        var servicioAbrir = CrearServicioAbrirTurno();
        var adaptador = new VentanillaGrpc(servicioAbrir, moverEfectivoBoveda: servicio);
        var metodo = typeof(VentanillaGrpc).GetMethod("MoverEfectivoConLaBoveda")!;
        var contexto = new ContextoGrpc(TestContext.Current.CancellationToken);

        var comandoId = Guid.CreateVersion7();
        var solicitud = CrearContrato("CajaOperativa.MoverEfectivoConLaBovedaSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
            ("sentido", "DOTACION"),
            ("monto", CrearContrato("Comun.Dinero", ("centavos", 25_000L))),
            ("turno_id", esc.TurnoId.ToString("D")),
            ("boveda_id", esc.BovedaId.ToString("D")));

        using (Establecer(esc.Cajero))
        {
            dynamic tarea = metodo.Invoke(adaptador, [solicitud, contexto])!;
            var respuesta = (IMessage)await tarea;
            Assert.True(LeerCampo<bool>(respuesta, "exito"));
            Assert.Equal("DOTACION", LeerCampo<string>(respuesta, "sentido"));
            Assert.Equal(125_000L, LeerCampo<long>(LeerCampo<IMessage>(respuesta, "saldo_turno_resultante"), "centavos"));
        }

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Configuration.Sources.Clear();
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(CrearFabricaParaPruebas());
        await using var aplicacion = builder.Build();
        RegistroServicios.Mapear(aplicacion, modulos);

        Assert.Contains(modulos, modulo => modulo is ModuloVentanilla);
        var rutas = ((IEndpointRouteBuilder)aplicacion).DataSources.SelectMany(fuente => fuente.Endpoints);
        Assert.Single(rutas.OfType<RouteEndpoint>(), ruta =>
            ruta.RoutePattern.RawText == "/sicafin.caja_operativa.v1.ServicioVentanilla/MoverEfectivoConLaBoveda");

        await using var ambito = aplicacion.Services.CreateAsyncScope();
        Assert.NotNull(ActivatorUtilities.CreateInstance<VentanillaGrpc>(ambito.ServiceProvider));
    }

    private ServicioMoverEfectivoConLaBoveda CrearServicio(IExportadorReporte? exportador = null)
    {
        var fabrica = CrearFabricaParaPruebas();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var consultaSql = new ConsultaSql(fabrica);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var sesion = new SesionActual();
        var sesiones = new SesionUsuarioRepositorio();
        var usuarios = new UsuarioRepositorio(consultaSql);
        var cajas = new CajaRepositorio();
        var turnos = new TurnoCajaRepositorio();
        var bovedas = new MovimientoBovedaRepositorio();
        var parametros = new ParametrosVigentes(consultaSql);
        var asientos = new AsientoContableRepositorio();
        var transacciones = new TransaccionRepositorio();
        var contabilizar = new Contabilizar(uow, sesion, traductor, TimeProvider.System, asientos, transacciones);

        return new ServicioMoverEfectivoConLaBoveda(
            ejecutor,
            sesion,
            sesiones,
            usuarios,
            cajas,
            turnos,
            bovedas,
            parametros,
            contabilizar,
            TimeProvider.System,
            exportador);
    }

    private ServicioAbrirTurno CrearServicioAbrirTurno()
    {
        var fabrica = CrearFabricaParaPruebas();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var usuarios = new UsuarioRepositorio(new ConsultaSql(fabrica));
        return new ServicioAbrirTurno(
            ejecutor,
            new CajaRepositorio(),
            new TurnoCajaRepositorio(),
            usuarios,
            new SesionUsuarioRepositorio(),
            new SesionActual());
    }

    private FabricaConexiones CrearFabricaParaPruebas()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private void AprobarSolicitud(Guid solicitudId, UsuarioPrueba supervisor)
    {
        using var cn = AbrirConexion();
        SesionDePrueba = supervisor.SesionId;
        cn.Execute(
            """
            UPDATE aud_solicitud_aprobacion
            SET estado = 'APROBADA', aprobador_id = @aprobador, fecha_resolucion = @ahora
            WHERE solicitud_aprobacion_id = @id;
            """,
            new { id = solicitudId.ToString("D"), aprobador = supervisor.Id.ToString("D"), ahora = Instante });
    }

    private Escenario Preparar(
        long limiteCajaCentavos = 500_000L,
        long saldoInicialTurnoCentavos = 100_000L,
        bool conTurnoAbierto = true,
        bool periodoCerrado = false,
        bool requiereDobleFirmaIngreso = false,
        long montoDobleFirmaIngresoCentavos = 0L)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

        var cajaId = Guid.CreateVersion7();
        var bovedaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO reg_provincia VALUES ('17', 'Pichincha');
            INSERT INTO reg_canton VALUES ('1701', '17', 'Quito');
            INSERT INTO reg_parroquia VALUES ('170101', '1701', 'Centro', 'URBANA');
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
            ) VALUES (
                @institucion, '1790000000001', 'Caja Comunal Prueba', 'COMUNAL', 'SEPS-PRB-001', '2023-01-01',
                'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@ejemplo.ec'
            );
            INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
            VALUES (@oficina, @institucion, '170101', 'OF-001', 'Calle Principal 123', 1);
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@caja, @oficina, 'VENTANILLA', @limite),
                   (@boveda, @oficina, 'FONDO', 50000000);
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicio, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodo, @ejercicio, 11, @estadoPeriodo);
            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @requiereDobleFirma,
                monto_doble_firma = @montoDobleFirma
            WHERE tipo_id = @tipoOrdenIngreso;
            """,
            new
            {
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                boveda = bovedaId.ToString("D"),
                limite = limiteCajaCentavos,
                ejercicio = ejercicioId.ToString("D"),
                periodo = periodoId.ToString("D"),
                estadoPeriodo = periodoCerrado ? "CERRADO" : "ABIERTO",
                requiereDobleFirma = requiereDobleFirmaIngreso ? 1 : 0,
                montoDobleFirma = montoDobleFirmaIngresoCentavos,
                tipoOrdenIngreso = TipoOrdenIngresoId,
            },
            tx);

        var cajero = SembrarUsuario(cn, tx, "cajero.d16", "1710000601", RolCajeroId);
        var supervisor = SembrarUsuario(cn, tx, "supervisor.d16", "1710000602", RolSupervisorId);

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolCajero, 'd1.mover_efectivo_con_la_boveda', 0),
                   (@rolCajero, 'd1.abrir_turno', 0);
            """,
            new { rolCajero = RolCajeroId },
            tx);

        if (conTurnoAbierto)
        {
            cn.Execute(
                """
                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turno, @caja, @cajero, @fecha, @saldoTurno, @saldoTurno, 'ABIERTO');
                """,
                new
                {
                    turno = turnoId.ToString("D"),
                    caja = cajaId.ToString("D"),
                    cajero = cajero.Id.ToString("D"),
                    fecha = Fecha,
                    saldoTurno = saldoInicialTurnoCentavos,
                },
                tx);
        }

        tx.Commit();
        return new Escenario(cajero, supervisor, cajaId, bovedaId, turnoId, periodoId, TipoEgresoGastoId);
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string documento,
        string rolId)
    {
        var personaId = Guid.CreateVersion7();
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @persona, 'N', 'C', @documento, 'Usuario', @nombre, '1990-05-15', 'M', 'SOLTERO', 'ECU', 'ECU',
                'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 120000, 0, @ahora
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (@usuario, @persona, @nombre, @hash, 0, 'ACTIVO', '2026-01-01');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuario, @rol, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @usuario, @ahora, '127.0.0.1', 'Caja prueba', 'EXITO', @huella);
            """,
            new
            {
                persona = personaId.ToString("D"),
                usuario = usuario.Id.ToString("D"),
                nombre,
                documento,
                hash = HashClavePrueba,
                rol = rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesion = usuario.SesionId.ToString("D"),
                ahora = Instante,
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba cajero) =>
        SesionActual.Establecer(cajero.Id, cajero.Nombre, cajero.SesionId, ["CAJERO"]);

    private static IMessage CrearContrato(string nombreCorto, params (string Campo, object Valor)[] campos)
    {
        var ensamblado = Assembly.Load("SICAFIN.Contratos");
        var tipo = ensamblado.GetType($"SICAFIN.Contratos.{nombreCorto}", throwOnError: true)!;
        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in campos)
        {
            tipo.GetProperty(Camel(campo))?.SetValue(instancia, valor);
        }

        return instancia;

        static string Camel(string snake) =>
            string.Concat(snake.Split('_').Select(s => char.ToUpperInvariant(s[0]) + s[1..]));
    }

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private sealed class ExportadorStub : IExportadorReporte
    {
        public int Invocaciones { get; private set; }

        public Task<Resultado<ArchivoSalida>> GenerarArchivo(
            TablaReporte tabla,
            FormatoSalida formato,
            CancellationToken ct = default)
        {
            Invocaciones++;
            var contenido = "%PDF-1.4\n%comprobante-boveda"u8.ToArray();
            var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
            return Task.FromResult(Resultado<ArchivoSalida>.Exito(
                new ArchivoSalida("comprobante-boveda.pdf", "application/pdf", contenido, huella)));
        }

        public Task<Resultado<MetadatosArchivoSalida>> ExportarEnFlujo(
            TablaReporte tabla,
            FormatoSalida formato,
            Stream destino,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<Resultado> Imprimir(TablaReporte tabla, string impresora, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class ContextoGrpc(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "MoverEfectivoConLaBoveda";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(1);
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => new("local", new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record Escenario(
        UsuarioPrueba Cajero,
        UsuarioPrueba Supervisor,
        Guid CajaId,
        Guid BovedaId,
        Guid TurnoId,
        Guid PeriodoId,
        string TipoEgresoGasto);
}
