using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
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
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-56")]
public sealed class ServicioCobrarCargoDelSocioPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolSupervisorId = "6a31bf94-9685-5d93-bf99-96592be6a4ce";
    private const string TipoCuotaSocioId = "bc78c104-0198-55d6-8477-af76cd61f8f5";
    private const string CuentaDebeSemillaId = "27b70578-b359-529a-ba71-b7841e92c041";
    private const string CuentaHaberSemillaId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-1")]
    [Trait("Criterio", "SCRUM-56/CA-8")]
    [Trait("Criterio", "SCRUM-56/CA-10")]
    public async Task CobrarCargo_ConsultaYPagoParcialYTotal_PersisteAtomicamenteYEncadenaBitacora()
    {
        var esc = Preparar(valorCargoCentavos: 10_000L, saldoInicialTurnoCentavos: 50_000L);
        var exportador = new ExportadorStub();
        var servicio = CrearServicio(exportador);
        var ct = TestContext.Current.CancellationToken;

        using var ambito = Establecer(esc.Cajero);

        var consulta = await servicio.ConsultarCargos(
            new ConsultarCargosSocioConsulta(NumeroSocio: esc.NumeroSocio), ct);
        Assert.True(consulta.Exito);
        Assert.NotNull(consulta.Datos);
        Assert.Single(consulta.Datos.Cargos);
        Assert.Equal(esc.CargoSocioId, consulta.Datos.Cargos[0].CargoSocioId);
        Assert.Equal(10_000L, consulta.Datos.Cargos[0].SaldoPendienteCentavos);

        var parcial = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(
                Guid.CreateVersion7(),
                esc.CargoSocioId,
                MontoCentavos: 4_000L,
                TurnoId: esc.TurnoId,
                DocumentoSoporte: "REC-0001"),
            ct);

        Assert.True(parcial.Exito);
        Assert.NotNull(parcial.Datos);
        Assert.False(parcial.Datos.PendienteDobleFirma);
        Assert.Equal(4_000L, parcial.Datos.MontoCobradoCentavos);
        Assert.Equal(4_000L, parcial.Datos.PagadoResultanteCentavos);
        Assert.Equal(6_000L, parcial.Datos.SaldoPendienteResultanteCentavos);
        Assert.Equal("PENDIENTE", parcial.Datos.EstadoCargoResultante);
        Assert.NotNull(parcial.Datos.ComprobantePdf);
        Assert.Equal(1, exportador.Invocaciones);

        var total = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(
                Guid.CreateVersion7(),
                esc.CargoSocioId,
                MontoCentavos: 6_000L,
                TurnoId: esc.TurnoId,
                DocumentoSoporte: "REC-0002"),
            ct);

        Assert.True(total.Exito);
        Assert.NotNull(total.Datos);
        Assert.Equal(4_000L, total.Datos.PagadoAnteriorCentavos);
        Assert.Equal(10_000L, total.Datos.PagadoResultanteCentavos);
        Assert.Equal(0L, total.Datos.SaldoPendienteResultanteCentavos);
        Assert.Equal("PAGADO", total.Datos.EstadoCargoResultante);

        using var cn = AbrirConexion();
        var estadoCargo = cn.QuerySingle<(long Pagado, string Estado)>(
            "SELECT pagado, estado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = esc.CargoSocioId.ToString("D") });
        Assert.Equal((10_000L, "PAGADO"), estadoCargo);
        Assert.Equal(60_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-2")]
    public async Task CobrarCargo_AlcanzaUmbralLicitud_ExigeFormularioYLoRegistraEnMismaUnidadDeTrabajo()
    {
        var esc = Preparar(valorCargoCentavos: 500_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var sinFormulario = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 500_000L, esc.TurnoId), ct);
        Assert.True(sinFormulario.EsFallo);
        Assert.NotNull(sinFormulario.Error);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", sinFormulario.Error.Codigo);

        var conFormulario = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(
                Guid.CreateVersion7(),
                esc.CargoSocioId,
                500_000L,
                esc.TurnoId,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    BeneficiarioFinal: "Juan Socio",
                    OrigenFondos: "Ingresos comerciales locales",
                    DestinoFondos: "Pago de cuota extraordinaria de socio",
                    Forma: "EFECTIVO")),
            ct);

        Assert.True(conFormulario.Exito);
        Assert.NotNull(conFormulario.Datos);
        Assert.NotNull(conFormulario.Datos.FormularioLicitudId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pla_formulario_licitud WHERE transaccion_id = @tx;",
            new { tx = conFormulario.Datos.TransaccionId!.Value.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-3")]
    public async Task CobrarCargo_AlcanzaEfectivoMaximoIndividualOAcumulado_RechazaYGeneraAlertaOficial()
    {
        var esc = Preparar(valorCargoCentavos: 2_000_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        // Intento individual >= EFECTIVO_MAXIMO (USD 10,000 en semilla) -> E-PLA-EFECTIVO-MAXIMO.
        var individual = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 1_000_000L, esc.TurnoId), ct);

        Assert.True(individual.EsFallo);
        Assert.NotNull(individual.Error);
        Assert.Equal("E-PLA-EFECTIVO-MAXIMO", individual.Error.Codigo);

        // Pago previo de USD 9,000 + nuevo intento de USD 1,000 >= EFECTIVO_MAXIMO en ventana -> E-PLA-FRACCIONAMIENTO.
        var primero = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(
                Guid.CreateVersion7(),
                esc.CargoSocioId,
                900_000L,
                esc.TurnoId,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    BeneficiarioFinal: "Juan Socio",
                    OrigenFondos: "Ahorros personales",
                    DestinoFondos: "Pago parcial de cargo",
                    Forma: "EFECTIVO")),
            ct);
        Assert.True(primero.Exito);

        var segundo = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 100_000L, esc.TurnoId), ct);

        Assert.True(segundo.EsFallo);
        Assert.NotNull(segundo.Error);
        Assert.Equal("E-PLA-FRACCIONAMIENTO", segundo.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(900_000L, cn.ExecuteScalar<long>(
            "SELECT pagado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = esc.CargoSocioId.ToString("D") }));
        Assert.Equal(2L, cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM pla_alerta_lavado a
            JOIN pla_senal_alerta s ON s.senal_id = a.senal_id
            WHERE a.estado = 'PENDIENTE'
              AND s.codigo IN ('RECHAZO_EFECTIVO_MAXIMO', 'FRACCIONAMIENTO');
            """));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-4")]
    [Trait("Criterio", "SCRUM-56/CA-8")]
    public async Task CobrarCargo_PeriodoCerradoOAsientoSinRegla_NoGrabaNada()
    {
        var esc = Preparar(valorCargoCentavos: 10_000L, periodoCerrado: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 10_000L, esc.TurnoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.NotNull(respuesta.Error);
        Assert.Equal(CodigosError.Con008, respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT pagado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = esc.CargoSocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-5")]
    public async Task CobrarCargo_RechazoTipoNoPermitidoYDisparadoresBase_RetornanCodigoFuncionalSinTextoSql()
    {
        var esc = Preparar(valorCargoCentavos: 10_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        // MULTA tiene permitida_norma = 0 en semilla (Art. 316 JPRF / trg_tes_transaccion__tipo_permitido).
        var multa = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(
                Guid.CreateVersion7(),
                esc.CargoSocioId,
                5_000L,
                esc.TurnoId,
                CodigoTipoTransaccion: "MULTA"),
            ct);

        Assert.True(multa.EsFallo);
        Assert.NotNull(multa.Error);
        Assert.Equal(CodigosError.Tes010, multa.Error.Codigo);
        Assert.DoesNotContain("tes_transaccion", multa.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // Traducción directa de disparadores listados en (sin texto SQL expuesto).
        var traductor = new TraductorErrores();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var exAtomica = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, fecha_contable,
                fecha_hora_real, valor, estado, registrado_por, asiento_id, hash_registro
            ) VALUES (
                @txId, 'CMP-FAKE-01', @turno, @tipo, @socio, @fecha,
                @ahora, 1000, 'V', @cajero, @asientoFake, @hash
            );
            """,
            new
            {
                txId = Guid.CreateVersion7().ToString("D"),
                turno = esc.TurnoId.ToString("D"),
                tipo = TipoCuotaSocioId,
                socio = esc.SocioId.ToString("D"),
                fecha = Fecha,
                ahora = Instante,
                cajero = esc.Cajero.Id.ToString("D"),
                asientoFake = Guid.CreateVersion7().ToString("D"),
                hash = new string('a', 64),
            }));
        var errAtomica = traductor.Traducir(exAtomica);
        Assert.Equal(CodigosError.Tes005, errAtomica.Codigo);
        Assert.Equal(TipoError.Funcional, errAtomica.Tipo);
        Assert.DoesNotContain("SQLite Error", errAtomica.Mensaje, StringComparison.OrdinalIgnoreCase);

        var exTipoNoPermitido = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, periodo_contable_id, numero, tipo, origen, fecha, glosa, estado,
                total_debe, total_haber, elaborado_por, hash_registro
            ) VALUES (
                @asiento, @periodo, 'ASI-ERR-01', 'DIARIO', 'AUTOMATICO', '2026-10-15', 'Fecha fuera', 'BORRADOR',
                100, 100, @sistema, @hash
            );
            """,
            new
            {
                asiento = Guid.CreateVersion7().ToString("D"),
                periodo = esc.PeriodoId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                hash = new string('b', 64),
            }));
        var errFechaPeriodo = traductor.Traducir(exTipoNoPermitido);
        Assert.Equal(CodigosError.Con017, errFechaPeriodo.Codigo);
        Assert.Equal(TipoError.Funcional, errFechaPeriodo.Tipo);
        Assert.DoesNotContain("SQLite Error", errFechaPeriodo.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-6")]
    public async Task CobrarCargo_SinTurnoAbiertoDelCajero_RechazaYNoRegistra()
    {
        var esc = Preparar(valorCargoCentavos: 10_000L, conTurnoAbierto: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 10_000L), ct);

        Assert.True(respuesta.EsFallo);
        Assert.NotNull(respuesta.Error);
        Assert.Equal("E-TES-TURNO-NO-ABIERTO", respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT pagado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = esc.CargoSocioId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-7")]
    public async Task CobrarCargo_DesdeMontoDobleFirma_EsperaAprobacionSupervisorYLuegoEjecuta()
    {
        var esc = Preparar(
            valorCargoCentavos: 50_000L,
            requiereDobleFirma: true,
            montoDobleFirmaCentavos: 30_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var pendiente = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 40_000L, esc.TurnoId), ct);

        Assert.True(pendiente.Exito);
        Assert.NotNull(pendiente.Datos);
        Assert.True(pendiente.Datos.PendienteDobleFirma);
        Assert.NotNull(pendiente.Datos.SolicitudAprobacionId);
        Assert.Null(pendiente.Datos.TransaccionId);

        var solicitudId = pendiente.Datos.SolicitudAprobacionId.Value;

        using (var cn = AbrirConexion())
        {
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
            SesionDePrueba = esc.Supervisor.SesionId;
            cn.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA', aprobador_id = @aprobador, fecha_resolucion = @ahora
                WHERE solicitud_aprobacion_id = @id;
                """,
                new { id = solicitudId.ToString("D"), aprobador = esc.Supervisor.Id.ToString("D"), ahora = Instante });
        }

        // Alterar el monto respecto a la intención aprobada debe fallar.
        var montoAlterado = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(
                Guid.CreateVersion7(),
                esc.CargoSocioId,
                45_000L,
                esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(montoAlterado.EsFallo);
        Assert.NotNull(montoAlterado.Error);
        Assert.Equal("E-AUD-INTENCION-DISTINTA", montoAlterado.Error.Codigo);

        // Ejecución válida con la solicitud aprobada.
        var ejecutado = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(
                Guid.CreateVersion7(),
                esc.CargoSocioId,
                40_000L,
                esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);

        Assert.True(ejecutado.Exito);
        Assert.NotNull(ejecutado.Datos);
        Assert.False(ejecutado.Datos.PendienteDobleFirma);
        Assert.NotNull(ejecutado.Datos.TransaccionId);
        Assert.Equal(40_000L, ejecutado.Datos.PagadoResultanteCentavos);
        Assert.Equal(10_000L, ejecutado.Datos.SaldoPendienteResultanteCentavos);
        Assert.Equal("PENDIENTE", ejecutado.Datos.EstadoCargoResultante);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-9")]
    public async Task CobrarCargo_ComandoRepetido_DevuelveResultadoOriginalSinDuplicarYDetectaConflicto()
    {
        var esc = Preparar(valorCargoCentavos: 30_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var comando = new CobrarCargoDelSocioComando(comandoId, esc.CargoSocioId, 10_000L, esc.TurnoId);

        using var ambito = Establecer(esc.Cajero);
        var primera = await servicio.CobrarCargo(comando, ct);
        var repetida = await servicio.CobrarCargo(comando, ct);
        var conflicto = await servicio.CobrarCargo(comando with { MontoCentavos = 15_000L }, ct);

        Assert.True(primera.Exito);
        Assert.NotNull(primera.Datos);
        Assert.True(repetida.Exito);
        Assert.NotNull(repetida.Datos);
        Assert.Equal(primera.Datos.TransaccionId, repetida.Datos.TransaccionId);
        Assert.Equal(primera.Datos.AsientoId, repetida.Datos.AsientoId);
        Assert.Equal(primera.Datos.PagadoResultanteCentavos, repetida.Datos.PagadoResultanteCentavos);
        Assert.True(conflicto.EsFallo);
        Assert.NotNull(conflicto.Error);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(10_000L, cn.ExecuteScalar<long>(
            "SELECT pagado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = esc.CargoSocioId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-56/CA-11")]
    public async Task CobrarCargo_CambioParametrosNormativos_AplicaNuevosUmbralesSinTocarCodigo()
    {
        var esc = Preparar(valorCargoCentavos: 100_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;

        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            ActualizarParametroVigente(cn, "UMBRAL_LICITUD", 20_000L, "USD_CENTAVOS");
            ActualizarParametroVigente(cn, "EFECTIVO_MAXIMO", 50_000L, "USD_CENTAVOS");
        }

        using var ambito = Establecer(esc.Cajero);

        // Con EFECTIVO_MAXIMO reducido a USD 500, cobrar USD 500 rechaza por tope vigente.
        var rechazado = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 50_000L, esc.TurnoId), ct);
        Assert.True(rechazado.EsFallo);
        Assert.NotNull(rechazado.Error);
        Assert.Equal("E-PLA-EFECTIVO-MAXIMO", rechazado.Error.Codigo);

        // Con UMBRAL_LICITUD reducido a USD 200, cobrar USD 200 exige formulario de licitud.
        var exigeLicitud = await servicio.CobrarCargo(
            new CobrarCargoDelSocioComando(Guid.CreateVersion7(), esc.CargoSocioId, 20_000L, esc.TurnoId), ct);
        Assert.True(exigeLicitud.EsFallo);
        Assert.NotNull(exigeLicitud.Error);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", exigeLicitud.Error.Codigo);
    }

    private ServicioCobrarCargoDelSocio CrearServicio(IExportadorReporte? exportador = null)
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
        var cobros = new CobroCargoSocioRepositorio();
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

        return new ServicioCobrarCargoDelSocio(
            ejecutor,
            uow,
            sesion,
            sesiones,
            usuarios,
            turnos,
            socios,
            cobros,
            parametros,
            contabilizar,
            controlLavado,
            traductor,
            TimeProvider.System,
            exportador);
    }

    private Escenario Preparar(
        long valorCargoCentavos = 10_000L,
        long saldoInicialTurnoCentavos = 100_000L,
        bool conTurnoAbierto = true,
        bool periodoCerrado = false,
        bool requiereDobleFirma = false,
        long montoDobleFirmaCentavos = 0L)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var oficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var conceptoId = Guid.CreateVersion7();
        var cargoSocioId = Guid.CreateVersion7();
        var numeroSocio = "SOC-0001";

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia VALUES ('17', 'Pichincha');
            INSERT OR IGNORE INTO reg_canton VALUES ('1701', '17', 'Quito');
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
            VALUES (@resolucion, @sesionOrg, 'RES-001', 'OTRA', 'Aprobacion de cuota de socio y oficial de cumplimiento', 10, 0, 0, 0);
            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @requiereDobleFirma,
                monto_doble_firma = @montoDobleFirma
            WHERE tipo_id = @tipoCuota;
            UPDATE con_matriz_contable
            SET cuenta_debe_id = @cuentaDebe,
                cuenta_haber_id = @cuentaHaber,
                vigente_desde = '2023-01-01'
            WHERE tipo_id = @tipoCuota
              AND componente IS NULL
              AND producto_id IS NULL
              AND segmento_id IS NULL
              AND estado_cartera IS NULL;
            INSERT INTO con_matriz_contable (
                matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                cuenta_debe_id, cuenta_haber_id, vigente_desde, registrado_en
            )
            SELECT
                @matrizId, @tipoCuota, NULL, NULL, NULL, NULL,
                @cuentaDebe, @cuentaHaber, '2023-01-01', @ahora
            WHERE NOT EXISTS (
                SELECT 1
                FROM con_matriz_contable
                WHERE tipo_id = @tipoCuota
                  AND componente IS NULL
                  AND producto_id IS NULL
                  AND segmento_id IS NULL
                  AND estado_cartera IS NULL
            );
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
                requiereDobleFirma = requiereDobleFirma ? 1 : 0,
                montoDobleFirma = montoDobleFirmaCentavos,
                tipoCuota = TipoCuotaSocioId,
                matrizId = Guid.CreateVersion7().ToString("D"),
                cuentaDebe = CuentaDebeSemillaId,
                cuentaHaber = CuentaHaberSemillaId,
                ahora = Instante,
            },
            tx);

        var cajero = SembrarUsuario(cn, tx, "cajero.d15", "1710000501", RolCajeroId);
        var supervisor = SembrarUsuario(cn, tx, "supervisor.d15", "1710000502", RolSupervisorId);
        var oficialPersonaId = SembrarPersona(cn, tx, "1710000503", "Oficial", "Cumplimiento");
        var socioPersonaId = SembrarPersona(cn, tx, "1710000504", "Juan", "Socio");

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolCajero, 'd1.cobrar_cargo_del_socio', 0);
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
            VALUES (@socio, @personaSocio, @numeroSocio, '2026-01-10', 'ACTIVO', 1);
            INSERT INTO per_concepto_cargo (
                concepto_id, codigo, tipo_valor, valor, vigente_desde, vigente_hasta, resolucion_id
            ) VALUES (
                @concepto, 'CUOTA_ORD', 'FIJO', @valorCargo, '2026-01-01', NULL, @resolucion
            );
            INSERT INTO per_cargo_socio (
                cargo_socio_id, socio_id, concepto_id, sesion_id, fecha, valor, pagado, estado, resolucion_condonacion_id
            ) VALUES (
                @cargo, @socio, @concepto, @sesionOrg, @fecha, @valorCargo, 0, 'PENDIENTE', NULL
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
                numeroSocio,
                concepto = conceptoId.ToString("D"),
                valorCargo = valorCargoCentavos,
                cargo = cargoSocioId.ToString("D"),
                sesionOrg = sesionOrgId.ToString("D"),
                fecha = Fecha,
            },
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
        return new Escenario(cajero, supervisor, cajaId, turnoId, periodoId, socioId, numeroSocio, cargoSocioId);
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
            var contenido = "%PDF-1.4\n%comprobante-cargo"u8.ToArray();
            var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
            return Task.FromResult(Resultado<ArchivoSalida>.Exito(
                new ArchivoSalida("comprobante-cargo.pdf", "application/pdf", contenido, huella)));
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
        Guid PeriodoId,
        Guid SocioId,
        string NumeroSocio,
        Guid CargoSocioId);
}
