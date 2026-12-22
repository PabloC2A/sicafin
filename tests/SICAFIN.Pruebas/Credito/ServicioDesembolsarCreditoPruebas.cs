using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using CreditoDominio = SICAFIN.Dominio.Credito.Credito;

namespace SICAFIN.Pruebas.Credito;

[Trait("Historia", "SCRUM-73")]
public sealed class ServicioDesembolsarCreditoPruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficialCredito = Guid.Parse("9798af13-7c10-5ba2-8dc0-92c718ff0a8b");
    private static readonly Guid IdRolSupervisor = Guid.Parse("6a31bf94-9685-5d93-bf99-96592be6a4ce");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly Guid IdCuentaBancoContable = Guid.Parse("203b484e-563c-5c93-84cd-23e9ce5339dc");
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static int _secuencia;

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-73/CA-1")]
    [Trait("Criterio", "SCRUM-73/CA-7")]
    [Trait("Criterio", "SCRUM-73/CA-8")]
    [Trait("Criterio", "SCRUM-73/CA-9")]
    [Trait("Criterio", "SCRUM-73/CA-10")]
    [Trait("Criterio", "SCRUM-73/CA-11")]
    public async Task FlujoPrincipal_CreditoConcedido_ConDobleFirmaYSinTurnoAcreditaNetoContabilizaYEsIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCentavos: 100_000L, pctEncajeProducto: 50_000L, tasaNominalProducto: 50_000L);
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        // 1) Sin solicitud de aprobación previa -> crea intención R-03 pendiente y no exige turno.
        var pendiente = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId),
            ct);

        Assert.True(pendiente.Exito, pendiente.Error?.Mensaje);
        Assert.True(pendiente.Datos!.PendienteDobleFirma);
        Assert.NotNull(pendiente.Datos.SolicitudAprobacionId);
        Assert.Equal(95_000L, pendiente.Datos.ValorNetoCentavos);

        // Sin aprobación del supervisor, no puede ejecutarse.
        var rechazoPendiente = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                SolicitudAprobacionId: pendiente.Datos.SolicitudAprobacionId),
            ct);
        VerificarRechazo(rechazoPendiente, CodigosError.Tes013);

        // 2) Supervisor distinto aprueba la solicitud R-03 y se ejecuta el desembolso sin turno (canal CUENTA_AHORRO).
        AprobarSolicitudDobleFirma(pendiente.Datos.SolicitudAprobacionId!.Value, esc.Supervisor);

        var cmdEjecucion = Guid.CreateVersion7();
        var comandoEjecucion = new DesembolsarCreditoComando(
            cmdEjecucion,
            esc.CreditoId,
            SolicitudAprobacionId: pendiente.Datos.SolicitudAprobacionId,
            AprobadoPor: esc.Supervisor.Id);

        var res = await servicio.DesembolsarParaServicio(comandoEjecucion, ct);
        Assert.True(res.Exito, res.Error?.Mensaje);
        var dto = res.Datos!;

        Assert.False(dto.PendienteDobleFirma);
        Assert.Equal("VIGENTE", dto.EstadoCredito);
        Assert.Equal("CUENTA_AHORRO", dto.CanalDesembolso);
        Assert.Equal(FechaOperativaSemilla, dto.FechaDesembolso);
        Assert.Equal(95_000L, dto.ValorNetoCentavos);
        Assert.Equal(5_000L, dto.ValorRetenidoReservaCentavos);
        Assert.Equal(100_000L, dto.SaldoCapitalCentavos);
        Assert.Equal(100_000L, dto.SaldoCuentaResultanteCentavos);
        Assert.NotNull(dto.TransaccionId);
        Assert.NotNull(dto.AsientoId);
        Assert.NotNull(dto.MovimientoAhorroId);

        // 3) Idempotencia.
        var repetido = await servicio.DesembolsarParaServicio(comandoEjecucion, ct);
        Assert.True(repetido.Exito, repetido.Error?.Mensaje);
        Assert.Equal(dto.DesembolsoId, repetido.Datos!.DesembolsoId);
        Assert.Equal(dto.TransaccionId, repetido.Datos.TransaccionId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_desembolso WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(5_000L, cn.ExecuteScalar<long>(
            "SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaAhorroId.ToString("D") }));
        Assert.Equal(5_000L, cn.ExecuteScalar<long>(
            "SELECT valor FROM aho_bloqueo_ahorro WHERE credito_id = @id AND tipo = 'ENCAJE_CREDITO' AND estado = 'VIGENTE';",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-73/CA-2")]
    [Trait("Criterio", "SCRUM-73/CA-6")]
    public async Task Flujo4a_PeriodoContableCerrado_RechazaSinGrabarNadaYTraduceCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCentavos: 100_000L, estadoPeriodoNoviembre: "CERRADO");
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        var pendiente = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId),
            ct);
        Assert.True(pendiente.Exito, pendiente.Error?.Mensaje);
        AprobarSolicitudDobleFirma(pendiente.Datos!.SolicitudAprobacionId!.Value, esc.Supervisor);

        var res = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                SolicitudAprobacionId: pendiente.Datos.SolicitudAprobacionId),
            ct);

        Assert.False(res.Exito);
        Assert.NotNull(res.Error);
        Assert.StartsWith("E-", res.Error.Codigo, StringComparison.Ordinal);

        using var cn = AbrirConexion();
        Assert.Equal("CONCEDIDO", cn.ExecuteScalar<string>(
            "SELECT estado FROM cre_credito WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_desembolso WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id = @cta;",
            new { cta = esc.CuentaAhorroId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-73/CA-1")]
    [Trait("Criterio", "SCRUM-73/CA-3")]
    public async Task Flujo1a_AnularCreditoConcedido_CancelaCreditoYLiberaBloqueoGarante()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCentavos: 150_000L, crearBloqueoGaranteCentavos: 75_000L);
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        var res = await servicio.AnularCreditoParaServicio(
            new AnularCreditoConcedidoComando(Guid.CreateVersion7(), esc.CreditoId, "Socio desiste antes del desembolso"),
            ct);

        Assert.True(res.Exito, res.Error?.Mensaje);
        var dto = res.Datos!;
        Assert.Equal("CANCELADO", dto.EstadoCredito);
        Assert.Equal(1, dto.BloqueosLiberados);
        Assert.Equal(75_000L, dto.MontoBloqueosLiberadosCentavos);

        using var cn = AbrirConexion();
        Assert.Equal("CANCELADO", cn.ExecuteScalar<string>(
            "SELECT estado FROM cre_credito WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal("LIBERADO", cn.ExecuteScalar<string>(
            "SELECT estado FROM aho_bloqueo_ahorro WHERE bloqueo_id = @bid;",
            new { bid = esc.BloqueoGaranteId!.Value.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cta;",
            new { cta = esc.CuentaGaranteId!.Value.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-73/CA-4")]
    [Trait("Criterio", "SCRUM-73/CA-12")]
    public async Task Flujo2a_NetoAlcanzaUmbralResu_NoAcreditaAhorroDesviaOrdenPagoYGeneraAlertaDinamica()
    {
        var ct = TestContext.Current.CancellationToken;
        // UMBRAL_RESU vigente = 10_000.00 USD; cambiamos dinámicamente a 2_000.00 USD (200_000 centavos) para.
        var esc = PrepararEscenario(montoCentavos: 250_000L);
        ActualizarParametroVigente("UMBRAL_RESU", 200_000L);

        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        // 1) Sin orden de pago no en efectivo -> rechaza acreditación a cuenta y genera alerta RESU.
        var rechazo = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId),
            ct);
        VerificarRechazo(rechazo, "E-PLA-TOPE-RESU");

        // 2) Con cuenta institucional y evidencia -> desvía a ORDEN_PAGO sin acreditar ahorro y genera alerta PLA.
        var cmdPend = new DesembolsarCreditoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            CanalDesembolso: "CUENTA_AHORRO",
            CuentaInstitucionalId: esc.CuentaInstitucionalId,
            EvidenciaOrdenPago: "TRANSF-BCE-2026-8891");

        var pend = await servicio.DesembolsarParaServicio(cmdPend, ct);
        Assert.True(pend.Exito, pend.Error?.Mensaje);
        Assert.True(pend.Datos!.PendienteDobleFirma);
        AprobarSolicitudDobleFirma(pend.Datos.SolicitudAprobacionId!.Value, esc.Supervisor);

        var res = await servicio.DesembolsarParaServicio(
            cmdPend with { ComandoId = Guid.CreateVersion7(), SolicitudAprobacionId = pend.Datos.SolicitudAprobacionId },
            ct);

        Assert.True(res.Exito, res.Error?.Mensaje);
        var dto = res.Datos!;
        Assert.Equal("ORDEN_PAGO", dto.CanalDesembolso);
        Assert.Equal("VIGENTE", dto.EstadoCredito);
        Assert.Null(dto.MovimientoAhorroId);
        Assert.NotNull(dto.MovimientoBancarioId);
        Assert.NotNull(dto.AlertaLavadoId);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cta;",
            new { cta = esc.CuentaAhorroId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM tes_movimiento_bancario WHERE mov_banco_id = @id AND referencia = 'TRANSF-BCE-2026-8891';",
            new { id = dto.MovimientoBancarioId!.Value.ToString("D") }));
        Assert.Equal("PENDIENTE", cn.ExecuteScalar<string>(
            "SELECT estado FROM pla_alerta_lavado WHERE alerta_lavado_id = @aid;",
            new { aid = dto.AlertaLavadoId!.Value.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-73/CA-5")]
    public async Task Flujo2b_TasaEfectivaSuperaMaximaVigenteEnDesembolso_RechazaYNoDesembolsa()
    {
        var ct = TestContext.Current.CancellationToken;
        // Concedido dentro de una tasa alta (20%), luego baja el techo vigente del segmento a 14% antes del desembolso.
        var esc = PrepararEscenario(montoCentavos: 100_000L, tasaNominalProducto: 150_000L, tasaMaximaSegmento: 250_000L);
        ReemplazarTasaMaximaSegmento(esc.SegmentoId, 140_000L);

        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        var res = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId),
            ct);

        VerificarRechazo(res, "E-CRE-TASA-SUPERA-MAXIMA");
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-73/CA-6")]
    public async Task DisparadoresBase_RechazanConCodigoFuncionalNuncaTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCentavos: 100_000L, tasaNominalProducto: 150_000L, tasaMaximaSegmento: 250_000L);

        // 1) Provocar trg_aho_movimiento_ahorro__cuenta_cancelada (E-AHO-007)
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE aho_cuenta_ahorro SET estado = 'CANCELADA', fecha_cierre = '2026-11-26', causal_cierre = 'TEST' WHERE cuenta_ahorro_id = @cta;",
                new { cta = esc.CuentaAhorroId.ToString("D") });
        }

        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);
        var resCuentaCancelada = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId),
            ct);
        VerificarRechazo(resCuentaCancelada, CodigosError.Aho007);
        Assert.DoesNotContain("SQLite Error", resCuentaCancelada.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 2) Provocar directamente trg_cre_credito__tasa_maxima_desembolso (E-CRE-001) y verificar traducción sin SQL.
        var esc2 = PrepararEscenario(montoCentavos: 100_000L, tasaNominalProducto: 150_000L, tasaMaximaSegmento: 250_000L);
        var traductor = new TraductorErrores();
        using var cn2 = AbrirConexion();
        using var tx = cn2.BeginTransaction(deferred: false);
        var ex = Assert.Throws<SqliteException>(() => cn2.Execute(
            """
            UPDATE cre_credito
            SET fecha_desembolso = '2026-11-26',
                tasa_maxima_aplicada = 999999,
                saldo_capital = 100000,
                estado = 'VIGENTE'
            WHERE credito_id = @id;
            """,
            new { id = esc2.CreditoId.ToString("D") },
            tx));

        var errorTraducido = traductor.Traducir(ex);
        Assert.Equal(CodigosError.Cre001, errorTraducido.Codigo);
        Assert.DoesNotContain("SQLite Error", errorTraducido.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-73/CA-7")]
    [Trait("Criterio", "SCRUM-73/CA-12")]
    public async Task DesembolsoEnEfectivo_ExigeTurnoAbiertoYRespetaEfectivoMaximoDinamico()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(montoCentavos: 150_000L, abrirTurnoCajero: false);
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.OficialCredito);

        // 1) R-01: sin turno ABIERTO rechaza entrega en efectivo.
        var sinTurno = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId, CanalDesembolso: "EFECTIVO"),
            ct);
        VerificarRechazo(sinTurno, "E-TES-TURNO-NO-ABIERTO");

        // 2): al bajar EFECTIVO_MAXIMO en reg_parametro_normativo a 1_000.00 USD (100_000 centavos), bloquea 1_500.00 USD.
        var turnoId = AbrirTurnoParaUsuario(esc.OficialCredito.Id, esc.CajaId, 500_000L);
        ActualizarParametroVigente("EFECTIVO_MAXIMO", 100_000L);

        var bloqueadoEfectivo = await servicio.DesembolsarParaServicio(
            new DesembolsarCreditoComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                CanalDesembolso: "EFECTIVO",
                TurnoId: turnoId),
            ct);
        VerificarRechazo(bloqueadoEfectivo, "E-PLA-EFECTIVO-MAXIMO");
    }

    [Theory]
    [InlineData(50_000L, true)]
    [InlineData(150_000L, false)]
    [Trait("Categoria", "Dominio")]
    [Trait("Criterio", "SCRUM-73/CA-1")]
    [Trait("Criterio", "SCRUM-73/CA-3")]
    [Trait("Criterio", "SCRUM-73/CA-5")]
    public void Dominio_DesembolsarYAnular_ValidanEstadosEncajeYTasaMaxima(long tasaNominal, bool admiteDesembolso)
    {
        var creditoId = Guid.CreateVersion7();
        var seg = SegmentoCredito.Crear(Guid.CreateVersion7(), "CONS", "Consumo").Valor;
        seg.FijarTasaMaxima(Guid.CreateVersion7(), Tasa.DePorcentaje(18m), new DateOnly(2026, 1, 1), Guid.CreateVersion7(), AhoraBaseUtc);

        var tabla = CrearTabla(creditoId, 100_000L, tasaNominal);
        var cred = CreditoDominio.Reconstruir(
            creditoId,
            "OP-DOM-001",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Dinero.DeDolares(1_000m),
            12,
            "MENSUAL",
            TipoOrigenCredito.Nueva,
            null,
            "PROPIO",
            "CREDITO",
            "NA",
            "CONSUMO",
            "GENERAL",
            "170101",
            null,
            "GQ",
            FechaOperativaSemilla,
            FechaOperativaSemilla.AddMonths(12),
            Tasa.DeMillonesimas(tasaNominal),
            tabla.TasaEfectivaAnual,
            null,
            null,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            0,
            EstadoCarteraCredito.PorVencer,
            EstadoCredito.Concedido,
            TituloCredito.Reconstruir(Guid.CreateVersion7(), creditoId, TipoTituloCredito.Pagare, "PAG-1", FechaOperativaSemilla, "Bóveda", null, null),
            tabla.Cuotas,
            []);

        var pctEncaje = Tasa.DePorcentaje(5m);

        // Segmento con tasa tope menor falla.
        var segBajo = SegmentoCredito.Crear(Guid.CreateVersion7(), "CONS", "Consumo").Valor;
        segBajo.FijarTasaMaxima(Guid.CreateVersion7(), Tasa.DePorcentaje(12m), new DateOnly(2026, 1, 1), Guid.CreateVersion7(), AhoraBaseUtc);
        var falloTasa = cred.Desembolsar(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), FechaOperativaSemilla, segBajo, pctEncaje);
        Assert.True(falloTasa.EsFallo);

        // Desembolso válido calcula encaje 5% (50 USD) y neto 950 USD.
        var ok = cred.Desembolsar(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), FechaOperativaSemilla, seg, pctEncaje);
        if (!admiteDesembolso)
        {
            Assert.True(ok.EsFallo);
            Assert.Equal("E-CRE-TASA-SUPERA-MAXIMA", ok.Error.Codigo);
            Assert.Equal(EstadoCredito.Concedido, cred.Estado);
            Assert.Equal(Dinero.Cero, cred.SaldoCapital);
            Assert.Null(cred.FechaDesembolso);
            return;
        }

        Assert.True(ok.EsExito);
        Assert.Equal(EstadoCredito.Vigente, cred.Estado);
        Assert.Equal(95_000L, ok.Valor.ValorNeto.Centavos);
        Assert.Equal(100_000L, cred.SaldoCapital.Centavos);

        // Ya vigente no puede anularse.
        var falloAnular = cred.Anular("Desistimiento");
        Assert.True(falloAnular.EsFallo);

        // Crédito concedido distinto sí se anula.
        var credAnulable = CreditoDominio.Reconstruir(
            Guid.CreateVersion7(),
            "OP-DOM-002",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Dinero.DeDolares(500m),
            6,
            "MENSUAL",
            TipoOrigenCredito.Nueva,
            null,
            "PROPIO",
            "CREDITO",
            "NA",
            "CONSUMO",
            "GENERAL",
            "170101",
            null,
            "GQ",
            FechaOperativaSemilla,
            FechaOperativaSemilla.AddMonths(6),
            Tasa.DePorcentaje(15m),
            Tasa.DePorcentaje(15m),
            null,
            null,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            0,
            EstadoCarteraCredito.PorVencer,
            EstadoCredito.Concedido,
            TituloCredito.Reconstruir(Guid.CreateVersion7(), creditoId, TipoTituloCredito.Pagare, "PAG-2", FechaOperativaSemilla, "Bóveda", null, null),
            [],
            []);
        var anulado = credAnulable.Anular("Socio desiste");
        Assert.True(anulado.EsExito);
        Assert.Equal(EstadoCredito.Cancelado, credAnulable.Estado);
    }

    private ServicioDesembolsarCredito CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);
        var sesion = new SesionActual();
        var parametros = new ParametrosVigentes(consultas);
        var limites = new VerificarLimites(uow, parametros, new LimitesNormativosRepositorio(), traductor);
        var sesionesRepo = new SesionUsuarioRepositorio();
        var controlLavado = new ServicioControlLavadoEnEfectivo(
            ejecutor,
            uow,
            parametros,
            new ControlLavadoRepositorio(),
            new AlertaLavadoRepositorio(),
            new FormularioLicitudRepositorio(),
            sesionesRepo,
            sesion,
            traductor,
            reloj,
            limites);
        var contabilizar = new Contabilizar(
            uow,
            sesion,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        return new ServicioDesembolsarCredito(
            ejecutor,
            uow,
            new CreditoRepositorio(),
            new DesembolsoCreditoRepositorio(),
            new ProductoCreditoRepositorio(),
            new SegmentoCreditoRepositorio(consultas),
            new CuentaAhorroRepositorio(),
            new BloqueoAhorroRepositorio(),
            new TurnoCajaRepositorio(),
            contabilizar,
            controlLavado,
            limites,
            new AlertaLavadoRepositorio(),
            new UsuarioRepositorio(consultas),
            sesionesRepo,
            sesion,
            reloj);
    }

    private EscenarioD56 PrepararEscenario(
        long montoCentavos = 100_000L,
        long tasaNominalProducto = 150_000L,
        long pctEncajeProducto = 0L,
        long? tasaMaximaSegmento = null,
        string estadoPeriodoNoviembre = "ABIERTO",
        long crearBloqueoGaranteCentavos = 0L,
        bool abrirTurnoCajero = false)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var seq = Interlocked.Increment(ref _secuencia);
        var sufijo = $"{seq:D4}{Guid.CreateVersion7().ToString("N")[^6..]}";
        var oficial = SembrarUsuario(cn, tx, $"oficial.{sufijo}", $"181{seq:D7}", IdRolOficialCredito, "OFICIAL_CREDITO");
        var supervisor = SembrarUsuario(cn, tx, $"super.{sufijo}", $"182{seq:D7}", IdRolSupervisor, "SUPERVISOR");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new { rol = IdRolOficialCredito.ToString("D"), permiso = ServicioDesembolsarCredito.PermisoDesembolsarCredito },
            tx);

        cn.Execute(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            SELECT @ejId, 2026, 'ABIERTO'
            WHERE NOT EXISTS (SELECT 1 FROM con_ejercicio WHERE anio = 2026);

            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            SELECT @perId, (SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1), 11, @estadoPeriodo
            WHERE NOT EXISTS (
                SELECT 1
                FROM con_periodo_contable p
                JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
                WHERE e.anio = 2026 AND p.mes = 11
            );
            """,
            new
            {
                ejId = Guid.CreateVersion7().ToString("D"),
                perId = Guid.CreateVersion7().ToString("D"),
                estadoPeriodo = estadoPeriodoNoviembre,
            },
            tx);

        var parroquiaId = $"PAR-{sufijo}";
        var cantonId = $"CAN-{sufijo}";
        var provinciaId = $"PRV-{sufijo}";
        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var segmentoId = tasaMaximaSegmento.HasValue ? Guid.CreateVersion7() : IdSegmentoConsumo;
        var productoCreditoId = Guid.CreateVersion7();
        var productoAhorroId = Guid.CreateVersion7();
        var versionProductoId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var cuentaAhorroId = Guid.CreateVersion7();
        var personaGaranteId = Guid.CreateVersion7();
        var socioGaranteId = Guid.CreateVersion7();
        var cuentaGaranteId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES (@provinciaId, 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES (@cantonId, @provinciaId, 'Quito');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (@parroquiaId, @cantonId, 'Centro', 'URBANA');

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrgId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionOrgId, @numRes, 'CREDITO', 'Aprobación D5.6', 5, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo)
            SELECT @manualId, 'CREDITO'
            WHERE NOT EXISTS (SELECT 1 FROM pla_manual_interno WHERE tipo = 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (
                @versionManualId,
                (SELECT manual_id FROM pla_manual_interno WHERE tipo = 'CREDITO' LIMIT 1),
                COALESCE((SELECT MAX(version) + 1 FROM pla_version_manual), 1),
                @resolucionId,
                '2026-01-05'
            );
            """,
            new
            {
                provinciaId,
                cantonId,
                parroquiaId,
                organoId = organoId.ToString("D"),
                sesionOrgId = sesionOrgId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                numRes = $"RES-D56-{sufijo}",
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualId.ToString("D"),
            },
            tx);

        if (tasaMaximaSegmento is { } tasaMax)
        {
            cn.Execute(
                """
                INSERT INTO cre_segmento_credito (segmento_id, codigo, nombre)
                VALUES (@segmentoId, @codigoSeg, 'Segmento Prueba D56');

                INSERT INTO cre_tasa_maxima (tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, registrado_en)
                VALUES (
                    @tasaMaximaId,
                    @segmentoId,
                    (SELECT norma_id FROM reg_norma LIMIT 1),
                    @tasaMax,
                    '2026-01-01',
                    '2026-01-01T00:00:00.000Z'
                );
                """,
                new
                {
                    segmentoId = segmentoId.ToString("D"),
                    codigoSeg = $"SEG-{sufijo}",
                    tasaMaximaId = Guid.CreateVersion7().ToString("D"),
                    tasaMax,
                },
                tx);
        }

        // Asegurar oficial de cumplimiento vigente para alertas PLA.
        if (cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_oficial_cumplimiento WHERE fecha_separacion IS NULL;", transaction: tx) == 0L)
        {
            var pOficialId = Guid.CreateVersion7();
            var cpOficialId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @pId, 'N', 'C', @ident, 'Oficial', 'Cumplimiento',
                    '1985-04-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T00:00:00.000Z'
                );
                INSERT INTO pla_contraparte (
                    contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual, frecuencia_actualizacion_meses,
                    ultima_actualizacion, desde
                ) VALUES (@cpId, @pId, 'EMPLEADO', 'BAJO', 12, '2026-01-01', '2026-01-01');
                INSERT INTO pla_oficial_cumplimiento (
                    oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                    numero_calificacion_seps, fecha_calificacion, codigo_uafe, horas_capacitacion_pla
                ) VALUES (@ofId, @cpId, 'INTERNO', 'TITULAR', @resId, 'SEPS-OC-D56', '2026-01-05', 'UAFE-D56', 40);
                """,
                new
                {
                    pId = pOficialId.ToString("D"),
                    ident = $"183{seq:D7}",
                    cpId = cpOficialId.ToString("D"),
                    ofId = Guid.CreateVersion7().ToString("D"),
                    resId = resolucionId.ToString("D"),
                },
                tx);
        }

        // Asegurar oficina y caja para R-01.
        var oficinaId = cn.ExecuteScalar<string?>("SELECT oficina_id FROM reg_oficina LIMIT 1;", transaction: tx);
        if (string.IsNullOrEmpty(oficinaId))
        {
            var instId = cn.ExecuteScalar<string?>("SELECT institucion_id FROM reg_institucion LIMIT 1;", transaction: tx);
            if (string.IsNullOrEmpty(instId))
            {
                instId = Guid.CreateVersion7().ToString("D");
                cn.Execute(
                    """
                    INSERT INTO reg_institucion (
                        institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                        estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
                    ) VALUES (
                        @instId, @rucInst, 'Caja Prueba D56', 'COMUNAL', 'SEPS-D56-001', '2023-01-01',
                        'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@d56.ec'
                    );
                    """,
                    new { instId, rucInst = $"1798{seq:D9}" },
                    tx);
            }

            oficinaId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                """
                INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
                VALUES (@ofId, @instId, @parId, 'OF-D56', 'Av. Central 100', 1);
                """,
                new { ofId = oficinaId, instId, parId = parroquiaId },
                tx);
        }

        var cajaId = Guid.CreateVersion7();
        cn.Execute(
            "INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo) VALUES (@cajaId, @ofId, 'VENTANILLA', 5000000);",
            new { cajaId = cajaId.ToString("D"), ofId = oficinaId },
            tx);

        if (abrirTurnoCajero)
        {
            cn.Execute(
                """
                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turnoId, @cajaId, @cajeroId, '2026-11-26', 500000, 500000, 'ABIERTO');
                """,
                new { turnoId = Guid.CreateVersion7().ToString("D"), cajaId = cajaId.ToString("D"), cajeroId = oficial.Id.ToString("D") },
                tx);
        }

        // Cuenta institucional para desvío RESU.
        var personaBancoId = Guid.CreateVersion7();
        var entidadSfnId = Guid.CreateVersion7();
        var cuentaInstitucionalId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pBcoId, 'J', 'R', @rucBco, 'Banco Nacional', 'Banco Nacional S.A.',
                '1980-01-01', 'NA', 'NO_APLICA', 'ECU', 'ECU', 'NO_APLICA',
                'OTRO', 'FINANCIERA', 0, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO tes_entidad_sfn (entidad_sfn_id, persona_id, tipo, codigo_entidad)
            VALUES (@entId, @pBcoId, 'BANCO', 'BCO01');
            INSERT INTO tes_cuenta_institucional (cuenta_inst_id, entidad_sfn_id, numero, tipo, firmas_autorizadas, cuenta_contable_id)
            VALUES (@ctaInstId, @entId, @numInst, 'AHORROS', 'Gerente y Tesorero', @ctaContable);
            """,
            new
            {
                pBcoId = personaBancoId.ToString("D"),
                rucBco = $"1790{seq:D9}",
                entId = entidadSfnId.ToString("D"),
                ctaInstId = cuentaInstitucionalId.ToString("D"),
                numInst = $"INST-{sufijo}",
                ctaContable = IdCuentaBancoContable.ToString("D"),
            },
            tx);

        var evalCreId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodCreId, 'CREDITO', @codCre, 'Crédito D56', 'EN_EVALUACION', 0, @resId, '2026-01-05');

            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalCreId, @prodCreId, 'Riesgo crediticio', 'MEDIO', 'Control', @resId, '2026-01-05');

            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalCreId WHERE producto_id = @prodCreId;

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@prodCreId, @segId, 'Crédito D56', 'FRANCES', @tasaNom, 5000000, 36, @pctEncaje, 0, @resId);
            """,
            new
            {
                prodCreId = productoCreditoId.ToString("D"),
                codCre = $"CRE-D56-{sufijo}",
                resId = resolucionId.ToString("D"),
                evalCreId = evalCreId.ToString("D"),
                segId = segmentoId.ToString("D"),
                tasaNom = tasaNominalProducto,
                pctEncaje = pctEncajeProducto,
            },
            tx);

        if (cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_producto_financiero WHERE tipo = 'AHORRO';", transaction: tx) == 0L)
        {
            var evalAhoId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
                VALUES (@prodAhoId, 'AHORRO', @codAho, 'Ahorro Vista D56', 'EN_EVALUACION', 0, @resId, '2026-01-05');

                INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
                VALUES (@evalAhoId, @prodAhoId, 'Riesgo lavado', 'BAJO', 'Control', @resId, '2026-01-05');

                UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalAhoId WHERE producto_id = @prodAhoId;

                INSERT INTO aho_version_producto (version_producto_id, producto_id, codigo, activo, retirable, resolucion_id, saldo_minimo)
                VALUES (@compId, @prodAhoId, 'COMP-VISTA', 1, 1, @resId, 0);
                """,
                new
                {
                    prodAhoId = productoAhorroId.ToString("D"),
                    codAho = $"AHO-D56-{sufijo}",
                    resId = resolucionId.ToString("D"),
                    evalAhoId = evalAhoId.ToString("D"),
                    compId = versionProductoId.ToString("D"),
                },
                tx);
        }

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pSocioId, 'N', 'C', @idSocio, 'Luis', 'Quispe',
                '1989-02-12', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 150000, 0, '2026-01-01T00:00:00.000Z'
            ), (
                @pGarId, 'N', 'C', @idGar, 'María', 'Vega',
                '1987-09-20', 'F', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 140000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO pla_contraparte (
                contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual, frecuencia_actualizacion_meses,
                ultima_actualizacion, desde
            ) VALUES (@cpSocioId, @pSocioId, 'SOCIO', 'BAJO', 12, '2026-01-01', '2026-01-01');

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @pSocioId, @numSocio, '2024-01-15', 'ACTIVO', 0),
                   (@socioGarId, @pGarId, @numGar, '2024-01-15', 'ACTIVO', 0);

            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                saldo_contable, saldo_bloqueado, estado
            ) VALUES (
                @ctaSocioId, @socioId, @numCtaSocio, 'V', 'DA', '2025-01-15', 0, 0, 'ACTIVA'
            ), (
                @ctaGarId, @socioGarId, @numCtaGar, 'V', 'DA', '2025-01-15', @saldoGarante, @bloqueoGarante, 'ACTIVA'
            );
            INSERT INTO aho_contrato_ahorro(cuenta_ahorro_id,version_producto_id) VALUES (@ctaSocioId,@versionId),(@ctaGarId,@versionId);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solId, @socioId, @prodCreId, @verManualId, @monto, 12,
                'Capital de trabajo', 120000, 20000, 0, @resId, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
                destino_financiero, actividad_destino, parroquia_destino_id, clase_garantia,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                fecha_desembolso, tasa_maxima_aplicada, saldo_capital, estado_cartera, estado
            ) VALUES (
                @credId, @numOp, @solId, @socioId, @prodCreId, @monto, 12,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CREDITO', 'NA',
                'CONSUMO', 'GENERAL', @parId, 'GQ',
                '2026-11-26', '2027-11-26', @tasaNom, @tasaNom,
                NULL, NULL, 0, 'POR_VENCER', 'CONCEDIDO'
            );

            INSERT INTO cre_titulo_credito (titulo_id, credito_id, tipo, numero, fecha_suscripcion, custodio)
            VALUES (@tituloId, @credId, 'PAGARE', @numPagare, '2026-11-26', 'Bóveda Central');
            """,
            new
            {
                prodCreId = productoCreditoId.ToString("D"),
                resId = resolucionId.ToString("D"),
                tasaNom = tasaNominalProducto,
                pSocioId = personaSocioId.ToString("D"),
                pGarId = personaGaranteId.ToString("D"),
                idSocio = $"184{seq:D7}",
                idGar = $"185{seq:D7}",
                cpSocioId = Guid.CreateVersion7().ToString("D"),
                socioId = socioId.ToString("D"),
                socioGarId = socioGaranteId.ToString("D"),
                numSocio = $"SOC-D56-{sufijo}",
                numGar = $"GAR-D56-{sufijo}",
                versionId = cn.ExecuteScalar<string>("SELECT version_producto_id FROM aho_version_producto WHERE activo = 1;", transaction: tx),
                ctaSocioId = cuentaAhorroId.ToString("D"),
                ctaGarId = cuentaGaranteId.ToString("D"),
                numCtaSocio = $"AHO-S-{sufijo}",
                numCtaGar = $"AHO-G-{sufijo}",
                saldoGarante = crearBloqueoGaranteCentavos > 0 ? crearBloqueoGaranteCentavos : 0L,
                bloqueoGarante = crearBloqueoGaranteCentavos,
                solId = solicitudId.ToString("D"),
                verManualId = versionManualId.ToString("D"),
                monto = montoCentavos,
                credId = creditoId.ToString("D"),
                numOp = $"OP-D56-{sufijo}",
                parId = parroquiaId,
                tituloId = Guid.CreateVersion7().ToString("D"),
                numPagare = $"PAG-D56-{sufijo}",
            },
            tx);

        var tabla = CrearTabla(creditoId, montoCentavos, tasaNominalProducto);
        cn.Execute(
            """
            INSERT INTO cre_cuota_credito (
                cuota_id, credito_id, numero, vencimiento, capital, interes, capital_pagado, interes_pagado, estado
            ) VALUES (@id, @credito, @numero, @vencimiento, @capital, @interes, 0, 0, 'PENDIENTE');
            """,
            tabla.Cuotas.Select(c => new
            {
                id = c.CuotaId.ToString("D"),
                credito = creditoId.ToString("D"),
                numero = c.Numero,
                vencimiento = c.Vencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                capital = c.Capital.Centavos,
                interes = c.Interes.Centavos,
            }), tx);

        Guid? bloqueoGaranteId = null;
        if (crearBloqueoGaranteCentavos > 0)
        {
            bloqueoGaranteId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO cre_garante_credito (garante_id, credito_id, socio_garante_id, pct_bloqueo)
                VALUES (@garId, @credId, @socioGarId, 500000);

                INSERT INTO aho_bloqueo_ahorro (bloqueo_id, cuenta_ahorro_id, tipo, credito_id, valor, desde, estado)
                VALUES (@bloqId, @ctaGarId, 'GARANTE', @credId, @valor, '2026-11-26', 'VIGENTE');
                """,
                new
                {
                    garId = Guid.CreateVersion7().ToString("D"),
                    credId = creditoId.ToString("D"),
                    socioGarId = socioGaranteId.ToString("D"),
                    bloqId = bloqueoGaranteId.Value.ToString("D"),
                    ctaGarId = cuentaGaranteId.ToString("D"),
                    valor = crearBloqueoGaranteCentavos,
                },
                tx);
        }

        tx.Commit();
        return new EscenarioD56(
            oficial,
            supervisor,
            creditoId,
            cuentaAhorroId,
            cuentaInstitucionalId,
            segmentoId,
            cajaId,
            bloqueoGaranteId,
            crearBloqueoGaranteCentavos > 0 ? cuentaGaranteId : null);
    }

    private void AprobarSolicitudDobleFirma(Guid solicitudAprobacionId, UsuarioPrueba supervisor)
    {
        using var cn = AbrirConexion();
        SesionDePrueba = supervisor.SesionId;
        try
        {
            cn.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET aprobador_id = @supervisor,
                    estado = 'APROBADA',
                    fecha_resolucion = '2026-11-26T16:05:00.000Z'
                WHERE solicitud_aprobacion_id = @id;
                """,
                new { id = solicitudAprobacionId.ToString("D"), supervisor = supervisor.Id.ToString("D") });
        }
        finally
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        }
    }

    private void ActualizarParametroVigente(string codigo, long nuevoValor)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            UPDATE reg_parametro_normativo
            SET vigente_hasta = '2026-11-25'
            WHERE codigo = @codigo
              AND vigente_hasta IS NULL;

            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
            SELECT @newId, articulo_id, codigo, @valor, unidad, '2026-11-26', '2026-11-26T00:00:00.000Z'
            FROM reg_parametro_normativo
            WHERE codigo = @codigo
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """,
            new { codigo, valor = nuevoValor, newId = Guid.CreateVersion7().ToString("D") },
            tx);
        tx.Commit();
    }

    private static TablaAmortizacion CrearTabla(Guid creditoId, long montoCentavos, long tasaNominal) =>
        FabricaMetodoAmortizacion.Crear(MetodoAmortizacion.Frances).Valor.GenerarTabla(
            creditoId, Dinero.DeCentavos(montoCentavos), 12, Tasa.DeMillonesimas(tasaNominal), 360, FechaOperativaSemilla).Valor;

    private void ReemplazarTasaMaximaSegmento(Guid segmentoId, long nuevaTasaMillonesimas)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            UPDATE cre_tasa_maxima
            SET vigente_hasta = '2026-11-25'
            WHERE segmento_id = @segId
              AND vigente_hasta IS NULL;

            INSERT INTO cre_tasa_maxima (tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, registrado_en)
            SELECT @newId, @segId, norma_id, @tasa, '2026-11-26', '2026-11-26T00:00:00.000Z'
            FROM cre_tasa_maxima
            WHERE segmento_id = @segId
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """,
            new { segId = segmentoId.ToString("D"), tasa = nuevaTasaMillonesimas, newId = Guid.CreateVersion7().ToString("D") },
            tx);
        tx.Commit();
    }

    private Guid AbrirTurnoParaUsuario(Guid cajeroId, Guid cajaId, long saldoInicialCentavos)
    {
        var turnoId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
            VALUES (@turnoId, @cajaId, @cajeroId, '2026-11-26', @saldo, @saldo, 'ABIERTO');
            """,
            new { turnoId = turnoId.ToString("D"), cajaId = cajaId.ToString("D"), cajeroId = cajeroId.ToString("D"), saldo = saldoInicialCentavos });
        return turnoId;
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string identificacion,
        Guid rolId,
        string nombreRol)
    {
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre, nombreRol);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba',
                '1990-01-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D5.6', 'EXITO', @huella);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                nombre,
                usuarioId = usuario.Id.ToString("D"),
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                ahora = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [usuario.Rol]);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.False(respuesta.Exito);
        Assert.NotNull(respuesta.Error);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre, string Rol);

    private sealed record EscenarioD56(
        UsuarioPrueba OficialCredito,
        UsuarioPrueba Supervisor,
        Guid CreditoId,
        Guid CuentaAhorroId,
        Guid CuentaInstitucionalId,
        Guid SegmentoId,
        Guid CajaId,
        Guid? BloqueoGaranteId,
        Guid? CuentaGaranteId);
}
