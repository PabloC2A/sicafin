using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.Aportaciones;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Repositorios.Supervision;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-74")]
public sealed class ServicioCobrarCuotaDeCreditoPruebas : BaseDePrueba
{
    private const string TipoPagoCreditoId = "9bd8766d-168c-5342-96c2-4f5f4cfe7f30";
    private const string CanalVentanillaId = "ba6ae6d7-a69c-5b18-931e-e5b99bc1f2e3";
    private const string SegmentoConsumoId = "bbfb78f8-c75f-59c3-9964-80402e2768a4";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private static int _secuencia;

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-1")]
    [Trait("Criterio", "SCRUM-74/CA-5")]
    [Trait("Criterio", "SCRUM-74/CA-6")]
    [Trait("Criterio", "SCRUM-74/CA-7")]
    [Trait("Criterio", "SCRUM-74/CA-11")]
    [Trait("Criterio", "SCRUM-74/CA-13")]
    public async Task CobrarCuota_ImputacionParcialYTotal_CancelaCreditoYEncadenaBitacora()
    {
        // Ejemplo: mora USD 5 (500), interés USD 150 (15_000), capital USD 500 (50_000).
        var esc = Preparar(
            capitalCuotaCentavos: 50_000L,
            interesCuotaCentavos: 15_000L,
            moraPresembradaCentavos: 500L,
            vencimientoCuota: "2026-11-11",
            saldoInicialTurnoCentavos: 100_000L);
        var exportador = new ExportadorStub();
        var servicio = CrearServicio(exportador);
        var ct = TestContext.Current.CancellationToken;

        using var ambito = Establecer(esc.Cajero);

        var consulta = await servicio.ConsultarCredito(
            new ConsultarCreditoParaCobroConsulta(NumeroOperacion: esc.NumeroOperacion), ct);
        Assert.True(consulta.Exito);
        Assert.NotNull(consulta.Datos);
        Assert.Equal(500L, consulta.Datos.MoraPendienteTotalCentavos);
        Assert.Equal(15_000L, consulta.Datos.InteresPendienteTotalCentavos);
        Assert.Equal(50_000L, consulta.Datos.SaldoCapitalCentavos);
        Assert.Equal(65_500L, consulta.Datos.TotalAPagarCentavos);

        // Pago USD 500 -> USD 5 mora + USD 150 interés + USD 345 capital -> cuota PARCIAL.
        var parcial = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                NumeroOperacion: esc.NumeroOperacion,
                MontoCentavos: 50_000L,
                TurnoId: esc.TurnoId,
                DocumentoSoporte: "REC-CRE-001"),
            ct);

        Assert.True(parcial.Exito);
        Assert.NotNull(parcial.Datos);
        Assert.False(parcial.Datos.PendienteDobleFirma);
        Assert.Equal(500L, parcial.Datos.MoraImputadaCentavos);
        Assert.Equal(15_000L, parcial.Datos.InteresImputadoCentavos);
        Assert.Equal(34_500L, parcial.Datos.CapitalImputadoCentavos);
        Assert.Equal(15_500L, parcial.Datos.SaldoCapitalResultanteCentavos);
        Assert.Equal("VIGENTE", parcial.Datos.EstadoCreditoResultante);
        Assert.Equal(3, parcial.Datos.Detalles.Count);
        Assert.Equal(50_000L, parcial.Datos.Detalles.Sum(static d => d.ValorCentavos));
        Assert.NotNull(parcial.Datos.ComprobantePdf);
        Assert.Equal(1, exportador.Invocaciones);

        // Pago restante USD 155 -> liquida capital y cancela automáticamente el crédito.
        var total = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 15_500L,
                TurnoId: esc.TurnoId,
                DocumentoSoporte: "REC-CRE-002"),
            ct);

        Assert.True(total.Exito);
        Assert.NotNull(total.Datos);
        Assert.Equal(0L, total.Datos.MoraImputadaCentavos);
        Assert.Equal(0L, total.Datos.InteresImputadoCentavos);
        Assert.Equal(15_500L, total.Datos.CapitalImputadoCentavos);
        Assert.Equal(0L, total.Datos.SaldoCapitalResultanteCentavos);
        Assert.Equal("CANCELADO", total.Datos.EstadoCreditoResultante);

        using var cn = AbrirConexion();
        var estadoCredito = cn.QuerySingle<(long SaldoCapital, string Estado)>(
            "SELECT saldo_capital, estado FROM cre_credito WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") });
        Assert.Equal((0L, "CANCELADO"), estadoCredito);
        Assert.Equal("PAGADA", cn.ExecuteScalar<string>(
            "SELECT estado FROM cre_cuota_credito WHERE cuota_id = @id;",
            new { id = esc.CuotaId.ToString("D") }));
        Assert.Equal(165_500L, cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_credito;"));
        Assert.Equal(4L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_detalle;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-5")]
    public async Task CobrarCuota_MoraDinamicaYOrdenConfiguradoPorProducto_RespetaPrelacion()
    {
        // Sin mora presembrada: se liquida dinámicamente por tramos (15 días -> RECARGO_MORA_1_15 = 5 %).
        var esc = Preparar(
            capitalCuotaCentavos: 100_000L,
            interesCuotaCentavos: 5_000L,
            moraPresembradaCentavos: null,
            vencimientoCuota: "2026-11-11",
            ordenImputacionPersonalizado: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var consulta = await servicio.ConsultarCredito(
            new ConsultarCreditoParaCobroConsulta(CreditoId: esc.CreditoId), ct);
        Assert.True(consulta.Exito);
        Assert.NotNull(consulta.Datos);
        Assert.True(consulta.Datos.MoraPendienteTotalCentavos > 0);
        Assert.Equal(["CAPITAL", "INTERES", "MORA"], consulta.Datos.OrdenImputacion);

        // Con prelación CAPITAL -> INTERES -> MORA, un pago de USD 400 va íntegramente a capital.
        var cobro = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 40_000L,
                TurnoId: esc.TurnoId),
            ct);

        Assert.True(cobro.Exito);
        Assert.NotNull(cobro.Datos);
        Assert.Equal(40_000L, cobro.Datos.CapitalImputadoCentavos);
        Assert.Equal(0L, cobro.Datos.InteresImputadoCentavos);
        Assert.Equal(0L, cobro.Datos.MoraImputadaCentavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-2")]
    public async Task CobrarCuota_AlcanzaUmbralLicitud_ExigeFormularioYLoRegistraEnMismaUnidadDeTrabajo()
    {
        var esc = Preparar(capitalCuotaCentavos: 600_000L, interesCuotaCentavos: 10_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var sinFormulario = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 500_000L, TurnoId: esc.TurnoId),
            ct);
        Assert.True(sinFormulario.EsFallo);
        Assert.NotNull(sinFormulario.Error);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", sinFormulario.Error.Codigo);

        var conFormulario = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 500_000L,
                TurnoId: esc.TurnoId,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    BeneficiarioFinal: "Juan Socio",
                    OrigenFondos: "Ingresos agrícolas propios",
                    DestinoFondos: "Pago de cuota de crédito",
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
    [Trait("Criterio", "SCRUM-74/CA-3")]
    public async Task CobrarCuota_AlcanzaEfectivoMaximoIndividualOAcumulado_RechazaYGeneraAlertaOficial()
    {
        var esc = Preparar(capitalCuotaCentavos: 2_000_000L, interesCuotaCentavos: 20_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var individual = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 1_000_000L, TurnoId: esc.TurnoId),
            ct);
        Assert.True(individual.EsFallo);
        Assert.NotNull(individual.Error);
        Assert.Equal("E-PLA-EFECTIVO-MAXIMO", individual.Error.Codigo);

        var primero = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 900_000L,
                TurnoId: esc.TurnoId,
                FormularioLicitud: new DatosFormularioLicitudEntrada(
                    BeneficiarioFinal: "Juan Socio",
                    OrigenFondos: "Venta de cosecha",
                    DestinoFondos: "Abono de crédito",
                    Forma: "EFECTIVO")),
            ct);
        Assert.True(primero.Exito);

        var segundo = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 100_000L, TurnoId: esc.TurnoId),
            ct);
        Assert.True(segundo.EsFallo);
        Assert.NotNull(segundo.Error);
        Assert.Equal("E-PLA-FRACCIONAMIENTO", segundo.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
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
    [Trait("Criterio", "SCRUM-74/CA-4")]
    [Trait("Criterio", "SCRUM-74/CA-11")]
    public async Task CobrarCuota_PeriodoCerrado_NoGrabaNada()
    {
        var esc = Preparar(capitalCuotaCentavos: 20_000L, interesCuotaCentavos: 2_000L, periodoCerrado: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 10_000L, TurnoId: esc.TurnoId),
            ct);

        Assert.True(respuesta.EsFallo);
        Assert.NotNull(respuesta.Error);
        Assert.Equal(CodigosError.Con008, respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_credito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-8")]
    public async Task CobrarCuota_TipoNoPermitidoYDisparadoresBase_RetornanCodigoFuncionalSinTextoSql()
    {
        var esc = Preparar(capitalCuotaCentavos: 20_000L, interesCuotaCentavos: 2_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var multa = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 5_000L,
                TurnoId: esc.TurnoId,
                CodigoTipoTransaccion: "MULTA"),
            ct);

        Assert.True(multa.EsFallo);
        Assert.NotNull(multa.Error);
        Assert.Equal(CodigosError.Tes010, multa.Error.Codigo);
        Assert.DoesNotContain("tes_transaccion", multa.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        var traductor = new TraductorErrores();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var exAtomica = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, fecha_contable,
                fecha_hora_real, valor, estado, registrado_por, asiento_id, hash_registro
            ) VALUES (
                @txId, 'CMP-FAKE-74', @turno, @tipo, @socio, @fecha,
                @ahora, 1000, 'V', @cajero, @asientoFake, @hash
            );
            """,
            new
            {
                txId = Guid.CreateVersion7().ToString("D"),
                turno = esc.TurnoId.ToString("D"),
                tipo = TipoPagoCreditoId,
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

        var exAnatocismo = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO cre_cargo_credito (
                cargo_id, cuota_id, tipo, base_capital_vencido, valor, pagado, condonado
            ) VALUES (@cargoId, @cuotaId, 'MORA', 999999, 500, 0, 0);
            """,
            new
            {
                cargoId = Guid.CreateVersion7().ToString("D"),
                cuotaId = esc.CuotaId.ToString("D"),
            }));
        var errAnatocismo = traductor.Traducir(exAnatocismo);
        Assert.Equal(CodigosError.Cre003, errAnatocismo.Codigo);
        Assert.Equal(TipoError.Funcional, errAnatocismo.Tipo);
        Assert.DoesNotContain("SQLite Error", errAnatocismo.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-9")]
    public async Task CobrarCuota_SinTurnoAbiertoDelCajero_RechazaYNoRegistra()
    {
        var esc = Preparar(capitalCuotaCentavos: 20_000L, interesCuotaCentavos: 2_000L, conTurnoAbierto: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var respuesta = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 10_000L),
            ct);

        Assert.True(respuesta.EsFallo);
        Assert.NotNull(respuesta.Error);
        Assert.Equal("E-TES-TURNO-NO-ABIERTO", respuesta.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_credito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-10")]
    public async Task CobrarCuota_DesdeMontoDobleFirma_EsperaAprobacionSupervisorYLuegoEjecuta()
    {
        var esc = Preparar(
            capitalCuotaCentavos: 50_000L,
            interesCuotaCentavos: 5_000L,
            requiereDobleFirma: true,
            montoDobleFirmaCentavos: 30_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var ambito = Establecer(esc.Cajero);

        var pendiente = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 40_000L, TurnoId: esc.TurnoId),
            ct);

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

        var montoAlterado = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 42_000L,
                TurnoId: esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);
        Assert.True(montoAlterado.EsFallo);
        Assert.NotNull(montoAlterado.Error);
        Assert.Equal("E-AUD-INTENCION-DISTINTA", montoAlterado.Error.Codigo);

        var ejecutado = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 40_000L,
                TurnoId: esc.TurnoId,
                SolicitudAprobacionId: solicitudId,
                AprobadoPor: esc.Supervisor.Id),
            ct);

        Assert.True(ejecutado.Exito);
        Assert.NotNull(ejecutado.Datos);
        Assert.False(ejecutado.Datos.PendienteDobleFirma);
        Assert.NotNull(ejecutado.Datos.TransaccionId);
        Assert.Equal(5_000L, ejecutado.Datos.InteresImputadoCentavos);
        Assert.Equal(35_000L, ejecutado.Datos.CapitalImputadoCentavos);
        Assert.Equal(15_000L, ejecutado.Datos.SaldoCapitalResultanteCentavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-12")]
    public async Task CobrarCuota_ComandoRepetido_DevuelveResultadoOriginalYDetectaConflicto()
    {
        var esc = Preparar(capitalCuotaCentavos: 30_000L, interesCuotaCentavos: 3_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var comando = new CobrarCuotaDeCreditoComando(comandoId, CreditoId: esc.CreditoId, MontoCentavos: 10_000L, TurnoId: esc.TurnoId);

        using var ambito = Establecer(esc.Cajero);
        var primera = await servicio.CobrarCuota(comando, ct);
        var repetida = await servicio.CobrarCuota(comando, ct);
        var conflicto = await servicio.CobrarCuota(comando with { MontoCentavos = 15_000L }, ct);

        Assert.True(primera.Exito);
        Assert.NotNull(primera.Datos);
        Assert.True(repetida.Exito);
        Assert.NotNull(repetida.Datos);
        Assert.Equal(primera.Datos.PagoId, repetida.Datos.PagoId);
        Assert.Equal(primera.Datos.TransaccionId, repetida.Datos.TransaccionId);
        Assert.Equal(primera.Datos.SaldoCapitalResultanteCentavos, repetida.Datos.SaldoCapitalResultanteCentavos);
        Assert.True(conflicto.EsFallo);
        Assert.NotNull(conflicto.Error);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_credito;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-74/CA-14")]
    public async Task CobrarCuota_CambioParametrosNormativos_AplicaNuevosUmbralesSinTocarCodigo()
    {
        var esc = Preparar(capitalCuotaCentavos: 100_000L, interesCuotaCentavos: 5_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;

        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            ActualizarParametroVigente(cn, "UMBRAL_LICITUD", 20_000L, "USD_CENTAVOS");
            ActualizarParametroVigente(cn, "EFECTIVO_MAXIMO", 50_000L, "USD_CENTAVOS");
        }

        using var ambito = Establecer(esc.Cajero);

        var rechazado = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 50_000L, TurnoId: esc.TurnoId),
            ct);
        Assert.True(rechazado.EsFallo);
        Assert.NotNull(rechazado.Error);
        Assert.Equal("E-PLA-EFECTIVO-MAXIMO", rechazado.Error.Codigo);

        var exigeLicitud = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 20_000L, TurnoId: esc.TurnoId),
            ct);
        Assert.True(exigeLicitud.EsFallo);
        Assert.NotNull(exigeLicitud.Error);
        Assert.Equal("E-PLA-LICITUD-REQUERIDA", exigeLicitud.Error.Codigo);
    }

    private ServicioCobrarCuotaDeCredito CrearServicio(IExportadorReporte? exportador = null)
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
        var creditos = new CreditoRepositorio();
        var pagos = new PagoCreditoRepositorio();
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

        var cuentasAhorro = new CuentaAhorroRepositorio();
        var cuentasAportacion = new CuentaAportacionRepositorio();

        return new ServicioCobrarCuotaDeCredito(
            ejecutor,
            uow,
            sesion,
            sesiones,
            usuarios,
            turnos,
            socios,
            creditos,
            pagos,
            parametros,
            contabilizar,
            controlLavado,
            traductor,
            TimeProvider.System,
            exportador,
            cuentasAhorro,
            cuentasAportacion);
    }

    private Escenario Preparar(
        long capitalCuotaCentavos = 50_000L,
        long interesCuotaCentavos = 5_000L,
        long? moraPresembradaCentavos = null,
        string vencimientoCuota = "2026-12-26",
        long saldoInicialTurnoCentavos = 100_000L,
        bool conTurnoAbierto = true,
        bool periodoCerrado = false,
        bool requiereDobleFirma = false,
        long montoDobleFirmaCentavos = 0L,
        bool ordenImputacionPersonalizado = false)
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
        var cuotaId = Guid.CreateVersion7();
        var numeroOperacion = $"OP-D14-{sufijo}";

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var rolCajeroId = cn.QuerySingle<string>("SELECT rol_id FROM aud_rol WHERE nombre = 'CAJERO' LIMIT 1;", transaction: tx);
        var rolSupervisorId = cn.QuerySingle<string>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR' LIMIT 1;", transaction: tx);

        var cajero = SembrarUsuario(cn, tx, $"cajero.d14.{sufijo}", $"171{seq:D7}", rolCajeroId);
        var supervisor = SembrarUsuario(cn, tx, $"super.d14.{sufijo}", $"172{seq:D7}", rolSupervisorId);
        var oficialPersonaId = SembrarPersona(cn, tx, $"173{seq:D7}", "Oficial", "Cumplimiento");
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
            VALUES (@resolucion, @sesionOrg, @numRes, 'CREDITO', 'Aprobacion credito prueba D1.4', 10, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo) VALUES (@manualId, 'CREDITO');
            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucion, '2026-01-05');

            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @requiereDobleFirma,
                monto_doble_firma = @montoDobleFirma
            WHERE tipo_id = @tipoPago;

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolCajero, @permiso, 0);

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

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodId, 'CREDITO', @codProd, 'Microcredito D1.4', 'EN_EVALUACION', 0, @resolucion, '2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @prodId, 'Riesgo crediticio', 'MEDIO', 'Control', @resolucion, '2026-01-05');
            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;
            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@prodId, @segId, 'Credito Consumo D1.4', 'FRANCES', 120000, 5000000, 36, 0, 0, @resolucion);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solId, @socio, @prodId, @versionManualId, @capital, 1,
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
                @credId, @numOp, @solId, @socio, @prodId, @capital, 1,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CREDITO', 'NA',
                'CONSUMO', 'GENERAL', '170101', 'GQ',
                '2026-11-05', '2026-12-26', 120000, 126825,
                '2026-11-05', @tasaMax, @interes, @capital, @capVencido,
                @diasMora, @estadoCartera, 'VIGENTE'
            );

            INSERT INTO cre_titulo_credito (titulo_id, credito_id, tipo, numero, fecha_suscripcion, custodio)
            VALUES (@tituloId, @credId, 'PAGARE', @numPagare, '2026-11-05', 'Boveda Central');

            INSERT INTO cre_cuota_credito (
                cuota_id, credito_id, numero, vencimiento, capital, interes, capital_pagado, interes_pagado, estado
            ) VALUES (
                @cuotaId, @credId, 1, @vencimiento, @capital, @interes, 0, 0, @estadoCuota
            );
            """,
            new
            {
                cajero = cajero.Id.ToString("D"),
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                ejercicio = ejercicioId.ToString("D"),
                periodo = periodoId.ToString("D"),
                estadoPeriodo = periodoCerrado ? "CERRADO" : "ABIERTO",
                organo = organoId.ToString("D"),
                sesionOrg = sesionOrgId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
                numRes = $"RES-D14-{sufijo}",
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                requiereDobleFirma = requiereDobleFirma ? 1 : 0,
                montoDobleFirma = montoDobleFirmaCentavos,
                tipoPago = TipoPagoCreditoId,
                rolCajero = rolCajeroId,
                permiso = ServicioCobrarCuotaDeCredito.PermisoCobrarCuota,
                cpOficial = Guid.CreateVersion7().ToString("D"),
                personaOficial = oficialPersonaId.ToString("D"),
                cpSocio = Guid.CreateVersion7().ToString("D"),
                personaSocio = socioPersonaId.ToString("D"),
                oficial = Guid.CreateVersion7().ToString("D"),
                socio = socioId.ToString("D"),
                numeroSocio = $"SOC-D14-{sufijo}",
                prodId = productoId.ToString("D"),
                codProd = $"PROD-D14-{sufijo}",
                evalId = evalId.ToString("D"),
                segId = SegmentoConsumoId,
                solId = solicitudId.ToString("D"),
                credId = creditoId.ToString("D"),
                numOp = numeroOperacion,
                tasaMax = tasaMaximaSegmento,
                capital = capitalCuotaCentavos,
                interes = interesCuotaCentavos,
                capVencido = string.CompareOrdinal(vencimientoCuota, Fecha) < 0 ? capitalCuotaCentavos : 0L,
                diasMora = string.CompareOrdinal(vencimientoCuota, Fecha) < 0 ? 15 : 0,
                estadoCartera = string.CompareOrdinal(vencimientoCuota, Fecha) < 0 ? "VENCIDA" : "POR_VENCER",
                tituloId = Guid.CreateVersion7().ToString("D"),
                numPagare = $"PAG-D14-{sufijo}",
                cuotaId = cuotaId.ToString("D"),
                vencimiento = vencimientoCuota,
                estadoCuota = string.CompareOrdinal(vencimientoCuota, Fecha) < 0 ? "VENCIDA" : "PENDIENTE",
            },
            tx);

        if (moraPresembradaCentavos is > 0)
        {
            cn.Execute(
                """
                INSERT INTO cre_cargo_credito (cargo_id, cuota_id, tipo, base_capital_vencido, valor, pagado, condonado)
                VALUES (@cargoId, @cuotaId, 'MORA', @baseCap, @valor, 0, 0);
                """,
                new
                {
                    cargoId = Guid.CreateVersion7().ToString("D"),
                    cuotaId = cuotaId.ToString("D"),
                    baseCap = capitalCuotaCentavos,
                    valor = moraPresembradaCentavos.Value,
                },
                tx);
        }

        if (ordenImputacionPersonalizado)
        {
            cn.Execute(
                """
                INSERT INTO cre_orden_imputacion (producto_id, canal_id, componente, orden)
                VALUES (@prodId, @canalId, 'CAPITAL', 1),
                       (@prodId, @canalId, 'INTERES', 2),
                       (@prodId, @canalId, 'MORA', 3);
                """,
                new { prodId = productoId.ToString("D"), canalId = CanalVentanillaId },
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
        return new Escenario(cajero, supervisor, turnoId, socioId, creditoId, cuotaId, numeroOperacion);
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
            var contenido = "%PDF-1.4\n%comprobante-cuota"u8.ToArray();
            var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
            return Task.FromResult(Resultado<ArchivoSalida>.Exito(
                new ArchivoSalida("comprobante-cuota.pdf", "application/pdf", contenido, huella)));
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

    private sealed record EstadoPagoMixto(
        long Turno,
        long Ahorro,
        long Movimientos,
        long Pagos,
        long Detalles,
        long Fuentes,
        long Transacciones,
        long Asientos,
        long Lineas,
        long Comandos);

    [Theory]
    [InlineData("BEFORE UPDATE OF saldo_sistema ON tes_turno_caja")]
    [InlineData("BEFORE INSERT ON cre_pago_fuente")]
    [InlineData("BEFORE INSERT ON aud_comando_procesado")]
    public async Task CobrarCuota_FalloDurantePagoMixto_RevierteTodoYPermiteReintentarUnaSolaVez(string evento)
    {
        var esc = Preparar(capitalCuotaCentavos: 5_000L, interesCuotaCentavos: 500L, saldoInicialTurnoCentavos: 10_000L);
        var cuenta = SembrarCuentaAhorroYMatricesFondeo(esc.SocioId, saldoInicialCentavos: 10_000L);
        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Cajero);
        var ct = TestContext.Current.CancellationToken;
        var comando = new CobrarCuotaDeCreditoComando(
            Guid.CreateVersion7(), CreditoId: esc.CreditoId, MontoCentavos: 5_500L, TurnoId: esc.TurnoId,
            Fuentes: [new FuentePagoEntrada("CUENTA_AHORRO", 3_500L, CuentaAhorroId: cuenta), new FuentePagoEntrada("EFECTIVO", 2_000L)]);
        using var cn = AbrirConexion();

        EstadoPagoMixto Estado() => cn.QuerySingle<EstadoPagoMixto>("""
            SELECT
                (SELECT saldo_sistema FROM tes_turno_caja) AS Turno,
                (SELECT saldo_contable FROM aho_cuenta_ahorro) AS Ahorro,
                (SELECT COUNT(*) FROM aho_movimiento_ahorro) AS Movimientos,
                (SELECT COUNT(*) FROM cre_pago_credito) AS Pagos,
                (SELECT COUNT(*) FROM cre_pago_detalle) AS Detalles,
                (SELECT COUNT(*) FROM cre_pago_fuente) AS Fuentes,
                (SELECT COUNT(*) FROM tes_transaccion) AS Transacciones,
                (SELECT COUNT(*) FROM con_asiento_contable) AS Asientos,
                (SELECT COUNT(*) FROM con_asiento_detalle) AS Lineas,
                (SELECT COUNT(*) FROM aud_comando_procesado) AS Comandos
            """);

        var inicial = Estado();
        cn.Execute($"CREATE TRIGGER fallo_prueba {evento} BEGIN SELECT RAISE(ABORT, 'Fallo de prueba'); END;");
        var fallo = await servicio.CobrarCuota(comando, ct);
        Assert.True(fallo.EsFallo);
        Assert.Equal("E-DAT-000", fallo.Error.Codigo);
        Assert.Equal(inicial, Estado());

        cn.Execute("DROP TRIGGER fallo_prueba;");
        var cobro = await servicio.CobrarCuota(comando, ct);
        Assert.True(cobro.Exito, cobro.EsFallo ? cobro.Error.Mensaje : null);
        var final = Estado();
        Assert.Equal(12_000L, final.Turno);
        Assert.Equal(6_500L, final.Ahorro);
        Assert.Equal(inicial.Pagos + 1, final.Pagos);
        Assert.Equal(inicial.Fuentes + 2, final.Fuentes);
        Assert.Equal(inicial.Comandos + 1, final.Comandos);
        Assert.Equal(inicial.Movimientos + 1, final.Movimientos);
        Assert.Equal(inicial.Transacciones + 1, final.Transacciones);
        Assert.NotNull(cobro.Datos!.TransaccionId);

        var repetido = await servicio.CobrarCuota(comando, ct);
        Assert.True(repetido.Exito);
        Assert.Equal(cobro.Datos!.TransaccionId, repetido.Datos!.TransaccionId);
        Assert.Equal(final, Estado());
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    public async Task CobrarCuota_MultiFuenteMixtaAhorroYEfectivo_ConciliaLasCuatroVerdadesAtomicamente()
    {
        var esc = Preparar(capitalCuotaCentavos: 5_000L, interesCuotaCentavos: 500L, saldoInicialTurnoCentavos: 10_000L);
        var cuentaAhorroId = SembrarCuentaAhorroYMatricesFondeo(esc.SocioId, saldoInicialCentavos: 10_000L);

        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Cajero);
        var ct = TestContext.Current.CancellationToken;

        var res = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                ComandoId: Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 5_500L,
                TurnoId: esc.TurnoId,
                Fuentes:
                [
                    new FuentePagoEntrada("CUENTA_AHORRO", 3_500L, CuentaAhorroId: cuentaAhorroId),
                    new FuentePagoEntrada("EFECTIVO", 2_000L),
                ]),
            ct);

        Assert.True(res.Exito, res.EsFallo ? $"{res.Error.Codigo}: {res.Error.Mensaje}" : null);
        var datos = res.Datos!;
        Assert.Equal(5_500L, datos.MontoPagadoCentavos);
        Assert.Equal(5_000L, datos.CapitalImputadoCentavos);
        Assert.Equal(500L, datos.InteresImputadoCentavos);
        Assert.Equal("CANCELADO", datos.EstadoCreditoResultante);
        Assert.NotNull(datos.FuentesAplicadas);
        Assert.Equal(2, datos.FuentesAplicadas!.Count);

        using var cn = AbrirConexion();
        // Verdad transaccional: 2 fuentes en cre_pago_fuente sumando 5500
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_fuente WHERE pago_id = @id;", new { id = datos.PagoId!.Value.ToString("D") }));
        Assert.Equal(5_500L, cn.ExecuteScalar<long>("SELECT SUM(valor) FROM cre_pago_fuente WHERE pago_id = @id;", new { id = datos.PagoId!.Value.ToString("D") }));

        // Verdad contable: asiento compuesto cuadrado (Debe = 5500 por 2 fuentes, Haber = 5500 por interés + capital)
        var (debe, haber) = cn.QuerySingle<(long Debe, long Haber)>(
            "SELECT SUM(debe), SUM(haber) FROM con_asiento_detalle WHERE asiento_id = @id;",
            new { id = datos.AsientoId!.Value.ToString("D") });
        Assert.Equal(5_500L, debe);
        Assert.Equal(5_500L, haber);
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_detalle WHERE asiento_id = @id AND debe > 0;", new { id = datos.AsientoId!.Value.ToString("D") }));

        // Verdad financiera: ahorro baja solo 3500 (10000 -> 6500), turno sube solo 2000 (10000 -> 12000)
        Assert.Equal(6_500L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = cuentaAhorroId.ToString("D") }));
        Assert.Equal(12_000L, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    public async Task CobrarCuota_SoloDesdeAhorroSinTurno_RechazaDescuadreOSaldoInsuficienteYPermiteCobroValido()
    {
        var esc = Preparar(capitalCuotaCentavos: 5_000L, interesCuotaCentavos: 500L, conTurnoAbierto: false);
        var cuentaAhorroId = SembrarCuentaAhorroYMatricesFondeo(esc.SocioId, saldoInicialCentavos: 6_000L, codigoTipoSinEfectivo: "PAGO_CRE_AHO");

        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Cajero);
        var ct = TestContext.Current.CancellationToken;

        // 1) Descuadre de 1 centavo entre fuentes y monto -> rechazo sin mutar base.
        var descuadre = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                ComandoId: Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 5_500L,
                CodigoTipoTransaccion: "PAGO_CRE_AHO",
                Fuentes: [new FuentePagoEntrada("CUENTA_AHORRO", 5_499L, CuentaAhorroId: cuentaAhorroId)]),
            ct);
        Assert.True(descuadre.EsFallo);
        Assert.Equal("E-CRE-PAGO-SUMA-DETALLE", descuadre.Error.Codigo);

        // 2) Pago 100 % desde ahorro sin turno abierto usando tipo sin efectivo -> éxito atómico.
        var sinTurno = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                ComandoId: Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 5_500L,
                CodigoTipoTransaccion: "PAGO_CRE_AHO",
                Fuentes: [new FuentePagoEntrada("CUENTA_AHORRO", 5_500L, CuentaAhorroId: cuentaAhorroId)]),
            ct);
        Assert.True(sinTurno.Exito, sinTurno.EsFallo ? $"{sinTurno.Error.Codigo}: {sinTurno.Error.Mensaje}" : null);
        Assert.Null(sinTurno.Datos!.TurnoId);

        using var cn = AbrirConexion();
        Assert.Equal(500L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = cuentaAhorroId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_capital FROM cre_credito WHERE credito_id = @id;", new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
    }

    [Fact]
    public async Task CobrarCuota_MixtoAhorroYCertificadosAportacion_ExigePoliticaYConciliaAmbosLibros()
    {
        var esc = Preparar(capitalCuotaCentavos: 5_000L, interesCuotaCentavos: 500L, conTurnoAbierto: false);
        var cuentaAhorroId = SembrarCuentaAhorroYMatricesFondeo(esc.SocioId, saldoInicialCentavos: 10_000L, codigoTipoSinEfectivo: "PAGO_CRE_MIX");
        SembrarCuentaAportacionesYMatriz(esc.SocioId, capitalCentavos: 6_000L, permiteAplicacionCredito: true, codigoTipo: "PAGO_CRE_MIX");

        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Cajero);
        var ct = TestContext.Current.CancellationToken;

        var res = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                ComandoId: Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 5_500L,
                CodigoTipoTransaccion: "PAGO_CRE_MIX",
                Fuentes:
                [
                    new FuentePagoEntrada("CUENTA_AHORRO", 3_000L, CuentaAhorroId: cuentaAhorroId),
                    new FuentePagoEntrada("CERTIFICADO_APORTACION", 2_500L),
                ]),
            ct);

        Assert.True(res.Exito, res.EsFallo ? $"{res.Error.Codigo}: {res.Error.Mensaje}" : null);
        using var cn = AbrirConexion();
        Assert.Equal(7_000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = cuentaAhorroId.ToString("D") }));
        Assert.Equal(3_500L, cn.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = esc.SocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_apo_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Theory]
    [InlineData(100L, false)]
    [InlineData(5_499L, false)]
    [InlineData(5_500L, true)]
    [InlineData(5_501L, true)]
    public async Task CobrarCuota_TopePositivo_RespetaElLimiteInclusivoSinEfectosEnRechazo(long limite, bool permitido)
    {
        var esc = Preparar(capitalCuotaCentavos: 5_500L, interesCuotaCentavos: 0L);
        var prev = SesionDePrueba;
        try
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            using var cn = AbrirConexion();
            var filas = cn.Execute(
                "UPDATE aud_rol_permiso SET monto_limite = @limite WHERE permiso = @permiso;",
                new { limite, permiso = ServicioCobrarCuotaDeCredito.PermisoCobrarCuota });
            Assert.True(filas > 0);
        }
        finally
        {
            SesionDePrueba = prev;
        }

        var servicio = CrearServicio();
        using var ambito = Establecer(esc.Cajero);
        var res = await servicio.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                ComandoId: Guid.CreateVersion7(),
                CreditoId: esc.CreditoId,
                MontoCentavos: 5_500L,
                TurnoId: esc.TurnoId),
            TestContext.Current.CancellationToken);

        Assert.Equal(permitido, res.Exito);
        if (res.EsFallo)
        {
            Assert.Equal("E-SEG-MONTO-LIMITE", res.Error.Codigo);
        }

        using var verificacion = AbrirConexion();
        Assert.Equal(permitido ? 1L : 0L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_pago_credito;"));
        Assert.Equal(permitido ? 105_500L : 100_000L, verificacion.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId.ToString("D") }));
    }

    [Fact]
    public async Task ReversoPagoCreditoMultifuente_RestituyeTurnoSoloPorEfectivoYDevuelveAportacionesYAhorro()
    {
        // Turno inicial en Preparar = USD 1000 (100_000). Cobramos USD 55 = USD 20 EFECTIVO + USD 10 AHORRO + USD 25 APORTACIONES.
        var esc = Preparar(capitalCuotaCentavos: 5_500L, interesCuotaCentavos: 0L, conTurnoAbierto: true);
        var cuentaAhorroId = SembrarCuentaAhorroYMatricesFondeo(esc.SocioId, saldoInicialCentavos: 10_000L, codigoTipoSinEfectivo: "PAGO_CRE_MIX_EF");
        SembrarCuentaAportacionesYMatriz(esc.SocioId, capitalCentavos: 6_000L, permiteAplicacionCredito: true, codigoTipo: "PAGO_CRE_MIX_EF");

        // Habilitar efectivo sobre PAGO_CRE_MIX_EF, matriz FONDEO_EFECTIVO y permiso de reverso para el supervisor
        var prev = SesionDePrueba;
        try
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            using var cn = AbrirConexion();
            var tipoMixId = cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'PAGO_CRE_MIX_EF';");
            cn.Execute("UPDATE tes_tipo_transaccion SET afecta_efectivo = 1 WHERE tipo_id = @id;", new { id = tipoMixId.ToString("D") });
            SemillaContablePrueba.AsegurarReglaMatrizContable(
                cn, tipoMixId, SemillaContablePrueba.CuentaEfectivo110105, SemillaContablePrueba.CuentaCarteraConsumo140205, componente: "FONDEO_EFECTIVO");
            var rolSup = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR';");
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @perm, 0);",
                new { rol = rolSup.ToString("D"), perm = ServicioRevertirTransaccion.PermisoRevertirTransaccion });
        }
        finally
        {
            SesionDePrueba = prev;
        }

        var ct = TestContext.Current.CancellationToken;
        long saldoTurnoInicial;
        using (var cn0 = AbrirConexion())
        {
            saldoTurnoInicial = cn0.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId.ToString("D") });
        }

        var srvCobro = CrearServicio();
        Guid txPagoId;
        using (Establecer(esc.Cajero))
        {
            var cobro = await srvCobro.CobrarCuota(
                new CobrarCuotaDeCreditoComando(
                    ComandoId: Guid.CreateVersion7(),
                    CreditoId: esc.CreditoId,
                    MontoCentavos: 5_500L,
                    TurnoId: esc.TurnoId,
                    CodigoTipoTransaccion: "PAGO_CRE_MIX_EF",
                    Fuentes:
                    [
                        new FuentePagoEntrada("EFECTIVO", 2_000L),
                        new FuentePagoEntrada("CUENTA_AHORRO", 1_000L, CuentaAhorroId: cuentaAhorroId),
                        new FuentePagoEntrada("CERTIFICADO_APORTACION", 2_500L),
                    ]),
                ct);
            Assert.True(cobro.Exito, cobro.EsFallo ? $"{cobro.Error.Codigo}: {cobro.Error.Mensaje}" : null);
            txPagoId = cobro.Datos!.TransaccionId!.Value;
        }

        // Tras el cobro: turno subió exactamente +$20 (solo efectivo), ahorro bajó -$10, aportaciones bajó -$25
        using (var cn1 = AbrirConexion())
        {
            Assert.Equal(saldoTurnoInicial + 2_000L, cn1.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId.ToString("D") }));
            Assert.Equal(9_000L, cn1.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = cuentaAhorroId.ToString("D") }));
            Assert.Equal(3_500L, cn1.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = esc.SocioId.ToString("D") }));
        }

        // Ejecutar el reverso real llamando directamente a ServicioRevertirTransaccion
        var sesion = new SesionActual();
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, () => sesion.SesionId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var repoRev = new ReversoOperacionRepositorio();
        var srvReverso = new ServicioRevertirTransaccion(
            new EjecutorComandoIdempotente(uow, traductor),
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new TurnoCajaRepositorio(),
            new AsientoContableRepositorio(),
            new TransaccionRepositorio(),
            repoRev,
            new CompensarReverso(repoRev, traductor),
            TimeProvider.System);

        using (Establecer(esc.Supervisor))
        {
            var rev = await srvReverso.Revertir(
                new RevertirTransaccionComando(Guid.CreateVersion7(), txPagoId, "Reverso multifuente directo", esc.TurnoId),
                ct);
            Assert.True(rev.Exito, rev.EsFallo ? $"{rev.Error.Codigo}: {rev.Error.Mensaje}" : null);
        }

        // Tras el reverso: turno DEBE volver al saldo inicial exacto, ahorro a 10_000 y aportaciones a 6_000
        using var cn2 = AbrirConexion();
        Assert.Equal(saldoTurnoInicial, cn2.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(10_000L, cn2.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = cuentaAhorroId.ToString("D") }));
        Assert.Equal(6_000L, cn2.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = esc.SocioId.ToString("D") }));
        Assert.Equal(0L, cn2.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn2.ExecuteScalar<long>("SELECT COUNT(*) FROM v_apo_conciliacion_saldos;"));
        Assert.Equal(0L, cn2.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private void SembrarCuentaAportacionesYMatriz(Guid socioId, long capitalCentavos, bool permiteAplicacionCredito, string codigoTipo)
    {
        var prev = SesionDePrueba;
        try
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            using var cn = AbrirConexion();
            var prodApoId = Guid.CreateVersion7().ToString("D");
            var verApoId = Guid.CreateVersion7().ToString("D");
            var ctaApoId = Guid.CreateVersion7().ToString("D");
            var periodoId = cn.QuerySingle<string>("SELECT periodo_contable_id FROM con_periodo_contable WHERE estado = 'ABIERTO' LIMIT 1;");
            var ctaCaja = cn.QuerySingle<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105' AND vigente_hasta IS NULL LIMIT 1;");
            var ctaCap = cn.QuerySingle<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo LIKE '3%' AND movimiento = 1 AND vigente_hasta IS NULL LIMIT 1;");
            var ctaCartera = cn.QuerySingle<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '140205' AND vigente_hasta IS NULL LIMIT 1;");
            var tipoSinEfe = cn.QuerySingle<string>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'TRANSF_AHO' LIMIT 1;");
            var tipoPago = cn.QuerySingle<string>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = @codigo LIMIT 1;", new { codigo = codigoTipo });
            var asientoId = Guid.CreateVersion7().ToString("D");
            var txId = Guid.CreateVersion7().ToString("D");
            var sys = SesionActual.UsuarioSistemaId.ToString("D");
            var hash = new string('b', 64);

            cn.Execute(
                """
                INSERT INTO apo_producto_aportacion (producto_aportacion_id, codigo, nombre, estado, vigente_desde)
                VALUES (@prodApoId, @codProd, 'Aportación Capital', 'ACTIVO', '2026-01-01');
                INSERT INTO apo_version_producto (version_producto_id, producto_aportacion_id, numero_version, codigo, activo, valor_nominal, permite_transferencia, permite_aplicacion_credito)
                VALUES (@verApoId, @prodApoId, 1, 'CAP-V1', 1, 2000, 1, @permite);
                INSERT INTO apo_cuenta_aportacion (cuenta_aportacion_id, socio_id, version_producto_id, numero_cuenta, fecha_apertura, capital_aportado, certificados_emitidos, remanente_pendiente, estado)
                VALUES (@ctaApoId, @socioId, @verApoId, @numCta, '2026-01-01', @capital, @certs, @rem, 'ACTIVA');
                INSERT INTO con_asiento_contable (asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, estado, total_debe, total_haber, elaborado_por, aprobado_por, hash_registro)
                VALUES (@asientoId, @numAs, @periodoId, @fecha, 'DIARIO', 'AUTOMATICO', 'Aporte inicial', 'BORRADOR', @capital, @capital, @sys, NULL, @hash);
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia)
                VALUES (@d1, @asientoId, @ctaCaja, NULL, @capital, 0, 'Inicial'), (@d2, @asientoId, @ctaCap, @socioId, 0, @capital, 'Inicial');
                UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asientoId;
                INSERT INTO tes_transaccion (transaccion_id, comprobante, turno_id, tipo_id, socio_id, fecha_contable, fecha_hora_real, valor, estado, registrado_por, asiento_id, hash_registro)
                VALUES (@txId, @comp, NULL, @tipoSinEfe, @socioId, @fecha, @instante, @capital, 'V', @sys, @asientoId, @hash);
                INSERT INTO apo_movimiento_aportacion (movimiento_id, transaccion_id, cuenta_aportacion_id, version_producto_id, naturaleza, valor, saldo_resultante, certificados_emitidos, fecha_valor, secuencia_movimiento)
                VALUES (@movId, @txId, @ctaApoId, @verApoId, 'C', @capital, @capital, @certs, @fecha, 1);
                INSERT INTO con_matriz_contable (matriz_id, tipo_id, componente, cuenta_debe_id, cuenta_haber_id, vigente_desde)
                VALUES (@mApo, @tipoPago, 'FONDEO_APORTACION', @ctaCap, @ctaCartera, '2026-01-01');
                """,
                new
                {
                    prodApoId,
                    codProd = $"APO-{prodApoId[^6..]}",
                    verApoId,
                    permite = permiteAplicacionCredito ? 1 : 0,
                    ctaApoId,
                    socioId = socioId.ToString("D"),
                    numCta = $"APO-{ctaApoId[^6..]}",
                    capital = capitalCentavos,
                    certs = capitalCentavos / 2000L,
                    rem = capitalCentavos % 2000L,
                    asientoId,
                    numAs = $"AS-APO-{asientoId[^6..]}",
                    periodoId,
                    fecha = Fecha,
                    sys,
                    hash,
                    d1 = Guid.CreateVersion7().ToString("D"),
                    d2 = Guid.CreateVersion7().ToString("D"),
                    ctaCaja,
                    ctaCap,
                    ctaCartera,
                    txId,
                    comp = $"CMP-APO-{txId[^6..]}",
                    tipoSinEfe,
                    instante = Instante,
                    movId = Guid.CreateVersion7().ToString("D"),
                    mApo = Guid.CreateVersion7().ToString("D"),
                    tipoPago,
                });
        }
        finally
        {
            SesionDePrueba = prev;
        }
    }

    private Guid SembrarCuentaAhorroYMatricesFondeo(Guid socioId, long saldoInicialCentavos, string? codigoTipoSinEfectivo = null)
    {
        var productoAhoId = Guid.CreateVersion7();
        var versionId = Guid.CreateVersion7();
        var cuentaAhoId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var asientoId = Guid.CreateVersion7();
        var txId = Guid.CreateVersion7();
        var prev = SesionDePrueba;
        try
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            using var cn = AbrirConexion();
            var periodoId = cn.QuerySingle<string>("SELECT periodo_contable_id FROM con_periodo_contable WHERE estado = 'ABIERTO' LIMIT 1;");
            var ctaCaja = cn.QuerySingle<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105' AND vigente_hasta IS NULL LIMIT 1;");
            var ctaAhorro = cn.QuerySingle<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '210135' AND vigente_hasta IS NULL LIMIT 1;");
            var ctaCartera = cn.QuerySingle<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '140205' AND vigente_hasta IS NULL LIMIT 1;");
            var ctaInteres = cn.QuerySingle<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '510410' AND vigente_hasta IS NULL LIMIT 1;");
            var tipoSinEfe = cn.QuerySingle<string>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'TRANSF_AHO' LIMIT 1;");
            var hash = new string('a', 64);
            var sys = SesionActual.UsuarioSistemaId.ToString("D");

            cn.Execute(
                """
                INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde)
                VALUES (@prodId, 'AHORRO', @codProd, 'Ahorro Vista Pago', 'EN_EVALUACION', 0, '2026-01-01');
                INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha)
                VALUES (@evalId, @prodId, 'Riesgo bajo', 'BAJO', 'Control estándar', '2026-01-01');
                UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;
                INSERT INTO aho_version_producto (version_producto_id, producto_id, codigo, activo, retirable, saldo_minimo, numero_version)
                VALUES (@verId, @prodId, 'VISTA', 1, 1, 0, 1);
                INSERT INTO aho_cuenta_ahorro (cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura, saldo_contable, saldo_bloqueado, estado)
                VALUES (@ctaId, @socioId, @numCta, 'V', 'DA', '2026-01-01', @saldo, 0, 'ACTIVA');
                INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@ctaId, @verId);
                INSERT INTO con_asiento_contable (asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, estado, total_debe, total_haber, elaborado_por, aprobado_por, hash_registro)
                VALUES (@asientoId, @numAs, @periodoId, @fecha, 'DIARIO', 'AUTOMATICO', 'Saldo inicial', 'BORRADOR', @saldo, @saldo, @sys, NULL, @hash);
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia)
                VALUES (@d1, @asientoId, @ctaCaja, NULL, @saldo, 0, 'Inicial'), (@d2, @asientoId, @ctaAhorro, @socioId, 0, @saldo, 'Inicial');
                UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asientoId;
                INSERT INTO tes_transaccion (transaccion_id, comprobante, turno_id, tipo_id, socio_id, fecha_contable, fecha_hora_real, valor, estado, registrado_por, asiento_id, hash_registro)
                VALUES (@txId, @comp, NULL, @tipoSinEfe, @socioId, @fecha, @instante, @saldo, 'V', @sys, @asientoId, @hash);
                INSERT INTO aho_movimiento_ahorro (movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id, naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento)
                VALUES (@movId, @txId, @ctaId, @verId, 'C', @saldo, @saldo, @fecha, 1);
                INSERT INTO con_matriz_contable (matriz_id, tipo_id, componente, cuenta_debe_id, cuenta_haber_id, vigente_desde)
                VALUES (@mEfe, @tipoPago, 'FONDEO_EFECTIVO', @ctaCaja, @ctaCartera, '2026-01-01'),
                       (@mAho, @tipoPago, 'FONDEO_AHORRO', @ctaAhorro, @ctaCartera, '2026-01-01');
                """,
                new
                {
                    prodId = productoAhoId.ToString("D"),
                    codProd = $"AHO-MF-{productoAhoId.ToString("N")[^6..]}",
                    evalId = evalId.ToString("D"),
                    verId = versionId.ToString("D"),
                    ctaId = cuentaAhoId.ToString("D"),
                    socioId = socioId.ToString("D"),
                    numCta = $"AHO-MF-{cuentaAhoId.ToString("N")[^6..]}",
                    saldo = saldoInicialCentavos,
                    asientoId = asientoId.ToString("D"),
                    numAs = $"AS-MF-{asientoId.ToString("N")[^6..]}",
                    periodoId,
                    fecha = Fecha,
                    sys,
                    hash,
                    d1 = Guid.CreateVersion7().ToString("D"),
                    d2 = Guid.CreateVersion7().ToString("D"),
                    ctaCaja,
                    ctaAhorro,
                    ctaCartera,
                    txId = txId.ToString("D"),
                    comp = $"CMP-MF-{txId.ToString("N")[^6..]}",
                    tipoSinEfe,
                    instante = Instante,
                    movId = Guid.CreateVersion7().ToString("D"),
                    mEfe = Guid.CreateVersion7().ToString("D"),
                    mAho = Guid.CreateVersion7().ToString("D"),
                    tipoPago = TipoPagoCreditoId,
                });

            if (!string.IsNullOrWhiteSpace(codigoTipoSinEfectivo))
            {
                var tipoId = Guid.CreateVersion7().ToString("D");
                cn.Execute(
                    """
                    INSERT INTO tes_tipo_transaccion (tipo_id, codigo, modulo, naturaleza, afecta_efectivo, permitida_norma, requiere_doble_firma, monto_doble_firma)
                    VALUES (@tipoId, @codigo, 'CRE', 'I', 0, 1, 0, 0);
                    INSERT INTO con_matriz_contable (matriz_id, tipo_id, componente, cuenta_debe_id, cuenta_haber_id, vigente_desde)
                    VALUES (@m1, @tipoId, 'FONDEO_AHORRO', @ctaAhorro, @ctaCartera, '2026-01-01'),
                           (@m2, @tipoId, 'CAPITAL', @ctaAhorro, @ctaCartera, '2026-01-01'),
                           (@m3, @tipoId, 'INTERES', @ctaAhorro, @ctaInteres, '2026-01-01');
                    """,
                    new
                    {
                        tipoId,
                        codigo = codigoTipoSinEfectivo,
                        m1 = Guid.CreateVersion7().ToString("D"),
                        m2 = Guid.CreateVersion7().ToString("D"),
                        m3 = Guid.CreateVersion7().ToString("D"),
                        ctaAhorro,
                        ctaCartera,
                        ctaInteres,
                    });
            }
        }
        finally
        {
            SesionDePrueba = prev;
        }

        return cuentaAhoId;
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record Escenario(
        UsuarioPrueba Cajero,
        UsuarioPrueba Supervisor,
        Guid TurnoId,
        Guid SocioId,
        Guid CreditoId,
        Guid CuotaId,
        string NumeroOperacion);
}
