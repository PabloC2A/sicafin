using System.Globalization;
using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aportaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Fondos;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Recaudacion;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.Aportaciones;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Fondos;
using SICAFIN.Infraestructura.Datos.Repositorios.Recaudacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Aportaciones;

/// <summary>
/// Pruebas de integraciÃ³n avanzadas (SQLite3MC real + Contabilizar multi-componente + vistas de
/// conciliaciÃ³n + rollback atÃ³mico + idempotencia + concurrencia BEGIN IMMEDIATE) para
/// Aportaciones Patrimoniales, Fondos Institucionales y RecaudaciÃ³n Compuesta.
/// </summary>
[Trait("Categoria", "Integracion")]
public sealed class AportacionesFondosYRecaudacionIntegracionPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset InstanteFijo = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

    // Cuentas CUC reales sembradas en semilla.sql para demostrar contabilizaciÃ³n multi-componente
    private static readonly Guid CuentaPatrimonio330105 = Guid.Parse("7b95d1a0-50b0-527c-8860-a9a1f2df85d7");
    private static readonly Guid CuentaPasivoFondo250105 = Guid.Parse("78dc2aeb-e9f4-5b62-bbbc-ae209eea5c64");

    [Fact]
    public async Task RecaudacionCompuesta_ContabilizaCadaComponenteEnSuCuentaCucYCuadraTodosLosAuxiliares()
    {
        var ct = TestContext.Current.CancellationToken;
        var ctx = ConstruirContexto(conCuentaAhorro: true, conMatrizMultiComponente: true);

        // 1. Producto ($20 nominal, $24 mensual) + cuenta de aportaciones + fondo mortuorio ($1)
        var prodRes = await ctx.Aportaciones.DefinirProducto(
            new DefinirProductoAportacionComando(
                Guid.CreateVersion7(), "APORTE_CAPITAL", "Certificados de AportaciÃ³n",
                ValorNominalCentavos: 2_000, AportePeriodicoCentavos: 2_400, Periodicidad: "MENSUAL"),
            ct);
        Assert.True(prodRes.EsExito, prodRes.EsFallo ? prodRes.Error.Mensaje : string.Empty);

        var ctaApoRes = await ctx.Aportaciones.AbrirCuenta(
            new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), ctx.SocioId, prodRes.Valor.ProductoAportacionId),
            ct);
        Assert.True(ctaApoRes.EsExito, ctaApoRes.EsFallo ? ctaApoRes.Error.Mensaje : string.Empty);

        var fondoRes = await ctx.Fondos.CrearFondo(
            new CrearFondoInstitucionalComando(
                Guid.CreateVersion7(), "FONDO_MORTUORIO", "Fondo Mortuorio Institucional",
                "CONTRIBUCION_SOCIO", ContribucionPeriodicaCentavos: 100, Periodicidad: "MENSUAL", Devolutivo: false),
            ct);
        Assert.True(fondoRes.EsExito, fondoRes.EsFallo ? fondoRes.Error.Mensaje : string.Empty);
        var fondoId = fondoRes.Valor.FondoId;

        // 2. PolÃ­tica de cuota compuesta de $50: $24 aportaciones + $1 fondo + remanente ($25) a ahorro
        var polRes = await ctx.Recaudacion.DefinirPolitica(
            new DefinirPoliticaCuotaCompuestaComando(
                Guid.CreateVersion7(), "CUOTA_MENSUAL_2026", MontoReferencialCentavos: 5_000, Periodicidad: "MENSUAL",
                [
                    new ReglaCuotaCompuestaEntrada(1, "APORTACION_PATRIMONIAL", "VALOR_FIJO", ValorFijoCentavos: 2_400),
                    new ReglaCuotaCompuestaEntrada(2, "FONDO_INSTITUCIONAL", "VALOR_FIJO", ValorFijoCentavos: 100, DestinoId: fondoId),
                    new ReglaCuotaCompuestaEntrada(3, "AHORRO", "REMANENTE"),
                ]),
            ct);
        Assert.True(polRes.EsExito, polRes.EsFallo ? polRes.Error.Mensaje : string.Empty);

        // 3. Ejecutar UNA sola recaudaciÃ³n compuesta de $50 y verificar asiento multi-componente real
        var recRes = await ctx.Recaudacion.RegistrarRecaudacion(
            new RegistrarRecaudacionCompuestaComando(
                Guid.CreateVersion7(), polRes.Valor.PoliticaCuotaId, ctx.SocioId, ctx.TipoRecaudacionId, MontoCentavos: 5_000),
            ct);
        Assert.True(recRes.EsExito, recRes.EsFallo ? recRes.Error.Mensaje : string.Empty);
        Assert.Equal(1, recRes.Valor.CertificadosEmitidos);
        Assert.Equal(3, recRes.Valor.Aplicaciones.Count);

        using var cn = AbrirConexion();
        var haberPatrimonio = cn.ExecuteScalar<long>(
            "SELECT COALESCE(SUM(haber), 0) FROM con_asiento_detalle WHERE asiento_id = @aid AND cuenta_contable_id = @cid;",
            new { aid = recRes.Valor.AsientoId.ToString("D"), cid = CuentaPatrimonio330105.ToString("D") });
        var haberFondo = cn.ExecuteScalar<long>(
            "SELECT COALESCE(SUM(haber), 0) FROM con_asiento_detalle WHERE asiento_id = @aid AND cuenta_contable_id = @cid;",
            new { aid = recRes.Valor.AsientoId.ToString("D"), cid = CuentaPasivoFondo250105.ToString("D") });
        var haberAhorro = cn.ExecuteScalar<long>(
            "SELECT COALESCE(SUM(haber), 0) FROM con_asiento_detalle WHERE asiento_id = @aid AND cuenta_contable_id = @cid;",
            new { aid = recRes.Valor.AsientoId.ToString("D"), cid = SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D") });
        var totalDebe = cn.ExecuteScalar<long>(
            "SELECT COALESCE(SUM(debe), 0) FROM con_asiento_detalle WHERE asiento_id = @aid;",
            new { aid = recRes.Valor.AsientoId.ToString("D") });

        Assert.Equal(2_400L, haberPatrimonio);
        Assert.Equal(100L, haberFondo);
        Assert.Equal(2_500L, haberAhorro);
        Assert.Equal(5_000L, totalDebe);

        // 4. Consultas de listado activas
        var productos = await ctx.Aportaciones.ListarProductosActivos(ct);
        var fondos = await ctx.Fondos.ListarFondosActivos(ct);
        var politicas = await ctx.Recaudacion.ListarPoliticasActivas(ct);
        Assert.True(productos.EsExito);
        Assert.Single(productos.Valor);
        Assert.True(fondos.EsExito);
        Assert.Single(fondos.Valor);
        Assert.True(politicas.EsExito);
        Assert.Single(politicas.Valor);

        // 5. Vistas de conciliaciÃ³n en CERO descuadres
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_apo_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_fon_conciliacion_saldos;"));
    }

    [Fact]
    public async Task RecaudacionCompuesta_SiFallaUnDestino_RevierteTodoAtomicamenteSinRastrosParciales()
    {
        var ct = TestContext.Current.CancellationToken;
        // Socio SIN cuenta de ahorro: las piernas 1 (aportaciÃ³n) y 2 (fondo) sÃ­ existen, pero la pierna 3 (ahorro) fallarÃ¡
        var ctx = ConstruirContexto(conCuentaAhorro: false, conMatrizMultiComponente: true);

        var prodRes = await ctx.Aportaciones.DefinirProducto(
            new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO_ROLLBACK", "Aporte Rollback", 2_000), ct);
        Assert.True(prodRes.EsExito);
        Assert.True((await ctx.Aportaciones.AbrirCuenta(
            new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), ctx.SocioId, prodRes.Valor.ProductoAportacionId), ct)).EsExito);

        var fondoRes = await ctx.Fondos.CrearFondo(
            new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON_ROLLBACK", "Fondo Rollback", "CONTRIBUCION_SOCIO", 100, "MENSUAL"), ct);
        Assert.True(fondoRes.EsExito);

        var polRes = await ctx.Recaudacion.DefinirPolitica(
            new DefinirPoliticaCuotaCompuestaComando(
                Guid.CreateVersion7(), "CUOTA_ROLLBACK", 5_000, "MENSUAL",
                [
                    new ReglaCuotaCompuestaEntrada(1, "APORTACION_PATRIMONIAL", "VALOR_FIJO", ValorFijoCentavos: 2_400),
                    new ReglaCuotaCompuestaEntrada(2, "FONDO_INSTITUCIONAL", "VALOR_FIJO", ValorFijoCentavos: 100, DestinoId: fondoRes.Valor.FondoId),
                    new ReglaCuotaCompuestaEntrada(3, "AHORRO", "REMANENTE"),
                ]),
            ct);
        Assert.True(polRes.EsExito);

        var fallo = await ctx.Recaudacion.RegistrarRecaudacion(
            new RegistrarRecaudacionCompuestaComando(
                Guid.CreateVersion7(), polRes.Valor.PoliticaCuotaId, ctx.SocioId, ctx.TipoRecaudacionId, 5_000),
            ct);

        Assert.True(fallo.EsFallo);
        Assert.Equal("E-AHO-CUENTA-NO-ENCONTRADA", fallo.Error.Codigo);

        // Verificar ROLLBACK TOTAL en las 6 tablas afectadas: cero asientos, cero transacciones, cero certificados, cero saldos alterados
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_detalle;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM apo_movimiento_aportacion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM apo_certificado_aportacion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM fon_movimiento_fondo;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM rec_recaudacion_aplicacion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_disponible FROM fon_fondo_institucional WHERE fondo_id = @id;", new { id = fondoRes.Valor.FondoId.ToString("D") }));
    }

    [Fact]
    public async Task AportacionesCincoMesesConRemanente_EmiteSeisCertificadosExactosYLiquidaSinDescuadres()
    {
        var ct = TestContext.Current.CancellationToken;
        var ctx = ConstruirContexto(conCuentaAhorro: true, conMatrizMultiComponente: false);

        var prodRes = await ctx.Aportaciones.DefinirProducto(
            new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO_5M", "Aporte $20/$24", 2_000, 2_400, "MENSUAL"), ct);
        Assert.True(prodRes.EsExito);
        Assert.True((await ctx.Aportaciones.AbrirCuenta(
            new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), ctx.SocioId, prodRes.Valor.ProductoAportacionId), ct)).EsExito);

        // 5 meses Ã— $24 con nominal $20 â†’ emite [1, 1, 1, 1, 2] = 6 certificados y $0 remanente
        int[] esperadosPorMes = [1, 1, 1, 1, 2];
        long[] remanentesEsperados = [400, 800, 1_200, 1_600, 0];

        for (var mes = 0; mes < 5; mes++)
        {
            var res = await ctx.Aportaciones.RegistrarAportacion(
                new RegistrarAportacionPatrimonialComando(Guid.CreateVersion7(), ctx.SocioId, ctx.TipoSimpleId, 2_400), ct);
            Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
            Assert.Equal(esperadosPorMes[mes], res.Valor.CertificadosEmitidosEnOperacion);
            Assert.Equal(remanentesEsperados[mes], res.Valor.Cuenta.RemanentePendienteCentavos);
        }

        var cuentaAntesLiq = await ctx.Aportaciones.ObtenerCuentaPorSocio(ctx.SocioId, ct);
        Assert.True(cuentaAntesLiq.EsExito);
        Assert.Equal(12_000L, cuentaAntesLiq.Valor!.CapitalAportadoCentavos);
        Assert.Equal(6, cuentaAntesLiq.Valor.CertificadosEmitidos);
        Assert.Equal(0L, cuentaAntesLiq.Valor.RemanentePendienteCentavos);

        // LiquidaciÃ³n total por salida
        var liq = await ctx.Aportaciones.LiquidarCuenta(
            new LiquidarCuentaAportacionesComando(Guid.CreateVersion7(), ctx.SocioId, ctx.TipoSimpleId), ct);
        Assert.True(liq.EsExito, liq.EsFallo ? liq.Error.Mensaje : string.Empty);
        Assert.Equal(12_000L, liq.Valor.CapitalLiquidadoCentavos);
        Assert.Equal("LIQUIDADA", liq.Valor.Cuenta.Estado);

        // Reintentar liquidar o aportar sobre cuenta liquidada debe rechazarse
        var aportePostLiq = await ctx.Aportaciones.RegistrarAportacion(
            new RegistrarAportacionPatrimonialComando(Guid.CreateVersion7(), ctx.SocioId, ctx.TipoSimpleId, 2_000), ct);
        Assert.True(aportePostLiq.EsFallo);
        Assert.Equal("E-APO-CUENTA-LIQUIDADA", aportePostLiq.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM apo_certificado_aportacion WHERE socio_titular_id = @id AND estado = 'VIGENTE';", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(6L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM apo_certificado_aportacion WHERE socio_titular_id = @id AND estado = 'LIQUIDADO';", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_apo_conciliacion_saldos;"));
    }

    [Fact]
    public async Task Idempotencia_ReenvioMismoComandoId_NoDuplicaAsientosCertificadosNiMovimientos()
    {
        var ct = TestContext.Current.CancellationToken;
        var ctx = ConstruirContexto(conCuentaAhorro: true, conMatrizMultiComponente: false);

        var prodRes = await ctx.Aportaciones.DefinirProducto(
            new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO_IDEMP", "Aporte Idemp", 2_000), ct);
        Assert.True(prodRes.EsExito);
        Assert.True((await ctx.Aportaciones.AbrirCuenta(
            new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), ctx.SocioId, prodRes.Valor.ProductoAportacionId), ct)).EsExito);

        var comandoId = Guid.CreateVersion7();
        var cmd = new RegistrarAportacionPatrimonialComando(comandoId, ctx.SocioId, ctx.TipoSimpleId, 4_000);

        var r1 = await ctx.Aportaciones.RegistrarAportacion(cmd, ct);
        var r2 = await ctx.Aportaciones.RegistrarAportacion(cmd, ct);

        Assert.True(r1.EsExito);
        Assert.True(r2.EsExito);
        Assert.Equal(r1.Valor.TransaccionId, r2.Valor.TransaccionId);
        Assert.Equal(r1.Valor.AsientoId, r2.Valor.AsientoId);
        Assert.Equal(2, r1.Valor.CertificadosEmitidosEnOperacion);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM apo_certificado_aportacion;"));
        Assert.Equal(4_000L, cn.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_apo_conciliacion_saldos;"));

        // Reintentar el MISMO ComandoId con DISTINTO importe ($60 en vez de $40) DEBE rechazarse por conflicto
        var rConflicto = await ctx.Aportaciones.RegistrarAportacion(
            new RegistrarAportacionPatrimonialComando(comandoId, ctx.SocioId, ctx.TipoSimpleId, 6_000), ct);
        Assert.True(rConflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", rConflicto.Error.Codigo);
    }

    [Fact]
    public async Task RecaudacionCompuesta_PoliticaConVigenciaFutura2030_RechazaEnFechaOperativa2026()
    {
        var ct = TestContext.Current.CancellationToken;
        var ctx = ConstruirContexto(conCuentaAhorro: true, conMatrizMultiComponente: true);
        var polFuturaId = Guid.CreateVersion7();

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO rec_politica_cuota (politica_cuota_id, codigo, numero_version, monto_referencial, periodicidad, activa, vigente_desde)
                VALUES (@pid, 'CUOTA_FUTURA_2030', 1, 5000, 'MENSUAL', 1, '2030-01-01');
                INSERT INTO rec_politica_cuota_regla (regla_id, politica_cuota_id, orden, tipo_destino, modo)
                VALUES (@rid, @pid, 1, 'AHORRO', 'REMANENTE');
                """,
                new { pid = polFuturaId.ToString("D"), rid = Guid.CreateVersion7().ToString("D") });
        }

        var res = await ctx.Recaudacion.RegistrarRecaudacion(
            new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), polFuturaId, ctx.SocioId, ctx.TipoRecaudacionId, 5_000),
            ct);
        Assert.True(res.EsFallo);
        Assert.Equal("E-REC-POLITICA-NO-VIGENTE", res.Error.Codigo);
    }

    [Fact]
    public async Task FondosInstitucionales_ValidaModalidadSobregiroYDoblePagoInsensibleAMayusculas()
    {
        var ct = TestContext.Current.CancellationToken;
        var ctx = ConstruirContexto(conCuentaAhorro: true, conMatrizMultiComponente: false);

        // Fondo exclusivamente por provisiÃ³n institucional
        var fondoProv = await ctx.Fondos.CrearFondo(
            new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON_PROV", "Fondo ProvisiÃ³n", "PROVISION_INSTITUCIONAL"), ct);
        Assert.True(fondoProv.EsExito);

        // Intentar contribuciÃ³n de socio sobre fondo de provisiÃ³n institucional debe fallar
        var contribInvalida = await ctx.Fondos.RegistrarIngreso(
            new RegistrarIngresoFondoComando(Guid.CreateVersion7(), fondoProv.Valor.FondoId, ctx.TipoSimpleId, 500, SocioId: ctx.SocioId, EsProvisionInstitucional: false), ct);
        Assert.True(contribInvalida.EsFallo);
        Assert.Equal("E-FON-MODALIDAD", contribInvalida.Error.Codigo);

        // ProvisiÃ³n institucional vÃ¡lida de $10
        var provOk = await ctx.Fondos.RegistrarIngreso(
            new RegistrarIngresoFondoComando(Guid.CreateVersion7(), fondoProv.Valor.FondoId, ctx.TipoSimpleId, 1_000, SocioId: null, EsProvisionInstitucional: true), ct);
        Assert.True(provOk.EsExito);
        Assert.Equal(1_000L, provOk.Valor.SaldoResultanteCentavos);

        // Intentar pagar beneficio mayor al saldo ($15 > $10) debe fallar sin alterar saldo
        var sobregiro = await ctx.Fondos.PagarBeneficio(
            new PagarBeneficioFondoComando(Guid.CreateVersion7(), fondoProv.Valor.FondoId, ctx.SocioId, ctx.TipoSimpleId, "EVT-SOBREGIRO-1", 1_500), ct);
        Assert.True(sobregiro.EsFallo);
        Assert.Equal("E-FON-SALDO-INSUFICIENTE", sobregiro.Error.Codigo);

        // Pagar beneficio vÃ¡lido de $4
        var pago1 = await ctx.Fondos.PagarBeneficio(
            new PagarBeneficioFondoComando(Guid.CreateVersion7(), fondoProv.Valor.FondoId, ctx.SocioId, ctx.TipoSimpleId, "DEFUNCION-2026-009", 400), ct);
        Assert.True(pago1.EsExito);
        Assert.Equal(600L, pago1.Valor.SaldoResultanteCentavos);

        // Intentar doble pago del mismo evento con distinta capitalizaciÃ³n y espacios debe bloquearse
        var pagoDup = await ctx.Fondos.PagarBeneficio(
            new PagarBeneficioFondoComando(Guid.CreateVersion7(), fondoProv.Valor.FondoId, ctx.SocioId, ctx.TipoSimpleId, "  defuncion-2026-009  ", 400), ct);
        Assert.True(pagoDup.EsFallo);
        Assert.Equal("E-FON-EVENTO-DUPLICADO", pagoDup.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(600L, cn.ExecuteScalar<long>("SELECT saldo_disponible FROM fon_fondo_institucional WHERE fondo_id = @id;", new { id = fondoProv.Valor.FondoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_fon_conciliacion_saldos;"));
    }

    [Fact]
    public async Task ConcurrenciaAportaciones_OchoEscritoresSimultaneos_MantienenCorrelativosUnicosYConciliacionEnCero()
    {
        var ct = TestContext.Current.CancellationToken;
        var ctx = ConstruirContexto(conCuentaAhorro: true, conMatrizMultiComponente: false);

        var prodRes = await ctx.Aportaciones.DefinirProducto(
            new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO_CONC", "Aporte Concurrente", 2_000), ct);
        Assert.True(prodRes.EsExito);
        Assert.True((await ctx.Aportaciones.AbrirCuenta(
            new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), ctx.SocioId, prodRes.Valor.ProductoAportacionId), ct)).EsExito);

        // 8 aportaciones concurrentes de $24 cada una = $192 (9 certificados de $20 + $12 remanente)
        const int hilos = 8;
        var tareas = Enumerable.Range(0, hilos).Select(_ => Task.Run(async () =>
        {
            var res = await ctx.Aportaciones.RegistrarAportacion(
                new RegistrarAportacionPatrimonialComando(Guid.CreateVersion7(), ctx.SocioId, ctx.TipoSimpleId, 2_400), ct);
            return res;
        }, ct)).ToArray();

        var resultados = await Task.WhenAll(tareas);
        Assert.All(resultados, static r => Assert.True(r.EsExito, r.EsFallo ? r.Error.Mensaje : string.Empty));

        using var cn = AbrirConexion();
        Assert.Equal(hilos * 2_400L, cn.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(9L, cn.ExecuteScalar<long>("SELECT certificados_emitidos FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(1_200L, cn.ExecuteScalar<long>("SELECT remanente_pendiente FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(9L, cn.ExecuteScalar<long>("SELECT COUNT(DISTINCT numero_certificado) FROM apo_certificado_aportacion WHERE socio_titular_id = @id;", new { id = ctx.SocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_apo_conciliacion_saldos;"));
    }

    private ContextoPrueba ConstruirContexto(bool conCuentaAhorro, bool conMatrizMultiComponente)
    {
        var sesion = new SesionPrueba();
        SesionDePrueba = SemillaContablePrueba.SesionSistemaId;
        using var cn = AbrirConexion();
        SemillaContablePrueba.AsegurarTodoBase(cn);

        var usuarioSistemaId = Guid.Parse(cn.ExecuteScalar<string>(
            "SELECT usuario_id FROM aud_sesion_usuario WHERE sesion_usuario_id = @sid;",
            new { sid = SemillaContablePrueba.SesionSistemaId.ToString("D") })!);
        var fechaAbierta = cn.ExecuteScalar<string>(
            "SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado = 'ABIERTA' ORDER BY fecha_negocio DESC LIMIT 1;")!;
        var fechaOp = DateOnly.Parse(fechaAbierta, CultureInfo.InvariantCulture);

        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var productoAhoId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var versionAhoId = Guid.CreateVersion7();
        var cuentaAhoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var tipoRecaudacionId = SemillaContablePrueba.TipoTransferenciaAhorro;

        cn.Execute(
            """
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@pid, 'N', 'C', '1710034065', 'Ana', 'Piloto', '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU',
                'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 120000, 0, @regEn);
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @pid, 'SOC-APO-001', @fecha, 'ACTIVO', 1);
            INSERT OR IGNORE INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejId, @anio, 'ABIERTO');
            INSERT OR IGNORE INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@perId, (SELECT ejercicio_id FROM con_ejercicio WHERE anio = @anio), @mes, 'ABIERTO');
            """,
            new
            {
                pid = personaId.ToString("D"),
                socioId = socioId.ToString("D"),
                ejId = ejercicioId.ToString("D"),
                perId = periodoId.ToString("D"),
                fecha = fechaAbierta,
                regEn = $"{fechaAbierta}T00:00:00.000Z",
                anio = fechaOp.Year,
                mes = fechaOp.Month,
            });

        if (conCuentaAhorro)
        {
            cn.Execute(
                """
                INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, vigente_desde)
                VALUES (@prodId, 'AHORRO', 'AHO-VISTA-REC', 'Ahorro Vista', 'EN_EVALUACION', '2026-01-01');
                INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha)
                VALUES (@evalId, @prodId, 'Bajo', 'BAJO', 'Control', '2026-01-01');
                UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;
                INSERT INTO aho_version_producto (version_producto_id, producto_id, numero_version, codigo, activo, retirable, saldo_minimo)
                VALUES (@verId, @prodId, 1, 'VISTA', 1, 1, 0);
                INSERT INTO aho_cuenta_ahorro (cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura, saldo_contable, saldo_bloqueado, interes_acumulado, estado)
                VALUES (@ctaId, @socioId, 'AHO-999001', 'V', 'DA', @fecha, 0, 0, 0, 'ACTIVA');
                INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id)
                VALUES (@ctaId, @verId);
                """,
                new
                {
                    socioId = socioId.ToString("D"),
                    prodId = productoAhoId.ToString("D"),
                    evalId = evalId.ToString("D"),
                    verId = versionAhoId.ToString("D"),
                    ctaId = cuentaAhoId.ToString("D"),
                    fecha = fechaAbierta,
                });
        }

        if (conMatrizMultiComponente)
        {
            // Configurar reglas especÃ­ficas por componente sobre el tipo de recaudaciÃ³n compuesta
            SemillaContablePrueba.AsegurarReglaMatrizContable(
                cn, tipoRecaudacionId, SemillaContablePrueba.CuentaEfectivo110105, CuentaPatrimonio330105,
                componente: "APORTACION_PATRIMONIAL");
            SemillaContablePrueba.AsegurarReglaMatrizContable(
                cn, tipoRecaudacionId, SemillaContablePrueba.CuentaEfectivo110105, CuentaPasivoFondo250105,
                componente: "FONDO_INSTITUCIONAL");
            SemillaContablePrueba.AsegurarReglaMatrizContable(
                cn, tipoRecaudacionId, SemillaContablePrueba.CuentaEfectivo110105, SemillaContablePrueba.CuentaDepositosAhorro210135,
                componente: "AHORRO");
        }

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, '3a261ac5-b646-55ae-b064-d7fed20997c5', '2026-01-01', NULL, @usuarioId);
            """,
            new { usuarioId = usuarioSistemaId.ToString("D") });

        sesion.Configurar(usuarioSistemaId, SemillaContablePrueba.SesionSistemaId);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => sesion.SesionId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var reloj = new FakeTimeProvider(InstanteFijo);
        var traductor = new TraductorErrores();
        var unidad = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var sesionesRepo = new SesionUsuarioRepositorio(new ConsultaSql(fabrica));
        var contabilizar = new Contabilizar(
            unidad, sesion, traductor, reloj, new AsientoContableRepositorio(), new TransaccionRepositorio());

        var repoSocios = new SocioRepositorio();
        var repoAhorros = new CuentaAhorroRepositorio();
        var repoApo = new CuentaAportacionRepositorio();
        var repoFon = new FondoInstitucionalRepositorio();
        var repoRec = new RecaudacionCompuestaRepositorio();

        return new ContextoPrueba(
            socioId,
            tipoRecaudacionId,
            SemillaContablePrueba.TipoTransferenciaAhorro,
            new ServicioAportacionesPatrimoniales(unidad, repoApo, repoSocios, contabilizar, traductor, sesion, sesionesRepo),
            new ServicioFondosInstitucionales(unidad, repoFon, repoSocios, contabilizar, traductor, sesion, sesionesRepo),
            new ServicioRecaudacionCompuesta(unidad, repoRec, repoSocios, repoAhorros, repoApo, repoFon, contabilizar, traductor, sesion, sesionesRepo),
            sesion);
    }

    [Fact]
    public async Task ServiciosAportacionesFondosRecaudacion_ExigenPermisoEfectivoBloqueanAuditorYRespetanMontoLimite()
    {
        var ct = TestContext.Current.CancellationToken;
        var ctx = ConstruirContexto(conCuentaAhorro: false, conMatrizMultiComponente: false);
        var prod = await ctx.Aportaciones.DefinirProducto(
            new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO-RBAC", "AportaciÃ³n RBAC", 2_000),
            ct);
        Assert.True(prod.EsExito);
        Assert.True((await ctx.Aportaciones.AbrirCuenta(new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), ctx.SocioId, prod.Valor.ProductoAportacionId), ct)).EsExito);

        // Usuario sin permisos
        var usuarioSinPermiso = Guid.CreateVersion7();
        var sesionSinPermiso = Guid.CreateVersion7();
        var rolCustom = Guid.CreateVersion7();
        var usuarioTope = Guid.CreateVersion7();
        var sesionTope = Guid.CreateVersion7();
        var persona1 = Guid.CreateVersion7();
        var persona2 = Guid.CreateVersion7();
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
                VALUES
                    (@p1, 'N', 'C', '1710034066', 'Sin', 'Permiso', '1991-01-01', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-01-01T00:00:00.000Z'),
                    (@p2, 'N', 'C', '1710034067', 'Custom', 'Tope', '1992-01-01', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-01-01T00:00:00.000Z');
                INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, fecha_alta, segundo_factor_activo)
                VALUES
                    (@u1, @p1, 'sin.permiso', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdDE$aGFzaDE', 'ACTIVO', '2026-01-01', 0),
                    (@u2, @p2, 'custom.tope', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdDI$aGFzaDI', 'ACTIVO', '2026-01-01', 0);
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES
                    (@s1, @u1, '2026-11-26T12:00:00.000Z', '127.0.0.1', 'Pruebas', 'EXITO', @h1),
                    (@s2, @u2, '2026-11-26T12:00:00.000Z', '127.0.0.1', 'Pruebas', 'EXITO', @h2);
                INSERT INTO aud_rol (rol_id, nombre) VALUES (@rolCustom, 'AUXILIAR_CAJA_PILOTO');
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolCustom, 'd15.gestionar_aportaciones', 5000);
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@u2, @rolCustom, '2026-01-01', NULL, @sistema);
                """,
                new
                {
                    p1 = persona1.ToString("D"),
                    p2 = persona2.ToString("D"),
                    u1 = usuarioSinPermiso.ToString("D"),
                    u2 = usuarioTope.ToString("D"),
                    s1 = sesionSinPermiso.ToString("D"),
                    s2 = sesionTope.ToString("D"),
                    h1 = new string('1', 64),
                    h2 = new string('2', 64),
                    rolCustom = rolCustom.ToString("D"),
                    sistema = ctx.Sesion.UsuarioId!.Value.ToString("D"),
                });
        }

        ctx.Sesion.Configurar(usuarioSinPermiso, sesionSinPermiso);
        var denegadoApo = await ctx.Aportaciones.RegistrarAportacion(
            new RegistrarAportacionPatrimonialComando(Guid.CreateVersion7(), ctx.SocioId, ctx.TipoSimpleId, 2_000), ct);
        Assert.True(denegadoApo.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", denegadoApo.Error.Codigo);

        var denegadoFon = await ctx.Fondos.CrearFondo(
            new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON-X", "Fondo X", "CONTRIBUCION_SOCIO"), ct);
        Assert.True(denegadoFon.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", denegadoFon.Error.Codigo);

        var denegadoRec = await ctx.Recaudacion.DefinirPolitica(
            new DefinirPoliticaCuotaCompuestaComando(Guid.CreateVersion7(), "POL-X", 2_000, "MENSUAL", [new(1, "AHORRO", "REMANENTE")]), ct);
        Assert.True(denegadoRec.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", denegadoRec.Error.Codigo);

        // Rol personalizado con monto_limite = $50.00: $50.01 falla con E-SEG-MONTO-LIMITE, $50.00 pasa
        ctx.Sesion.Configurar(usuarioTope, sesionTope);
        var excedeTope = await ctx.Aportaciones.RegistrarAportacion(
            new RegistrarAportacionPatrimonialComando(Guid.CreateVersion7(), ctx.SocioId, ctx.TipoSimpleId, 5_001), ct);
        Assert.True(excedeTope.EsFallo);
        Assert.Equal("E-SEG-MONTO-LIMITE", excedeTope.Error.Codigo);

        var dentroTope = await ctx.Aportaciones.RegistrarAportacion(
            new RegistrarAportacionPatrimonialComando(Guid.CreateVersion7(), ctx.SocioId, ctx.TipoSimpleId, 5_000), ct);
        Assert.True(dentroTope.EsExito, dentroTope.EsFallo ? dentroTope.Error.Mensaje : null);
    }

    private sealed record ContextoPrueba(
        Guid SocioId,
        Guid TipoRecaudacionId,
        Guid TipoSimpleId,
        ServicioAportacionesPatrimoniales Aportaciones,
        ServicioFondosInstitucionales Fondos,
        ServicioRecaudacionCompuesta Recaudacion,
        SesionPrueba Sesion);

    private sealed class SesionPrueba : ISesion
    {
        private readonly AsyncLocal<bool> _esSistema = new();
        private Guid _usuarioId;
        private Guid _sesionId;

        public void Configurar(Guid usuarioId, Guid sesionId)
        {
            _usuarioId = usuarioId;
            _sesionId = sesionId;
        }

        public Guid? UsuarioId => _esSistema.Value ? Guid.Parse("4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1") : _usuarioId;
        public Guid? SesionId => _esSistema.Value ? SemillaContablePrueba.SesionSistemaId : _sesionId;
        public string? NombreUsuario => "operador.test";
        public IReadOnlyList<string> Roles { get; } = ["CAJERO", "CONTADOR"];
        public bool Autenticada => _sesionId != Guid.Empty;
        public bool EsSistema => _esSistema.Value;

        public IDisposable AmbitoSistema()
        {
            var anterior = _esSistema.Value;
            _esSistema.Value = true;
            return new Restaurador(() => _esSistema.Value = anterior);
        }

        private sealed class Restaurador(Action restaurar) : IDisposable
        {
            public void Dispose() => restaurar();
        }
    }
}
