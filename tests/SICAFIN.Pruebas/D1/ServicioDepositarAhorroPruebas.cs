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
using SICAFIN.Dominio.Regulacion;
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
[Trait("Historia", "SCRUM-46")]
public sealed class ServicioDepositarAhorroPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolSupervisorId = "6a31bf94-9685-5d93-bf99-96592be6a4ce";
    private const string TipoDepAhoId = "2dd7baee-1f47-547f-a714-53cb4ad3d8e7";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-1")]
    [Trait("Criterio", "SCRUM-46/CA-12")]
    [Trait("Criterio", "SCRUM-46/CA-14")]
    public async Task Depositar_FlujoPrincipalYReactivacion_PersisteTodoAtomicamenteYEmiteComprobante()
    {
        var esc = Preparar(estadoCuenta: "INACTIVA");
        var exportador = new ExportadorStub();
        var servicio = CrearServicio(exportador);
        var ct = TestContext.Current.CancellationToken;

        using var ambito = Establecer(esc.Cajero);

        var consulta = await servicio.ConsultarCuenta(
            new ConsultarCuentaDepositoConsulta(NumeroCuenta: esc.NumeroCuenta), ct);
        Assert.True(consulta.Exito, consulta.Error?.Mensaje);
        Assert.Equal(esc.CuentaId, consulta.Datos!.CuentaAhorroId);
        Assert.Equal("INACTIVA", consulta.Datos.EstadoCuenta);
        Assert.Equal(0L, consulta.Datos.SaldoContableCentavos);

        var comando = new DepositarAhorroComando(
            Guid.CreateVersion7(),
            esc.CuentaId,
            NumeroCuenta: null,
            MontoCentavos: 25_000L,
            TurnoId: esc.TurnoId,
            DocumentoSoporte: "DEP-0001");

        var respuesta = await servicio.Depositar(comando, ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var datos = Assert.IsType<DepositoAhorroDto>(respuesta.Datos);
        Assert.Equal(25_000L, datos.MontoCentavos);
        Assert.Equal(0L, datos.SaldoAnteriorCentavos);
        Assert.Equal(25_000L, datos.SaldoResultanteCentavos);
        Assert.Equal("ACTIVA", datos.EstadoCuentaResultante);
        Assert.NotNull(datos.ComprobantePdf);
        Assert.Equal(1, exportador.Invocaciones);

        using var cn = AbrirConexion();
        var saldoCuenta = cn.QuerySingle<(long Saldo, string Estado)>(
            "SELECT saldo_contable, estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") });
        Assert.Equal((25_000L, "ACTIVA"), saldoCuenta);
        Assert.Equal(25_000L, cn.ExecuteScalar<long>(
            "SELECT saldo FROM aho_saldo_componente WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE transaccion_id = @tx AND naturaleza = 'C' AND valor = 25000;",
            new { tx = datos.TransaccionId.ToString("D") }));
        Assert.Equal(125_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-2")]
    public async Task Depositar_AlcanzaUmbralLicitud_ExigeFormularioYLoRegistraEnMismaUnidadDeTrabajo()
    {
        var esc = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var sinFormulario = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 500_000L, esc.TurnoId), ct);
        Assert.True(sinFormulario.EsFallo);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", sinFormulario.Error.Codigo);

        var conFormulario = await servicio.Depositar(
            new DepositarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                500_000L,
                esc.TurnoId,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    BeneficiarioFinal: "Juan Perez Socio",
                    OrigenFondos: "Venta de cosecha agricola local",
                    DestinoFondos: "Ahorro familiar a la vista",
                    Forma: "EFECTIVO")),
            ct);

        Assert.True(conFormulario.Exito, conFormulario.Error?.Mensaje);
        Assert.NotNull(conFormulario.Datos!.FormularioLicitudId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pla_formulario_licitud WHERE transaccion_id = @tx;",
            new { tx = conFormulario.Datos.TransaccionId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-3")]
    [Trait("Criterio", "SCRUM-46/CA-6")]
    [Trait("Criterio", "SCRUM-46/CA-7")]
    public async Task Depositar_RegimenArranqueYSobreUmbralesPctAhoSocio_CumpleDec72()
    {
        var esc = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        // CA-7: LIM5_MIN_TOTAL_DEPOSITOS = 0 en semilla -> debajo de umbrales de arranque, registra y alerta.
        var bajoUmbrales = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 10_000L, esc.TurnoId), ct);
        Assert.True(bajoUmbrales.Exito, bajoUmbrales.Error?.Mensaje);
        Assert.True(bajoUmbrales.Datos!.AlertaRegimenArranque);
        Assert.Equal("100.00 %", bajoUmbrales.Datos.PorcentajeParticipacionSocio);
        Assert.Contains(bajoUmbrales.Datos.Alertas, a => a.Destinatario == "REPRESENTANTE_LEGAL");
        Assert.Contains(bajoUmbrales.Datos.Alertas, a => a.Destinatario == "ORGANO_CONTROL");

        // CA-3 / CA-6: Subir la caja sobre LIM5_MIN_SOCIOS_CON_SALDO (1) y LIM5_MIN_TOTAL_DEPOSITOS (5000).
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            ActualizarParametroVigente(cn, "LIM5_MIN_SOCIOS_CON_SALDO", 1L, "SOCIOS");
            ActualizarParametroVigente(cn, "LIM5_MIN_TOTAL_DEPOSITOS", 5_000L, "USD_CENTAVOS");
        }

        // Con saldo del socio 10_000 y total 10_000 (100% > 5%), cualquier deposito nuevo excede PCT_AHO_SOCIO.
        var rechazado = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 5_000L, esc.TurnoId), ct);

        Assert.True(rechazado.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteAhorroSocio, rechazado.Error.Codigo);
        Assert.Contains("Monto máximo admisible", rechazado.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-4")]
    public async Task Depositar_AlcanzaUmbralResu_RechazaYRegistraAlertaLavadoPendiente()
    {
        var esc = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 1_000_000L, esc.TurnoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM pla_alerta_lavado a
            JOIN pla_senal_alerta s ON s.senal_id = a.senal_id
            WHERE a.estado = 'PENDIENTE'
              AND s.codigo = 'RECHAZO_TOPE_RESU';
            """));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-5")]
    [Trait("Criterio", "SCRUM-46/CA-12")]
    public async Task Depositar_PeriodoContableCerrado_NoGrabaNada()
    {
        var esc = Preparar(periodoCerrado: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 15_000L, esc.TurnoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal(CodigosError.Con008, respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-8")]
    public async Task Depositar_CuentaCanceladaYDisparadoresBase_RetornanCodigoFuncionalSinTextoSql()
    {
        var esc = Preparar(estadoCuenta: "CANCELADA");
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 10_000L, esc.TurnoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal(CodigosError.Aho007, respuesta.Error.Codigo);
        Assert.DoesNotContain("aho_movimiento_ahorro", respuesta.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // Verifica traducción directa de disparador E-AHO-006 (saldo componente sin movimiento de respaldo).
        var traductor = new TraductorErrores();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var ex = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE aho_saldo_componente SET saldo = 99999 WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") }));
        var errorTraducido = traductor.Traducir(ex);
        Assert.Equal(CodigosError.Aho006, errorTraducido.Codigo);
        Assert.Equal(TipoError.Funcional, errorTraducido.Tipo);
        Assert.DoesNotContain("SQLite Error", errorTraducido.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-9")]
    public async Task Depositar_SinTurnoAbiertoDelCajero_RechazaYNoRegistra()
    {
        var esc = Preparar(conTurnoAbierto: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 10_000L), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-TES-TURNO-NO-ABIERTO", respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
    }

    [Theory]
    [InlineData(0L, "C", "E-AHO-MONTO-INVALIDO")]
    [InlineData(-500L, "C", "E-AHO-MONTO-INVALIDO")]
    [InlineData(10_000L, "D", "E-AHO-NATURALEZA-INVALIDA")]
    [Trait("Criterio", "SCRUM-46/CA-10")]
    public async Task Depositar_MontoNoPositivoONaturalezaDebito_RechazaEnDominioYAplicacion(
        long monto,
        string naturaleza,
        string codigoEsperado)
    {
        if (!string.Equals(naturaleza, "C", StringComparison.Ordinal))
        {
            var resDom = CuentaAhorro.ValidarNaturalezaDeposito(naturaleza);
            Assert.True(resDom.EsFallo);
            Assert.Equal("E-AHO-NATURALEZA-INVALIDA", resDom.Error.Codigo);
        }

        var esc = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, monto, esc.TurnoId, Naturaleza: naturaleza), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-11")]
    public async Task Depositar_MontoDesdeDobleFirma_ExigeAprobacionDeSupervisor()
    {
        var esc = Preparar();
        Guid solicitudAprobadaId;
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            cn.Execute(
                "UPDATE tes_tipo_transaccion SET requiere_doble_firma = 1, monto_doble_firma = 50000 WHERE tipo_id = @id;",
                new { id = TipoDepAhoId });

            solicitudAprobadaId = Guid.CreateVersion7();
            SesionDePrueba = esc.Cajero.SesionId;
            cn.Execute(
                """
                INSERT INTO aud_solicitud_aprobacion (
                    solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id, aprobador_id,
                    estado, fecha_solicitud, fecha_resolucion
                ) VALUES (
                    @id, 'D1.DepositarAhorro', 'tes_transaccion', @reg, @solicitante, NULL,
                    'PENDIENTE', @ahora, NULL
                );
                """,
                new
                {
                    id = solicitudAprobadaId.ToString("D"),
                    reg = esc.CuentaId.ToString("D"),
                    solicitante = esc.Cajero.Id.ToString("D"),
                    ahora = Instante,
                });
            SesionDePrueba = esc.Supervisor.SesionId;
            cn.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA', aprobador_id = @aprobador, fecha_resolucion = @ahora
                WHERE solicitud_aprobacion_id = @id;
                """,
                new
                {
                    id = solicitudAprobadaId.ToString("D"),
                    aprobador = esc.Supervisor.Id.ToString("D"),
                    ahora = Instante,
                });
        }

        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var sinAprobacion = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 60_000L, esc.TurnoId), ct);
        Assert.True(sinAprobacion.EsFallo);
        Assert.Equal(CodigosError.Tes013, sinAprobacion.Error.Codigo);

        var conAprobacion = await servicio.Depositar(
            new DepositarAhorroComando(
                Guid.CreateVersion7(),
                esc.CuentaId,
                null,
                60_000L,
                esc.TurnoId,
                SolicitudAprobacionId: solicitudAprobadaId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(conAprobacion.Exito, conAprobacion.Error?.Mensaje);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-13")]
    public async Task Depositar_ComandoRepetido_DevuelveResultadoOriginalSinDuplicarYDetectaConflicto()
    {
        var esc = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var comando = new DepositarAhorroComando(comandoId, esc.CuentaId, null, 20_000L, esc.TurnoId);

        using var ambito = Establecer(esc.Cajero);
        var primera = await servicio.Depositar(comando, ct);
        var repetida = await servicio.Depositar(comando, ct);
        var conflicto = await servicio.Depositar(comando with { MontoCentavos = 25_000L }, ct);

        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(repetida.Exito, repetida.Error?.Mensaje);
        Assert.Equal(primera.Datos!.TransaccionId, repetida.Datos!.TransaccionId);
        Assert.Equal(primera.Datos.MovimientoId, repetida.Datos.MovimientoId);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-46/CA-15")]
    public async Task Depositar_CambioParametroNormativoVigente_AplicaDeInmediatoSinTocarCodigo()
    {
        var esc = Preparar();
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            ActualizarParametroVigente(cn, "UMBRAL_LICITUD", 30_000L, "USD_CENTAVOS");
        }

        var respuesta = await servicio.Depositar(
            new DepositarAhorroComando(Guid.CreateVersion7(), esc.CuentaId, null, 35_000L, esc.TurnoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", respuesta.Error.Codigo);
    }

    private ServicioDepositarAhorro CrearServicio(IExportadorReporte? exportador = null)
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

        return new ServicioDepositarAhorro(
            ejecutor,
            uow,
            sesion,
            sesiones,
            usuarios,
            turnos,
            socios,
            cuentas,
            contabilizar,
            verificarLimites,
            controlLavado,
            traductor,
            exportador);
    }

    private Escenario Preparar(
        string estadoCuenta = "ACTIVA",
        bool conTurnoAbierto = true,
        bool periodoCerrado = false)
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
        var periodoId = Guid.CreateVersion7();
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
            VALUES (@periodo, @ejercicio, 11, @estadoPeriodo);
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrg, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', '2026-01-05T11:00:00.000Z', 10, 10, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucion, @sesionOrg, 'RES-001', 'OTRA', 'Designacion de oficial y aprobacion de ahorro', 10, 0, 0, 0);
            """,
            new
            {
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                ejercicio = ejercicioId.ToString("D"),
                periodo = periodoId.ToString("D"),
                estadoPeriodo = periodoCerrado ? "CERRADO" : "ABIERTO",
                organo = organoId.ToString("D"),
                sesionOrg = sesionOrgId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
            },
            tx);

        var cajero = SembrarUsuario(cn, tx, "cajero.d12", "1710000101", RolCajeroId);
        var supervisor = SembrarUsuario(cn, tx, "supervisor.d12", "1710000102", RolSupervisorId);
        var oficialPersonaId = SembrarPersona(cn, tx, "1710000103", "Oficial", "Cumplimiento");
        var socioPersonaId = SembrarPersona(cn, tx, "1710000104", "Juan", "Socio");

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolCajero, 'd1.depositar_ahorro', 0);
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
                @eval, @producto, 'Riesgo bajo de captacion a la vista', 'BAJO', 'Control de umbrales PLA y RESU', '2026-01-01'
            );
            INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, saldo_minimo)
            VALUES (@componente, @producto, 'VISTA', 1, 1, 0);
            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
            ) VALUES (
                @cuenta, @socio, @numeroCuenta, 'V', 'DA', '2026-01-15',
                0, 0, 0, 0, @estadoCuenta
            );
            INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo)
            VALUES (@cuenta, @componente, 0);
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
                cuenta = cuentaId.ToString("D"),
                numeroCuenta,
                estadoCuenta,
            },
            tx);

        if (conTurnoAbierto)
        {
            cn.Execute(
                """
                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turno, @caja, @cajero, @fecha, 100000, 100000, 'ABIERTO');
                """,
                new
                {
                    turno = turnoId.ToString("D"),
                    caja = cajaId.ToString("D"),
                    cajero = cajero.Id.ToString("D"),
                    fecha = Fecha,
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
            var contenido = "%PDF-1.4\n%comprobante"u8.ToArray();
            var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
            return Task.FromResult(Resultado<ArchivoSalida>.Exito(
                new ArchivoSalida("comprobante-deposito.pdf", "application/pdf", contenido, huella)));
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
