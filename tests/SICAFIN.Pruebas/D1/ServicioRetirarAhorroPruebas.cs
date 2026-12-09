using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D1;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-47")]
public sealed class ServicioRetirarAhorroPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolSupervisorId = "6a31bf94-9685-5d93-bf99-96592be6a4ce";
    private const string TipoCapitalizacionSeedId = "3a1d7d2a-3dda-5e6b-8272-dfc0c5c10c32";
    private const string TipoRetAhoId = "b2b741e1-404d-5647-8ca0-f06f78a8189f";
    private const string CuentaDebeSemillaId = "27b70578-b359-529a-ba71-b7841e92c041";
    private const string CuentaHaberSemillaId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string Fecha = "2026-11-26";
    private const string FechaSemillaAnterior = "2026-10-15";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-1")]
    [Trait("Criterio", "SCRUM-47/CA-8")]
    [Trait("Criterio", "SCRUM-47/CA-15")]
    [Trait("Criterio", "SCRUM-47/CA-17")]
    public async Task Retirar_FlujoPrincipalYEjemploHu009_PersisteAtomicamenteYEmiteComprobante()
    {
        // CA-8: saldo USD 350, mínimo USD 50, retiro USD 200 -> saldo USD 150 y comprobante.
        var esc = Preparar(
            saldoInicialCentavos: 35_000L,
            saldoMinimoCentavos: 5_000L,
            saldoInicialTurnoCentavos: 100_000L,
            estadoCuenta: "INACTIVA",
            requiereDobleFirma: false);
        var exportador = new ExportadorStub();
        var servicio = CrearServicio(exportador);
        var ct = TestContext.Current.CancellationToken;

        using var ambito = Establecer(esc.Cajero);

        var consulta = await servicio.ConsultarCuenta(
            new ConsultarCuentaRetiroConsulta(NumeroCuenta: esc.NumeroCuenta), ct);
        Assert.True(consulta.Exito, consulta.Error?.Mensaje);
        Assert.Equal(35_000L, consulta.Datos!.SaldoContableCentavos);
        Assert.Equal(5_000L, consulta.Datos.SaldoMinimoCentavos);
        Assert.Equal(30_000L, consulta.Datos.MontoMaximoRetirableCentavos);

        var respuesta = await servicio.Retirar(
            new RetirarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                NumeroCuenta: null,
                MontoCentavos: 20_000L,
                TurnoId: esc.TurnoId,
                DocumentoSoporte: "RET-0001"),
            ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var datos = Assert.IsType<RetiroAhorroDto>(respuesta.Datos);
        Assert.False(datos.PendienteDobleFirma);
        Assert.Equal(20_000L, datos.MontoCentavos);
        Assert.Equal(35_000L, datos.SaldoAnteriorCentavos);
        Assert.Equal(15_000L, datos.SaldoResultanteCentavos);
        Assert.Equal(10_000L, datos.MontoMaximoRetirableResultanteCentavos);
        Assert.Equal("ACTIVA", datos.EstadoCuentaResultante);
        Assert.NotNull(datos.ComprobantePdf);
        Assert.Equal(1, exportador.Invocaciones);

        using var cn = AbrirConexion();
        var saldoCuenta = cn.QuerySingle<(long Saldo, string Estado)>(
            "SELECT saldo_contable, estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") });
        Assert.Equal((15_000L, "ACTIVA"), saldoCuenta);
        Assert.Equal(15_000L, cn.ExecuteScalar<long>(
            "SELECT saldo FROM aho_saldo_componente WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE transaccion_id = @tx AND naturaleza = 'D' AND valor = 20000 AND saldo_resultante = 15000;",
            new { tx = datos.TransaccionId!.Value.ToString("D") }));
        Assert.Equal(80_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-2")]
    [Trait("Criterio", "SCRUM-47/CA-7")]
    [Trait("Criterio", "SCRUM-47/CA-9")]
    [Trait("Criterio", "SCRUM-47/CA-10")]
    [Trait("Criterio", "SCRUM-47/CA-13")]
    public async Task Retirar_DisponibleConBloqueoGaranteYSaldoMinimo_RechazaExcesoYPermiteHastaMaximo()
    {
        // CA-9 y CA-10: saldo USD 2.000, bloqueo GARANTE USD 600, mínimo USD 50 -> máximo retirable USD 1.350.
        var esc = Preparar(
            saldoInicialCentavos: 200_000L,
            saldoMinimoCentavos: 5_000L,
            saldoInicialTurnoCentavos: 200_000L,
            bloqueoGaranteCentavos: 60_000L,
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        // Dominio puro sin base (CA-7, CA-13).
        Assert.Equal(
            135_000L,
            CuentaAhorro.CalcularMontoMaximoRetirable(Dinero.DeCentavos(140_000L), Dinero.DeCentavos(5_000L)).Centavos);

        var consulta = await servicio.ConsultarCuenta(new ConsultarCuentaRetiroConsulta(esc.CuentaId), ct);
        Assert.True(consulta.Exito, consulta.Error?.Mensaje);
        Assert.Equal(60_000L, consulta.Datos!.SaldoBloqueadoCentavos);
        Assert.Equal(140_000L, consulta.Datos.SaldoDisponibleVistaCentavos);
        Assert.Equal(5_000L, consulta.Datos.SaldoMinimoCentavos);
        Assert.Equal(135_000L, consulta.Datos.MontoMaximoRetirableCentavos);

        // Excede disponible en 1 centavo -> rechaza antes de llegar a la base mostrando monto máximo retirable.
        var exceso = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 135_001L, esc.TurnoId), ct);
        Assert.True(exceso.EsFallo);
        Assert.Equal("E-AHO-SALDO-INSUFICIENTE", exceso.Error.Codigo);
        Assert.Contains("1,350.00", exceso.Error.Mensaje, StringComparison.Ordinal);

        // Retiro exacto de USD 1.350 -> procede y deja USD 650 contables (USD 600 bloqueados + USD 50 mínimo).
        var exacto = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 135_000L, esc.TurnoId), ct);
        Assert.True(exacto.Exito, exacto.Error?.Mensaje);
        Assert.Equal(65_000L, exacto.Datos!.SaldoResultanteCentavos);
        Assert.Equal(0L, exacto.Datos.MontoMaximoRetirableResultanteCentavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-3")]
    public async Task Retirar_AlcanzaUmbralLicitud_ExigeFormularioYLoRegistraEnMismaUnidadDeTrabajo()
    {
        var esc = Preparar(
            saldoInicialCentavos: 600_000L,
            saldoMinimoCentavos: 0L,
            saldoInicialTurnoCentavos: 600_000L,
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var sinFormulario = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 500_000L, esc.TurnoId), ct);
        Assert.True(sinFormulario.EsFallo);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", sinFormulario.Error.Codigo);

        var conFormulario = await servicio.Retirar(
            new RetirarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                500_000L,
                esc.TurnoId,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    BeneficiarioFinal: "Juan Socio Retiro",
                    OrigenFondos: "Ahorros propios acumulados",
                    DestinoFondos: "Compra de insumos agricolas",
                    Forma: "EFECTIVO")),
            ct);

        Assert.True(conFormulario.Exito, conFormulario.Error?.Mensaje);
        Assert.NotNull(conFormulario.Datos!.FormularioLicitudId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pla_formulario_licitud WHERE transaccion_id = @tx;",
            new { tx = conFormulario.Datos.TransaccionId!.Value.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-4")]
    [Trait("Criterio", "SCRUM-47/CA-5")]
    [Trait("Criterio", "SCRUM-47/CA-14")]
    public async Task Retirar_DobleFirma_ConfirmaPendienteValidaIntencionRechazoYConsumoUnico()
    {
        var esc = Preparar(
            saldoInicialCentavos: 100_000L,
            saldoMinimoCentavos: 0L,
            saldoInicialTurnoCentavos: 100_000L,
            requiereDobleFirma: true,
            montoDobleFirmaCentavos: 50_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        // CA-4: Sin SolicitudAprobacionId crea intención inmutable + solicitud PENDIENTE y libera escritor.
        var solicitudRes = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 60_000L, esc.TurnoId), ct);
        Assert.True(solicitudRes.Exito, solicitudRes.Error?.Mensaje);
        Assert.True(solicitudRes.Datos!.PendienteDobleFirma);
        var solicitudId = Assert.IsType<Guid>(solicitudRes.Datos.SolicitudAprobacionId);
        Assert.NotNull(solicitudRes.Datos.IntencionFinancieraId);

        // CA-5: Si el supervisor rechaza, no afecta saldo, turno ni diario financiero.
        var solicitudRechazadaRes = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 60_000L, esc.TurnoId), ct);
        var solicitudRechazadaId = solicitudRechazadaRes.Datos!.SolicitudAprobacionId!.Value;
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = esc.Supervisor.SesionId;
            cn.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'RECHAZADA', aprobador_id = @aprobador, fecha_resolucion = @ahora
                WHERE solicitud_aprobacion_id = @id;
                """,
                new { id = solicitudRechazadaId.ToString("D"), aprobador = esc.Supervisor.Id.ToString("D"), ahora = Instante });
        }

        var conRechazada = await servicio.Retirar(
            new RetirarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                60_000L,
                esc.TurnoId,
                SolicitudAprobacionId: solicitudRechazadaId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(conRechazada.EsFallo);
        Assert.Equal(CodigosError.Tes013, conRechazada.Error.Codigo);

        // Aprobar la primera solicitud por el supervisor.
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = esc.Supervisor.SesionId;
            cn.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA', aprobador_id = @aprobador, fecha_resolucion = @ahora
                WHERE solicitud_aprobacion_id = @id;
                """,
                new { id = solicitudId.ToString("D"), aprobador = esc.Supervisor.Id.ToString("D"), ahora = Instante });
        }

        // CA-14: Cambiar el monto frente a la intención aprobada exige otra solicitud.
        var montoAlterado = await servicio.Retirar(
            new RetirarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                61_000L,
                esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(montoAlterado.EsFallo);
        Assert.Equal("E-AUD-INTENCION-DISTINTA", montoAlterado.Error.Codigo);

        // Ejecución válida con otro ComandoId y la solicitud aprobada.
        var ejecutado = await servicio.Retirar(
            new RetirarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                60_000L,
                esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(ejecutado.Exito, ejecutado.Error?.Mensaje);
        Assert.False(ejecutado.Datos!.PendienteDobleFirma);
        Assert.Equal(40_000L, ejecutado.Datos.SaldoResultanteCentavos);

        // CA-14: Reutilizar la misma solicitud ya consumida debe rechazarse.
        var reutilizada = await servicio.Retirar(
            new RetirarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                60_000L,
                esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(reutilizada.EsFallo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-6")]
    [Trait("Criterio", "SCRUM-47/CA-15")]
    public async Task Retirar_PeriodoContableCerrado_NoGrabaNada()
    {
        var esc = Preparar(
            saldoInicialCentavos: 50_000L,
            saldoInicialTurnoCentavos: 50_000L,
            periodoCerrado: true,
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 15_000L, esc.TurnoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal(CodigosError.Con008, respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE naturaleza = 'D';"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-11")]
    public async Task Retirar_CuentaCanceladaBloqueadaYDisparadoresBase_RetornanCodigoFuncionalSinTextoSql()
    {
        var escCancelada = Preparar(
            saldoInicialCentavos: 20_000L,
            estadoCuenta: "CANCELADA",
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(escCancelada.Cajero);

        var respuesta = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), escCancelada.CuentaId, null, 10_000L, escCancelada.TurnoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal(CodigosError.Aho007, respuesta.Error.Codigo);
        Assert.DoesNotContain("aho_movimiento_ahorro", respuesta.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // Verifica traducción directa de disparador E-AHO-006 (saldo componente sin movimiento de respaldo).
        var traductor = new TraductorErrores();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var ex = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE aho_saldo_componente SET saldo = 99999 WHERE cuenta_ahorro_id = @id;",
            new { id = escCancelada.CuentaId.ToString("D") }));
        var errorTraducido = traductor.Traducir(ex);
        Assert.Equal(CodigosError.Aho006, errorTraducido.Codigo);
        Assert.Equal(TipoError.Funcional, errorTraducido.Tipo);
        Assert.DoesNotContain("SQLite Error", errorTraducido.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-12")]
    public async Task Retirar_SinTurnoAbiertoDelCajero_RechazaYNoRegistra()
    {
        var esc = Preparar(
            saldoInicialCentavos: 50_000L,
            conTurnoAbierto: false,
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.Retirar(
            new RetirarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 10_000L), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-TES-TURNO-NO-ABIERTO", respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE naturaleza = 'D';"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-47/CA-16")]
    public async Task Retirar_ComandoRepetido_DevuelveResultadoOriginalSinDuplicarYDetectaConflicto()
    {
        var esc = Preparar(
            saldoInicialCentavos: 80_000L,
            saldoInicialTurnoCentavos: 80_000L,
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var comando = new RetirarAhorroComando(comandoId, esc.CuentaId, null, 20_000L, esc.TurnoId);

        using var ambito = Establecer(esc.Cajero);
        var primera = await servicio.Retirar(comando, ct);
        var repetida = await servicio.Retirar(comando, ct);
        var conflicto = await servicio.Retirar(comando with { MontoCentavos = 25_000L }, ct);

        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(repetida.Exito, repetida.Error?.Mensaje);
        Assert.Equal(primera.Datos!.TransaccionId, repetida.Datos!.TransaccionId);
        Assert.Equal(primera.Datos.MovimientoId, repetida.Datos.MovimientoId);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE naturaleza = 'D';"));
    }

    private ServicioRetirarAhorro CrearServicio(IExportadorReporte? exportador = null)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var consultaSql = new ConsultaSql(fabrica);
        var parametros = new ParametrosVigentes(consultaSql);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var sesion = new SesionActual();
        var sesiones = new SesionUsuarioRepositorio();
        var usuarios = new UsuarioRepositorio(consultaSql);
        var turnos = new TurnoCajaRepositorio();
        var socios = new SocioRepositorio();
        var cuentas = new CuentaAhorroRepositorio();
        var contabilizar = new Contabilizar(
            uow,
            sesion,
            traductor,
            TimeProvider.System,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());
        var verificarLimites = new VerificarLimites(
            uow,
            parametros,
            new LimitesNormativosRepositorio(),
            traductor);
        var controlLavado = new ServicioControlLavadoEnEfectivo(
            ejecutor,
            uow,
            parametros,
            new ControlLavadoRepositorio(),
            new AlertaLavadoRepositorio(),
            new FormularioLicitudRepositorio(),
            sesiones,
            sesion,
            traductor,
            TimeProvider.System,
            verificarLimites);

        return new ServicioRetirarAhorro(
            ejecutor,
            uow,
            sesion,
            sesiones,
            usuarios,
            turnos,
            socios,
            cuentas,
            contabilizar,
            controlLavado,
            traductor,
            TimeProvider.System,
            exportador);
    }

    private Escenario Preparar(
        long saldoInicialCentavos = 50_000L,
        long saldoMinimoCentavos = 0L,
        long saldoInicialTurnoCentavos = 100_000L,
        long bloqueoGaranteCentavos = 0L,
        string estadoCuenta = "ACTIVA",
        bool conTurnoAbierto = true,
        bool periodoCerrado = false,
        bool requiereDobleFirma = false,
        long montoDobleFirmaCentavos = 0L)
    {
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var cuentaId = Guid.CreateVersion7();
        var numeroCuenta = "AHO-000001";
        var productoId = Guid.CreateVersion7();
        var componenteId = Guid.CreateVersion7();
        var evaluacionId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoOctId = Guid.CreateVersion7();
        var periodoNovId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var oficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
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
            VALUES (@caja, @oficina, 'VENTANILLA', 5000000);
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicio, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoOct, @ejercicio, 10, 'ABIERTO'),
                   (@periodoNov, @ejercicio, 11, @estadoPeriodo);
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrg, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', '2026-01-05T11:00:00.000Z', 10, 10, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucion, @sesionOrg, 'RES-001', 'OTRA', 'Designacion de oficial y aprobacion de ahorro', 10, 0, 0, 0);
            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @requiereDobleFirma,
                monto_doble_firma = @montoDobleFirma
            WHERE tipo_id = @tipoRetAho;
            """,
            new
            {
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                ejercicio = ejercicioId.ToString("D"),
                periodoOct = periodoOctId.ToString("D"),
                periodoNov = periodoNovId.ToString("D"),
                estadoPeriodo = periodoCerrado ? "CERRADO" : "ABIERTO",
                organo = organoId.ToString("D"),
                sesionOrg = sesionOrgId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
                requiereDobleFirma = requiereDobleFirma ? 1 : 0,
                montoDobleFirma = montoDobleFirmaCentavos,
                tipoRetAho = TipoRetAhoId,
            },
            tx);

        var cajero = SembrarUsuario(cn, tx, "cajero.d13", "1710000201", RolCajeroId);
        var supervisor = SembrarUsuario(cn, tx, "supervisor.d13", "1710000202", RolSupervisorId);
        var oficialPersonaId = SembrarPersona(cn, tx, "1710000203", "Oficial", "Cumplimiento");
        var socioPersonaId = SembrarPersona(cn, tx, "1710000204", "Juan", "Socio");

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolCajero, 'd1.retirar_ahorro', 0);
            INSERT INTO pla_contraparte (contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual, frecuencia_actualizacion_meses, ultima_actualizacion, desde)
            VALUES (@cpOficial, @personaOficial, 'EMPLEADO', 'BAJO', 12, '2026-01-01', '2026-01-01'),
                   (@cpSocio, @personaSocio, 'SOCIO', 'BAJO', 12, '2026-01-01', '2026-01-01');
            INSERT INTO pla_oficial_cumplimiento (
                oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                numero_calificacion_seps, fecha_calificacion, codigo_uafe, horas_capacitacion_pla
            ) VALUES (
                @oficial, @cpOficial, 'INTERNO', 'TITULAR', @resolucion,
                'SEPS-OC-2026-01', '2026-01-05', 'UAFE-001', 40
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socio, @personaSocio, 'SOC-0001', '2026-01-10', 'ACTIVO', 1);
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, evaluacion_riesgo_id, vigente_desde
            ) VALUES (
                @producto, 'AHORRO', 'AHO-VISTA', 'Ahorro a la vista', 'ACTIVO', 0, @eval, '2026-01-01'
            );
            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha
            ) VALUES (
                @eval, @producto, 'Riesgo bajo de captacion a la vista', 'BAJO', 'Control de umbrales PLA y retiros', '2026-01-01'
            );
            INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, saldo_minimo)
            VALUES (@componente, @producto, 'VISTA', 1, 1, @saldoMinimo);
            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
            ) VALUES (
                @cuenta, @socio, @numeroCuenta, 'V', 'DA', '2026-01-15',
                @saldoInicial, @bloqueoGarante, 0, 0, 'ACTIVA'
            );
            """,
            new
            {
                rolCajero = RolCajeroId,
                cpOficial = contraparteOficialId.ToString("D"),
                personaOficial = oficialPersonaId.ToString("D"),
                cpSocio = contraparteSocioId.ToString("D"),
                personaSocio = socioPersonaId.ToString("D"),
                oficial = oficialId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
                socio = socioId.ToString("D"),
                producto = productoId.ToString("D"),
                eval = evaluacionId.ToString("D"),
                componente = componenteId.ToString("D"),
                saldoMinimo = saldoMinimoCentavos,
                cuenta = cuentaId.ToString("D"),
                numeroCuenta,
                saldoInicial = saldoInicialCentavos,
                bloqueoGarante = bloqueoGaranteCentavos,
            },
            tx);

        if (saldoInicialCentavos > 0)
        {
            var asientoSeedId = Guid.CreateVersion7();
            var txSeedId = Guid.CreateVersion7();
            var movSeedId = Guid.CreateVersion7();

            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, periodo_contable_id, numero, tipo, origen, fecha, glosa, estado,
                    total_debe, total_haber, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asiento, @periodoOct, 'ASI-SEED-0001', 'DIARIO', 'AUTOMATICO', @fechaSeed, 'Saldo inicial prueba', 'BORRADOR',
                    @monto, @monto, @sistema, NULL, @hashAsiento
                );
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber)
                VALUES (@det1, @asiento, @cuentaDebe, @monto, 0),
                       (@det2, @asiento, @cuentaHaber, 0, @monto);
                UPDATE con_asiento_contable
                SET estado = 'APROBADO', aprobado_por = @sistema
                WHERE asiento_id = @asiento;
                """,
                new
                {
                    asiento = asientoSeedId.ToString("D"),
                    periodoOct = periodoOctId.ToString("D"),
                    fechaSeed = FechaSemillaAnterior,
                    monto = saldoInicialCentavos,
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                    hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoSeedId.ToByteArray())),
                    det1 = Guid.CreateVersion7().ToString("D"),
                    det2 = Guid.CreateVersion7().ToString("D"),
                    cuentaDebe = CuentaDebeSemillaId,
                    cuentaHaber = CuentaHaberSemillaId,
                },
                tx);

            SesionDePrueba = cajero.SesionId;
            cn.Execute(
                """
                INSERT INTO tes_transaccion (
                    transaccion_id, tipo_id, asiento_id, comprobante, valor, fecha_contable,
                    fecha_hora_real, estado, socio_id, registrado_por, hash_registro
                ) VALUES (
                    @txId, @tipoDep, @asiento, 'CMP-SEED-0001', @monto, @fechaSeed,
                    '2026-10-15T10:00:00.000Z', 'V', @socio, @cajero, @hashTx
                );
                INSERT INTO aho_movimiento_ahorro (
                    movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id, naturaleza,
                    valor, saldo_resultante, fecha_valor, secuencia_movimiento
                ) VALUES (
                    @movId, @txId, @cuenta, @componente, 'C',
                    @monto, @monto, @fechaSeed, 1
                );
                INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo)
                VALUES (@cuenta, @componente, @monto);
                """,
                new
                {
                    txId = txSeedId.ToString("D"),
                    tipoDep = TipoCapitalizacionSeedId,
                    asiento = asientoSeedId.ToString("D"),
                    monto = saldoInicialCentavos,
                    fechaSeed = FechaSemillaAnterior,
                    socio = socioId.ToString("D"),
                    cajero = cajero.Id.ToString("D"),
                    hashTx = Convert.ToHexStringLower(SHA256.HashData(txSeedId.ToByteArray())),
                    movId = movSeedId.ToString("D"),
                    cuenta = cuentaId.ToString("D"),
                    componente = componenteId.ToString("D"),
                },
                tx);
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        }
        else
        {
            cn.Execute(
                "INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo) VALUES (@cuenta, @componente, 0);",
                new { cuenta = cuentaId.ToString("D"), componente = componenteId.ToString("D") },
                tx);
        }

        if (!string.Equals(estadoCuenta, "ACTIVA", StringComparison.Ordinal))
        {
            cn.Execute(
                "UPDATE aho_cuenta_ahorro SET estado = @estado WHERE cuenta_ahorro_id = @cuenta;",
                new { estado = estadoCuenta, cuenta = cuentaId.ToString("D") },
                tx);
        }

        if (bloqueoGaranteCentavos > 0)
        {
            cn.Execute(
                """
                INSERT INTO aho_bloqueo_ahorro (
                    bloqueo_id, cuenta_ahorro_id, tipo, credito_id, valor, desde, hasta, estado
                ) VALUES (
                    @bloqueoId, @cuenta, 'GARANTE', NULL, @valor, '2026-10-20', NULL, 'VIGENTE'
                );
                """,
                new
                {
                    bloqueoId = Guid.CreateVersion7().ToString("D"),
                    cuenta = cuentaId.ToString("D"),
                    valor = bloqueoGaranteCentavos,
                },
                tx);
        }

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
        return new Escenario(cajero, supervisor, cajaId, turnoId, socioId, cuentaId, numeroCuenta);
    }

    private static Guid SembrarPersona(
        SqliteConnection cn,
        SqliteTransaction tx,
        string documento,
        string nombres,
        string apellidos)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @persona, 'N', 'C', @documento, @nombres, @apellidos, '1990-05-15', 'M', 'SOLTERO', 'ECU', 'ECU',
                'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 120000, 0, @ahora
            );
            """,
            new { persona = personaId.ToString("D"), documento, nombres, apellidos, ahora = Instante },
            tx);
        return personaId;
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string documento,
        string rolId)
    {
        var personaId = SembrarPersona(cn, tx, documento, "Usuario", nombre);
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre);
        cn.Execute(
            """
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
                usuario = usuario.Id.ToString("D"),
                persona = personaId.ToString("D"),
                nombre,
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

    private sealed class ExportadorStub : IExportadorReporte
    {
        public int Invocaciones { get; private set; }

        public Task<Resultado<ArchivoSalida>> GenerarArchivo(
            TablaReporte tabla,
            FormatoSalida formato,
            CancellationToken ct = default)
        {
            Invocaciones++;
            var contenido = "%PDF-1.4\n%comprobante-retiro"u8.ToArray();
            var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
            return Task.FromResult(Resultado<ArchivoSalida>.Exito(
                new ArchivoSalida("comprobante-retiro.pdf", "application/pdf", contenido, huella)));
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

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record Escenario(
        UsuarioPrueba Cajero,
        UsuarioPrueba Supervisor,
        Guid CajaId,
        Guid TurnoId,
        Guid SocioId,
        Guid CuentaId,
        string NumeroCuenta);
}
