using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.CreditoYCobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D6;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-95")]
public sealed class ServicioPrecancelarCreditoPruebas : BaseDePrueba
{
    private const string TipoPagoCreditoId = "9bd8766d-168c-5342-96c2-4f5f4cfe7f30";
    private const string SegmentoConsumoId = "bbfb78f8-c75f-59c3-9964-80402e2768a4";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private static int _secuencia;

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-1")]
    [Trait("Criterio", "SCRUM-95/CA-8")]
    [Trait("Criterio", "SCRUM-95/CA-9")]
    [Trait("Criterio", "SCRUM-95/CA-10")]
    public async Task PrecancelacionTotal_SinPenalidad_CancelaCreditoLiberaGarantiasYBloqueosYContabilizaAtomicamente()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(capitalTotalCentavos: 100_000L, interesDevengadoCentavos: 2_000L, conGarantiaYBloqueo: true);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        var sim = await servicio.SimularPrecancelacion(
            new SimularPrecancelacionConsulta(CreditoId: esc.CreditoId, Total: true),
            ct);
        Assert.True(sim.Exito);
        Assert.NotNull(sim.Datos);
        Assert.Equal(0L, sim.Datos.PenalidadCentavos);
        Assert.Equal(100_000L, sim.Datos.CapitalAbonadoCentavos);
        Assert.Equal(2_000L, sim.Datos.InteresDevengadoAlCorteCentavos);
        Assert.Equal(102_000L, sim.Datos.TotalAPagarCentavos);

        var cmd = new PrecancelarCreditoComando(
            Guid.CreateVersion7(),
            CreditoId: esc.CreditoId,
            Total: true,
            TurnoId: esc.TurnoId,
            DocumentoSoporte: "PREC-001");

        var res = await servicio.Precancelar(cmd, ct);
        Assert.True(res.Exito);
        Assert.NotNull(res.Datos);
        Assert.False(res.Datos.PendienteDobleFirma);
        Assert.Equal(0L, res.Datos.PenalidadCentavos);
        Assert.Equal(0L, res.Datos.SaldoCapitalResultanteCentavos);
        Assert.Equal("CANCELADO", res.Datos.EstadoCreditoResultante);
        Assert.Equal(1, res.Datos.GarantiasRealesLiberadas);
        Assert.Equal(1, res.Datos.BloqueosAhorroLiberados);
        Assert.Equal(20_000L, res.Datos.MontoBloqueosLiberadosCentavos);

        // Idempotencia (CA-9).
        var repetido = await servicio.Precancelar(cmd, ct);
        Assert.True(repetido.Exito);
        Assert.Equal(res.Datos.PrecancelacionId, repetido.Datos!.PrecancelacionId);

        using var cn = AbrirConexion();
        Assert.Equal("CANCELADO", cn.ExecuteScalar<string>(
            "SELECT estado FROM cre_credito WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal("LIBERADO", cn.ExecuteScalar<string>(
            "SELECT estado FROM aho_bloqueo_ahorro WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaBloqueoId!.Value.ToString("D") }));
        Assert.NotNull(cn.ExecuteScalar<string?>(
            "SELECT hasta FROM cre_credito_garantia WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_cancelacion_anticipada;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-1")]
    [Trait("Criterio", "SCRUM-95/CA-8")]
    public async Task PrecancelacionParcial_ReducePlazo_RecalculaTablaYMantieneCreditoVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(capitalTotalCentavos: 200_000L, interesDevengadoCentavos: 0L, numeroCuotas: 4);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        var res = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: false,
                MontoAbonoCapitalCentavos: 100_000L,
                Recalculo: "REDUCE_PLAZO",
                TurnoId: esc.TurnoId),
            ct);

        Assert.True(res.Exito);
        Assert.NotNull(res.Datos);
        Assert.False(res.Datos.Total);
        Assert.Equal("REDUCE_PLAZO", res.Datos.Recalculo);
        Assert.Equal(100_000L, res.Datos.SaldoCapitalResultanteCentavos);
        Assert.Equal("VIGENTE", res.Datos.EstadoCreditoResultante);
        Assert.Equal(0, res.Datos.GarantiasRealesLiberadas);

        using var cn = AbrirConexion();
        var cuotasPendientes = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_cuota_credito WHERE credito_id = @id AND estado = 'PENDIENTE';",
            new { id = esc.CreditoId.ToString("D") });
        Assert.True(cuotasPendientes is > 0 and < 4);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-6")]
    public async Task TurnoCaja_ExigeTurnoAbiertoEnEfectivoYNoLoExigeSinEfectivo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(capitalTotalCentavos: 50_000L, interesDevengadoCentavos: 0L, conTurnoAbierto: false);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        // Con efectivo (PAGO_CRE) y sin turno abierto -> rechazado (R-01).
        var sinTurnoEfectivo = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true),
            ct);
        Assert.False(sinTurnoEfectivo.Exito);
        Assert.Equal("E-TES-TURNO-NO-ABIERTO", sinTurnoEfectivo.Error!.Codigo);

        // Con tipo sin efectivo (TRANSF_AHO, afecta_efectivo = 0) y sin turno -> éxito (CA-6).
        var sinEfectivo = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                CodigoTipoTransaccion: "TRANSF_AHO"),
            ct);
        Assert.True(sinEfectivo.Exito);
        Assert.NotNull(sinEfectivo.Datos);
        Assert.Null(sinEfectivo.Datos.TurnoId);
        Assert.Equal("CANCELADO", sinEfectivo.Datos.EstadoCreditoResultante);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-2")]
    [Trait("Criterio", "SCRUM-95/CA-11")]
    public async Task ControlPlaLicitud_DesdeUmbralVigente_ExigeYPersisteFormulario()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(capitalTotalCentavos: 300_000L, interesDevengadoCentavos: 0L);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        // Cambiar UMBRAL_LICITUD a USD 2.500 (250_000 centavos) sin tocar código (CA-11).
        using (var cn = AbrirConexion())
        {
            ActualizarParametroVigente(cn, "UMBRAL_LICITUD", 250_000L, "USD_CENTAVOS");
        }

        // Sin formulario de licitud -> rechazado (CA-2).
        var sinLicitud = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId),
            ct);
        Assert.False(sinLicitud.Exito);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", sinLicitud.Error!.Codigo);

        // Con formulario de licitud -> éxito y persiste pla_formulario_licitud.
        var conLicitud = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    BeneficiarioFinal: "Juan Socio",
                    OrigenFondos: "Venta de cosecha de café",
                    DestinoFondos: "Cancelación anticipada de crédito",
                    Forma: "EFECTIVO")),
            ct);
        Assert.True(conLicitud.Exito);
        Assert.NotNull(conLicitud.Datos!.FormularioLicitudId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-3")]
    [Trait("Criterio", "SCRUM-95/CA-11")]
    public async Task ControlPlaEfectivoMaximo_RechazaYGeneraAlertaParaOficialDeCumplimiento()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(capitalTotalCentavos: 400_000L, interesDevengadoCentavos: 0L);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        // Bajar EFECTIVO_MAXIMO a USD 3.500 (350_000 centavos) sin tocar código (CA-11).
        using (var cn = AbrirConexion())
        {
            ActualizarParametroVigente(cn, "EFECTIVO_MAXIMO", 350_000L, "USD_CENTAVOS");
        }

        var rechazado = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId),
            ct);
        Assert.False(rechazado.Exito);

        using (var cn = AbrirConexion())
        {
            Assert.Equal("VIGENTE", cn.ExecuteScalar<string>(
                "SELECT estado FROM cre_credito WHERE credito_id = @id;",
                new { id = esc.CreditoId.ToString("D") }));
            Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;") >= 1);
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_bloqueo_ahorro WHERE tipo = 'RETENCION_PLA';"));
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-4")]
    [Trait("Criterio", "SCRUM-95/CA-8")]
    public async Task PeriodoContableCerrado_NoGrabaTransaccionNiPrecancelacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(capitalTotalCentavos: 50_000L, interesDevengadoCentavos: 0L, periodoCerrado: true);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        var res = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId),
            ct);
        Assert.False(res.Exito);

        using var cn = AbrirConexion();
        Assert.Equal("VIGENTE", cn.ExecuteScalar<string>(
            "SELECT estado FROM cre_credito WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_cancelacion_anticipada;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-7")]
    public async Task DobleFirma_DesdeMontoConfigurado_EsperaAprobacionSupervisorYCompletaTrasAprobar()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(
            capitalTotalCentavos: 80_000L,
            interesDevengadoCentavos: 0L,
            requiereDobleFirma: true,
            montoDobleFirmaCentavos: 50_000L);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        var pendiente = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId),
            ct);
        Assert.True(pendiente.Exito);
        Assert.True(pendiente.Datos!.PendienteDobleFirma);
        Assert.NotNull(pendiente.Datos.SolicitudAprobacionId);

        var solicitudId = pendiente.Datos.SolicitudAprobacionId!.Value;
        var sesionPrevia = SesionDePrueba;
        try
        {
            SesionDePrueba = esc.Supervisor.SesionId;
            using var cn = AbrirConexion();
            cn.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA',
                    aprobador_id = @supervisor,
                    fecha_resolucion = @ahora
                WHERE solicitud_aprobacion_id = @solicitudId;
                """,
                new
                {
                    supervisor = esc.Supervisor.Id.ToString("D"),
                    ahora = Instante,
                    solicitudId = solicitudId.ToString("D"),
                });
        }
        finally
        {
            SesionDePrueba = sesionPrevia;
        }

        var completado = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(completado.Exito);
        Assert.False(completado.Datos!.PendienteDobleFirma);
        Assert.Equal("CANCELADO", completado.Datos.EstadoCreditoResultante);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-95/CA-5")]
    public async Task DisparadoresBase_SeTraducenAErrorFuncionalConCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(capitalTotalCentavos: 50_000L, interesDevengadoCentavos: 0L);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Oficial);

        // Tipo de transacción no permitido por norma (MULTA tiene permitida_norma = 0).
        var noPermitido = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId,
                CodigoTipoTransaccion: "MULTA"),
            ct);
        Assert.False(noPermitido.Exito);
        Assert.Equal(CodigosError.Tes010, noPermitido.Error!.Codigo);

        // Completar precancelación y verificar que trigger de inmutabilidad en cre_cancelacion_anticipada traduce a E-*.
        var ok = await servicio.Precancelar(
            new PrecancelarCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                Total: true,
                TurnoId: esc.TurnoId),
            ct);
        Assert.True(ok.Exito);

        var traductor = new TraductorErrores();
        using var cn = AbrirConexion();
        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "DELETE FROM cre_cancelacion_anticipada WHERE precancelacion_id = @id;",
                new { id = ok.Datos!.PrecancelacionId!.Value.ToString("D") }));
        var err = traductor.Traducir(exDelete);
        Assert.Equal(TipoError.Funcional, err.Tipo);
        Assert.StartsWith("E-", err.Codigo, StringComparison.Ordinal);
    }

    private ServicioPrecancelarCredito CrearServicio()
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

        return new ServicioPrecancelarCredito(
            ejecutor,
            uow,
            sesion,
            sesiones,
            usuarios,
            new TurnoCajaRepositorio(),
            new SocioRepositorio(),
            new CreditoRepositorio(),
            new PagoCreditoRepositorio(),
            new CobranzaRepositorio(),
            new GarantiaCreditoRepositorio(),
            new CuentaAhorroRepositorio(),
            new BloqueoAhorroRepositorio(),
            parametros,
            contabilizar,
            controlLavado,
            traductor,
            TimeProvider.System);
    }

    private EscenarioD62 Preparar(
        long capitalTotalCentavos,
        long interesDevengadoCentavos,
        int numeroCuotas = 2,
        bool conTurnoAbierto = true,
        bool periodoCerrado = false,
        bool requiereDobleFirma = false,
        long montoDobleFirmaCentavos = 0L,
        bool conGarantiaYBloqueo = false)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

        var seq = Interlocked.Increment(ref _secuencia);
        var sufijo = $"{seq:D4}{Guid.CreateVersion7().ToString("N")[^6..]}";
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();
        Guid? cuentaBloqueoId = null;

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        SemillaContablePrueba.AsegurarTodoBase(cn, tx);

        var rolOficialId = cn.QuerySingle<string>("SELECT rol_id FROM aud_rol WHERE nombre = 'OFICIAL_CREDITO' LIMIT 1;", transaction: tx);
        var rolSupervisorId = cn.QuerySingle<string>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR' LIMIT 1;", transaction: tx);

        var oficial = SembrarUsuario(cn, tx, $"oficial.d62.{sufijo}", $"171{seq:D7}", rolOficialId);
        var supervisor = SembrarUsuario(cn, tx, $"super.d62.{sufijo}", $"172{seq:D7}", rolSupervisorId);
        var oficialPlaPersonaId = SembrarPersona(cn, tx, $"173{seq:D7}", "Oficial", "Cumplimiento");
        var socioPersonaId = SembrarPersona(cn, tx, $"174{seq:D7}", "Juan", "Socio");

        var tasaMaximaSegmento = cn.QuerySingle<long>(
            """
            SELECT tasa_efectiva_maxima
            FROM cre_tasa_maxima
            WHERE segmento_id = @seg
              AND vigente_desde <= '2026-11-05'
              AND (vigente_hasta IS NULL OR vigente_hasta >= '2026-11-05')
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """,
            new { seg = SegmentoConsumoId },
            tx);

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
            VALUES (@periodo, @ejercicio, 11, @estadoPeriodo);

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrg, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', '2026-01-05T11:00:00.000Z', 10, 10, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucion, @sesionOrg, @numRes, 'CREDITO', 'Aprobacion credito prueba D6.2', 10, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo) VALUES (@manualId, 'CREDITO');
            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucion, '2026-01-05');

            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @requiereDobleFirma,
                monto_doble_firma = @montoDobleFirma
            WHERE tipo_id = @tipoPago;

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolOficial, @permiso, 0);

            INSERT INTO pla_contraparte (contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual, frecuencia_actualizacion_meses, ultima_actualizacion, desde)
            VALUES (@cpOficial, @personaOficial, 'EMPLEADO', 'BAJO', 12, '2026-01-01', '2026-01-01'),
                   (@cpSocio, @personaSocio, 'SOCIO', 'BAJO', 12, '2026-01-01', '2026-01-01');
            INSERT INTO pla_oficial_cumplimiento (
                oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                numero_calificacion_seps, fecha_calificacion, codigo_uafe, horas_capacitacion_pla
            ) VALUES (
                @oficialPla, @cpOficial, 'INTERNO', 'TITULAR', @resolucion,
                'SEPS-OC-2026-01', '2026-01-05', 'UAFE-001', 40
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socio, @personaSocio, @numeroSocio, '2026-01-10', 'ACTIVO', 1);

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodId, 'CREDITO', @codProd, 'Microcredito D6.2', 'EN_EVALUACION', 0, @resolucion, '2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @prodId, 'Riesgo crediticio', 'MEDIO', 'Control', @resolucion, '2026-01-05');
            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;
            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@prodId, @segId, 'Credito Consumo D6.2', 'FRANCES', 120000, 5000000, 36, 0, 0, @resolucion);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solId, @socio, @prodId, @versionManualId, @capital, @numCuotas,
                'Capital de trabajo', @capital, 20000, 0, @resolucion, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
                destino_financiero, actividad_destino, parroquia_destino_id, clase_garantia,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                fecha_desembolso, tasa_maxima_aplicada, interes_devengado, saldo_capital, capital_vencido,
                dias_mora, estado_cartera, estado
            ) VALUES (
                @credId, @numOp, @solId, @socio, @prodId, @capital, @numCuotas,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CREDITO', 'NA',
                'CONSUMO', 'GENERAL', '170101', 'GQ',
                '2026-11-05', '2027-03-26', 120000, 126825,
                '2026-11-05', @tasaMax, @interes, @capital, 0,
                0, 'POR_VENCER', 'VIGENTE'
            );

            INSERT INTO cre_titulo_credito (titulo_id, credito_id, tipo, numero, fecha_suscripcion, custodio)
            VALUES (@tituloId, @credId, 'PAGARE', @numPagare, '2026-11-05', 'Boveda Central');
            """,
            new
            {
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                ejercicio = ejercicioId.ToString("D"),
                periodo = periodoId.ToString("D"),
                estadoPeriodo = periodoCerrado ? "CERRADO" : "ABIERTO",
                fecha = Fecha,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                ahora = Instante,
                organo = organoId.ToString("D"),
                sesionOrg = sesionOrgId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
                numRes = $"RES-D62-{sufijo}",
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                requiereDobleFirma = requiereDobleFirma ? 1 : 0,
                montoDobleFirma = montoDobleFirmaCentavos,
                tipoPago = TipoPagoCreditoId,
                rolOficial = rolOficialId,
                permiso = ServicioPrecancelarCredito.PermisoPrecancelarCredito,
                cpOficial = Guid.CreateVersion7().ToString("D"),
                personaOficial = oficialPlaPersonaId.ToString("D"),
                cpSocio = Guid.CreateVersion7().ToString("D"),
                personaSocio = socioPersonaId.ToString("D"),
                oficialPla = Guid.CreateVersion7().ToString("D"),
                socio = socioId.ToString("D"),
                numeroSocio = $"SOC-D62-{sufijo}",
                prodId = productoId.ToString("D"),
                codProd = $"PROD-D62-{sufijo}",
                evalId = evalId.ToString("D"),
                segId = SegmentoConsumoId,
                solId = solicitudId.ToString("D"),
                credId = creditoId.ToString("D"),
                numOp = $"OP-D62-{sufijo}",
                tasaMax = tasaMaximaSegmento,
                capital = capitalTotalCentavos,
                interes = interesDevengadoCentavos,
                numCuotas = numeroCuotas,
                tituloId = Guid.CreateVersion7().ToString("D"),
                numPagare = $"PAG-D62-{sufijo}",
            },
            tx);

        // Sembrar cuotas futuras.
        var capPorCuota = capitalTotalCentavos / numeroCuotas;
        var resto = capitalTotalCentavos - (capPorCuota * numeroCuotas);
        for (var i = 1; i <= numeroCuotas; i++)
        {
            var cap = i == numeroCuotas ? capPorCuota + resto : capPorCuota;
            var venc = new DateOnly(2026, 11, 26).AddMonths(i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            cn.Execute(
                """
                INSERT INTO cre_cuota_credito (cuota_id, credito_id, numero, vencimiento, capital, interes, capital_pagado, interes_pagado, estado)
                VALUES (@cuotaId, @credId, @numero, @vencimiento, @capital, 1000, 0, 0, 'PENDIENTE');
                """,
                new
                {
                    cuotaId = Guid.CreateVersion7().ToString("D"),
                    credId = creditoId.ToString("D"),
                    numero = i,
                    vencimiento = venc,
                    capital = cap,
                },
                tx);
        }

        if (conTurnoAbierto)
        {
            cn.Execute(
                """
                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turnoId, @cajaId, @cajeroId, @fecha, 50000, 50000, 'ABIERTO');
                """,
                new
                {
                    turnoId = turnoId.ToString("D"),
                    cajaId = cajaId.ToString("D"),
                    cajeroId = oficial.Id.ToString("D"),
                    fecha = Fecha,
                },
                tx);
        }

        if (conGarantiaYBloqueo)
        {
            var garantiaId = Guid.CreateVersion7();
            var cuentaId = Guid.CreateVersion7();
            cuentaBloqueoId = cuentaId;

            cn.Execute(
                """
                INSERT INTO cre_garantia_real (
                    garantia_id, tipo, numero_registro, persona_propietaria_id, descripcion,
                    valor_avaluo, valor_realizacion, fecha_avaluo, perito
                ) VALUES (
                    @garantiaId, 'A13', @numReg, @propietario, 'Terreno rural',
                    300000, 240000, '2026-11-01', 'Perito Prueba'
                );
                INSERT INTO cre_credito_garantia (credito_id, garantia_id, valor_cubierto, desde, hasta)
                VALUES (@credId, @garantiaId, 100000, '2026-11-05', NULL);

                INSERT INTO aho_cuenta_ahorro (
                    cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito,
                    fecha_apertura, saldo_contable, saldo_bloqueado, interes_acumulado, estado
                ) VALUES (
                    @cuentaId, @socioId, @numCuenta, 'V', 'DA',
                    '2026-01-15', 50000, 20000, 0, 'ACTIVA'
                );
                INSERT INTO aho_bloqueo_ahorro (
                    bloqueo_id, cuenta_ahorro_id, tipo, credito_id, valor, desde, hasta, estado
                ) VALUES (
                    @bloqueoId, @cuentaId, 'ENCAJE_CREDITO', @credId, 20000, '2026-11-05', NULL, 'VIGENTE'
                );
                """,
                new
                {
                    garantiaId = garantiaId.ToString("D"),
                    numReg = $"REG-D62-{sufijo}",
                    propietario = socioPersonaId.ToString("D"),
                    credId = creditoId.ToString("D"),
                    cuentaId = cuentaId.ToString("D"),
                    numCuenta = $"CTA-D62-{sufijo}",
                    socioId = socioId.ToString("D"),
                    bloqueoId = Guid.CreateVersion7().ToString("D"),
                },
                tx);
        }

        tx.Commit();
        return new EscenarioD62(oficial, supervisor, creditoId, conTurnoAbierto ? turnoId : null, cuentaBloqueoId);
    }

    private static Guid SembrarPersona(SqliteConnection cn, SqliteTransaction tx, string documento, string nombres, string apellidos)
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

    private static UsuarioPrueba SembrarUsuario(SqliteConnection cn, SqliteTransaction tx, string nombre, string documento, string rolId)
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
            VALUES (@sesion, @usuario, @ahora, '127.0.0.1', 'Prueba D6.2', 'EXITO', @huella);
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

    private static void ActualizarParametroVigente(SqliteConnection cn, string codigo, long nuevoValor, string unidad)
    {
        var articuloId = cn.QuerySingle<string>(
            "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = @codigo AND vigente_hasta IS NULL LIMIT 1;",
            new { codigo });
        cn.Execute(
            "UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-25' WHERE codigo = @codigo AND vigente_hasta IS NULL;",
            new { codigo });
        cn.Execute(
            """
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
            VALUES (@id, @articuloId, @codigo, @valor, @unidad, '2026-11-26', @ahora);
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                articuloId,
                codigo,
                valor = nuevoValor,
                unidad,
                ahora = Instante,
            });
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, ["OFICIAL_CREDITO"]);

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record EscenarioD62(
        UsuarioPrueba Oficial,
        UsuarioPrueba Supervisor,
        Guid CreditoId,
        Guid? TurnoId,
        Guid? CuentaBloqueoId);
}
