using System.Globalization;
using System.Numerics;
using Dapper;
using FsCheck;
using FsCheck.Fluent;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aportaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Fondos;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Recaudacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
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

namespace SICAFIN.Pruebas.Financiera;

/// <summary>
/// Suite de correctitud financiera ejecutable:
/// oráculos matemáticos independientes (aritmética racional), pruebas metamórficas,
/// Reconciliation Failure Detection Testing sobre SQLite3MC real, ecuación contable
/// y fecha institucional de Ecuador (UTC-5).
/// </summary>
[Trait("Categoria", "CorrectitudFinanciera")]
public sealed class CorrectitudFinancieraYOraculosPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset InstanteFijo = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid CuentaPatrimonio330105 = Guid.Parse("7b95d1a0-50b0-527c-8860-a9a1f2df85d7");
    private static readonly Guid CuentaPasivoFondo250105 = Guid.Parse("78dc2aeb-e9f4-5b62-bbbc-ae209eea5c64");

    /// <summary>
    /// INV-03: Oráculo independiente en aritmética racional (sin compartir lógica con TablaAmortizacion)
    /// verifica conservación exacta de capital, saldo final cero y no-negatividad en 200 casos generados.
    /// </summary>
    [Fact]
    public void OraculoIndependiente_AmortizacionFrancesaYAlemana_ConservaCapitalYSaldoCero()
    {
        var generador =
            from capitalCentavos in Gen.Choose(10_000, 5_000_000) // $100 a $50,000
            from cuotas in Gen.Choose(2, 60)
            from tasaPuntosBase in Gen.Choose(500, 2400) // 5.00% a 24.00% anual
            from esAleman in ArbMap.Default.GeneratorFor<bool>()
            select (capitalCentavos, cuotas, tasaPuntosBase, esAleman);

        var propiedad = Prop.ForAll(
            generador.ToArbitrary(),
            datos =>
            {
                IMetodoAmortizacion metodo = datos.esAleman
                    ? new MetodoAmortizacionAleman()
                    : new MetodoAmortizacionFrances();
                var monto = Dinero.DeCentavos(datos.capitalCentavos);
                var tasa = Tasa.DePorcentaje(datos.tasaPuntosBase / 100m);
                var fecha = new DateOnly(2026, 3, 15);

                var res = metodo.GenerarTabla(Guid.CreateVersion7(), monto, datos.cuotas, tasa, 360, fecha);
                if (res.EsFallo)
                {
                    return false;
                }

                var tabla = res.Valor;
                var sumaCapital = tabla.Cuotas.Sum(static c => c.Capital.Centavos);
                var sumaInteres = tabla.Cuotas.Sum(static c => c.Interes.Centavos);
                var saldoFinal = tabla.Cuotas[^1].SaldoCapitalDespues.Centavos;

                // Oráculo independiente de interés de la primera cuota en aritmética racional pura (BigInteger):
                // I_1 = round_away_from_zero(P * (tasaPuntosBase / 10000) * 30 / 360)
                var num = new BigInteger(datos.capitalCentavos) * datos.tasaPuntosBase * 30;
                var den = new BigInteger(10_000) * 360;
                var interesPrimeraCuotaOraculo = (long)((num + den / 2) / den);
                var diffPrimeraCuota = Math.Abs(tabla.Cuotas[0].Interes.Centavos - interesPrimeraCuotaOraculo);

                return sumaCapital == datos.capitalCentavos
                    && saldoFinal == 0L
                    && tabla.TotalInteres.Centavos == sumaInteres
                    && tabla.TotalPagar.Centavos == datos.capitalCentavos + sumaInteres
                    && tabla.Cuotas.All(static c => c.Capital.Centavos >= 0 && c.Interes.Centavos >= 0)
                    && diffPrimeraCuota <= 1L;
            });

        propiedad.Check(Config.QuickThrowOnFailure.WithMaxTest(200));
    }

    /// <summary>
    /// INV-05 &amp; INV-06 (Reconciliation Failure Detection Testing):
    /// demuestra que CuadreAuxiliaresRepositorio devuelve 0 en estado íntegro y DETECTA obligatoriamente:
    /// (1) discrepancia de 1 centavo en aportaciones, (2) certificado vigente sobrante (resumen vs detalle),
    /// y (3) discrepancia de 1 centavo en fondos institucionales.
    /// </summary>
    [Fact]
    public async Task ReconciliationFailureDetection_DetectaDiscrepanciaUnCentavoYCertificadoSobrante()
    {
        var ct = TestContext.Current.CancellationToken;
        var (unidad, repoCuadre, socioId, apoSrv, fonSrv, tipoId) = PrepararServiciosBase();

        var prod = await apoSrv.DefinirProducto(
            new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO-RFD", "Aportación RFD", 2_000), ct);
        Assert.True(prod.EsExito);
        var cta = await apoSrv.AbrirCuenta(
            new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), socioId, prod.Valor.ProductoAportacionId), ct);
        Assert.True(cta.EsExito);
        var apo = await apoSrv.RegistrarAportacion(
            new RegistrarAportacionPatrimonialComando(Guid.CreateVersion7(), socioId, tipoId, 6_000), ct);
        Assert.True(apo.EsExito);
        Assert.Equal(3, apo.Valor.CertificadosEmitidosEnOperacion);

        var fondo = await fonSrv.CrearFondo(
            new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON-RFD", "Fondo RFD", "CONTRIBUCION_SOCIO"), ct);
        Assert.True(fondo.EsExito);
        var ing = await fonSrv.RegistrarIngreso(
            new RegistrarIngresoFondoComando(Guid.CreateVersion7(), fondo.Valor.FondoId, tipoId, 1_000, SocioId: socioId), ct);
        Assert.True(ing.EsExito);

        // Estado íntegro: 0 discrepancias
        await using (var tx = await unidad.Iniciar(ct))
        {
            Assert.Equal(0, await repoCuadre.ContarDiscrepanciasPatrimonialesYFondos(tx, ct));
            await tx.Deshacer(ct);
        }

        // Inyección controlada 1: desincronizar certificados_emitidos (resumen=1 vs 3 certificados VIGENTE)
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE apo_cuenta_aportacion SET certificados_emitidos = 1 WHERE cuenta_aportacion_id = @id;",
                new { id = cta.Valor.CuentaAportacionId.ToString("D") });
        }

        await using (var tx = await unidad.Iniciar(ct))
        {
            Assert.True(await repoCuadre.ContarDiscrepanciasPatrimonialesYFondos(tx, ct) >= 1);
            await tx.Deshacer(ct);
        }

        // Restaurar certificados y probar inyección 2: 1 centavo de diferencia en capital_aportado
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE apo_cuenta_aportacion SET certificados_emitidos = 3, capital_aportado = 5999 WHERE cuenta_aportacion_id = @id;",
                new { id = cta.Valor.CuentaAportacionId.ToString("D") });
        }

        await using (var tx = await unidad.Iniciar(ct))
        {
            Assert.True(await repoCuadre.ContarDiscrepanciasPatrimonialesYFondos(tx, ct) >= 1);
            await tx.Deshacer(ct);
        }

        // Restaurar aportación y probar inyección 3: 1 centavo de diferencia en saldo_disponible de fondo
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE apo_cuenta_aportacion SET capital_aportado = 6000 WHERE cuenta_aportacion_id = @apoId;
                UPDATE fon_fondo_institucional SET saldo_disponible = 999 WHERE fondo_id = @fonId;
                """,
                new
                {
                    apoId = cta.Valor.CuentaAportacionId.ToString("D"),
                    fonId = fondo.Valor.FondoId.ToString("D"),
                });
        }

        await using (var tx = await unidad.Iniciar(ct))
        {
            Assert.True(await repoCuadre.ContarDiscrepanciasPatrimonialesYFondos(tx, ct) >= 1);
            await tx.Deshacer(ct);
        }
    }

    /// <summary>
    /// INV-01, INV-02 &amp; INV-04: Verifica ecuación contable fundamental (Activo = Pasivo + Patrimonio + Resultado)
    /// y conservación exacta al centavo tras recaudación compuesta multi-destino con permutación de orden.
    /// </summary>
    [Fact]
    public async Task Metamorfica_PermutacionDestinosRecaudacionCompuesta_ConservaCentavosYEcuacionContable()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, _, socioId, apoSrv, fonSrv, tipoId, recSrv) = PrepararServiciosConRecaudacion();

        var prod = await apoSrv.DefinirProducto(
            new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO-META", "Aportación Meta", 2_000), ct);
        Assert.True(prod.EsExito);
        Assert.True((await apoSrv.AbrirCuenta(new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), socioId, prod.Valor.ProductoAportacionId), ct)).EsExito);

        var fondo = await fonSrv.CrearFondo(
            new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON-META", "Fondo Meta", "CONTRIBUCION_SOCIO"), ct);
        Assert.True(fondo.EsExito);

        // Política A: orden [FONDO 200, APORTACION 2400, AHORRO remanente]
        var polA = await recSrv.DefinirPolitica(
            new DefinirPoliticaCuotaCompuestaComando(
                Guid.CreateVersion7(), "CUOTA-A", 3_000, "MENSUAL",
                [
                    new(1, "FONDO_INSTITUCIONAL", "VALOR_FIJO", ValorFijoCentavos: 200, DestinoId: fondo.Valor.FondoId),
                    new(2, "APORTACION_PATRIMONIAL", "VALOR_FIJO", ValorFijoCentavos: 2_400),
                    new(3, "AHORRO", "REMANENTE"),
                ]),
            ct);
        Assert.True(polA.EsExito, polA.EsFallo ? polA.Error.Mensaje : null);

        // Política B: permutación de destinos fijos [APORTACION 2400, FONDO 200, AHORRO remanente]
        var polB = await recSrv.DefinirPolitica(
            new DefinirPoliticaCuotaCompuestaComando(
                Guid.CreateVersion7(), "CUOTA-B", 3_000, "MENSUAL",
                [
                    new(1, "APORTACION_PATRIMONIAL", "VALOR_FIJO", ValorFijoCentavos: 2_400),
                    new(2, "FONDO_INSTITUCIONAL", "VALOR_FIJO", ValorFijoCentavos: 200, DestinoId: fondo.Valor.FondoId),
                    new(3, "AHORRO", "REMANENTE"),
                ]),
            ct);
        Assert.True(polB.EsExito, polB.EsFallo ? polB.Error.Mensaje : null);

        var rA = await recSrv.RegistrarRecaudacion(
            new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), polA.Valor.PoliticaCuotaId, socioId, tipoId, 3_000), ct);
        var rB = await recSrv.RegistrarRecaudacion(
            new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), polB.Valor.PoliticaCuotaId, socioId, tipoId, 3_000), ct);
        Assert.True(rA.EsExito);
        Assert.True(rB.EsExito);

        // Propiedad metamórfica: mismo importe por destino bajo permutación y suma exacta = 3000
        Assert.Equal(3_000L, rA.Valor.Aplicaciones.Sum(static a => a.MontoCentavos));
        Assert.Equal(3_000L, rB.Valor.Aplicaciones.Sum(static a => a.MontoCentavos));
        foreach (var destino in new[] { "APORTACION_PATRIMONIAL", "FONDO_INSTITUCIONAL", "AHORRO" })
        {
            Assert.Equal(
                rA.Valor.Aplicaciones.Single(a => a.TipoDestino == destino).MontoCentavos,
                rB.Valor.Aplicaciones.Single(a => a.TipoDestino == destino).MontoCentavos);
        }

        // Oráculo contable independiente sobre el libro diario real: Activo = Pasivo + Patrimonio + (Ingresos - Gastos)
        using var cn = AbrirConexion();
        var balance = cn.QuerySingle<(long Activo, long Pasivo, long Patrimonio, long Ingresos, long Gastos, long TotalDebe, long TotalHaber)>(
            """
            SELECT
                COALESCE(SUM(CASE WHEN substr(p.codigo, 1, 1) = '1' THEN d.debe - d.haber ELSE 0 END), 0) AS Activo,
                COALESCE(SUM(CASE WHEN substr(p.codigo, 1, 1) = '2' THEN d.haber - d.debe ELSE 0 END), 0) AS Pasivo,
                COALESCE(SUM(CASE WHEN substr(p.codigo, 1, 1) = '3' THEN d.haber - d.debe ELSE 0 END), 0) AS Patrimonio,
                COALESCE(SUM(CASE WHEN substr(p.codigo, 1, 1) = '5' THEN d.haber - d.debe ELSE 0 END), 0) AS Ingresos,
                COALESCE(SUM(CASE WHEN substr(p.codigo, 1, 1) = '4' THEN d.debe - d.haber ELSE 0 END), 0) AS Gastos,
                COALESCE(SUM(d.debe), 0) AS TotalDebe,
                COALESCE(SUM(d.haber), 0) AS TotalHaber
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id
            WHERE a.estado = 'APROBADO';
            """);

        Assert.Equal(balance.TotalDebe, balance.TotalHaber);
        Assert.Equal(balance.Activo, balance.Pasivo + balance.Patrimonio + (balance.Ingresos - balance.Gastos));
        Assert.Equal(6_000L, balance.Activo);
        Assert.Equal(4_800L, balance.Patrimonio); // 2 * $24.00 aportaciones
        Assert.Equal(1_200L, balance.Pasivo);     // 2 * ($2.00 fondo + $4.00 ahorro)
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    /// <summary>
    /// INV-09: Verifica que FechaInstitucional.DesdeUtc no desplaza al día siguiente entre las 19:00 y 23:59 hora de Ecuador.
    /// </summary>
    [Fact]
    public void FechaInstitucional_FranjaNocturnaEcuador_NoDesplazaAlDiaSiguiente()
    {
        // 2026-03-15 20:30 hora Ecuador = 2026-03-16 01:30 UTC
        var nocheEcuadorUtc = new DateTimeOffset(2026, 3, 16, 1, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 3, 15), FechaInstitucional.DesdeUtc(nocheEcuadorUtc));

        // 2026-03-15 23:59:59 hora Ecuador = 2026-03-16 04:59:59 UTC
        var limiteEcuadorUtc = new DateTimeOffset(2026, 3, 16, 4, 59, 59, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 3, 15), FechaInstitucional.DesdeUtc(limiteEcuadorUtc));

        // 2026-03-16 00:00:00 hora Ecuador = 2026-03-16 05:00:00 UTC
        var medianocheEcuadorUtc = new DateTimeOffset(2026, 3, 16, 5, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 3, 16), FechaInstitucional.DesdeUtc(medianocheEcuadorUtc));
    }

    private (UnidadDeTrabajo Unidad, CuadreAuxiliaresRepositorio Cuadre, Guid SocioId,
        ServicioAportacionesPatrimoniales Aportaciones, ServicioFondosInstitucionales Fondos, Guid TipoId)
        PrepararServiciosBase()
    {
        var (u, c, s, a, f, t, _) = PrepararServiciosConRecaudacion();
        return (u, c, s, a, f, t);
    }

    private (UnidadDeTrabajo Unidad, CuadreAuxiliaresRepositorio Cuadre, Guid SocioId,
        ServicioAportacionesPatrimoniales Aportaciones, ServicioFondosInstitucionales Fondos, Guid TipoId,
        ServicioRecaudacionCompuesta Recaudacion)
        PrepararServiciosConRecaudacion()
    {
        var sesion = new SesionPruebaLocal();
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
        var prodAhoId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var verAhoId = Guid.CreateVersion7();
        var ctaAhoId = Guid.CreateVersion7();
        var tipoId = SemillaContablePrueba.TipoTransferenciaAhorro;

        cn.Execute(
            """
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@pid, 'N', 'C', '1710034065', 'Luis', 'Oraculo', '1990-05-10', 'M', 'SOLTERO', 'ECU', 'ECU',
                'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 120000, 0, @regEn);
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @pid, 'SOC-ORA-001', @fecha, 'ACTIVO', 1);
            INSERT OR IGNORE INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejId, @anio, 'ABIERTO');
            INSERT OR IGNORE INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@perId, (SELECT ejercicio_id FROM con_ejercicio WHERE anio = @anio), @mes, 'ABIERTO');
            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, vigente_desde)
            VALUES (@prodId, 'AHORRO', 'AHO-ORACULO', 'Ahorro Oraculo', 'EN_EVALUACION', '2026-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha)
            VALUES (@evalId, @prodId, 'Bajo', 'BAJO', 'Control', '2026-01-01');
            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;
            INSERT INTO aho_version_producto (version_producto_id, producto_id, numero_version, codigo, activo, retirable, saldo_minimo)
            VALUES (@verId, @prodId, 1, 'VISTA', 1, 1, 0);
            INSERT INTO aho_cuenta_ahorro (cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura, saldo_contable, saldo_bloqueado, interes_acumulado, estado)
            VALUES (@ctaId, @socioId, 'AHO-ORA-001', 'V', 'DA', @fecha, 0, 0, 0, 'ACTIVA');
            INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@ctaId, @verId);
            INSERT OR IGNORE INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@uid, '3a261ac5-b646-55ae-b064-d7fed20997c5', '2026-01-01', NULL, @uid);
            """,
            new
            {
                pid = personaId.ToString("D"),
                socioId = socioId.ToString("D"),
                fecha = fechaAbierta,
                regEn = InstanteFijo.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                ejId = Guid.CreateVersion7().ToString("D"),
                perId = Guid.CreateVersion7().ToString("D"),
                anio = fechaOp.Year,
                mes = fechaOp.Month,
                prodId = prodAhoId.ToString("D"),
                evalId = evalId.ToString("D"),
                verId = verAhoId.ToString("D"),
                ctaId = ctaAhoId.ToString("D"),
                uid = usuarioSistemaId.ToString("D"),
            });

        SemillaContablePrueba.AsegurarReglaMatrizContable(cn, tipoId, SemillaContablePrueba.CuentaEfectivo110105, CuentaPatrimonio330105, componente: "APORTACION_PATRIMONIAL");
        SemillaContablePrueba.AsegurarReglaMatrizContable(cn, tipoId, SemillaContablePrueba.CuentaEfectivo110105, CuentaPasivoFondo250105, componente: "FONDO_INSTITUCIONAL");
        SemillaContablePrueba.AsegurarReglaMatrizContable(cn, tipoId, SemillaContablePrueba.CuentaEfectivo110105, SemillaContablePrueba.CuentaDepositosAhorro210135, componente: "AHORRO");

        sesion.Configurar(usuarioSistemaId, SemillaContablePrueba.SesionSistemaId);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => sesion.SesionId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var reloj = new FakeTimeProvider(InstanteFijo);
        var traductor = new TraductorErrores();
        var unidad = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var sesionesRepo = new SesionUsuarioRepositorio(new ConsultaSql(fabrica));
        var contabilizar = new Contabilizar(unidad, sesion, traductor, reloj, new AsientoContableRepositorio(), new TransaccionRepositorio());

        var repoSocios = new SocioRepositorio();
        var repoAhorros = new CuentaAhorroRepositorio();
        var repoApo = new CuentaAportacionRepositorio();
        var repoFon = new FondoInstitucionalRepositorio();
        var repoRec = new RecaudacionCompuestaRepositorio();

        return (
            unidad,
            new CuadreAuxiliaresRepositorio(),
            socioId,
            new ServicioAportacionesPatrimoniales(unidad, repoApo, repoSocios, contabilizar, traductor, sesion, sesionesRepo),
            new ServicioFondosInstitucionales(unidad, repoFon, repoSocios, contabilizar, traductor, sesion, sesionesRepo),
            tipoId,
            new ServicioRecaudacionCompuesta(unidad, repoRec, repoSocios, repoAhorros, repoApo, repoFon, contabilizar, traductor, sesion, sesionesRepo));
    }

    private sealed class SesionPruebaLocal : ISesion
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
        public string? NombreUsuario => "oraculo.test";
        public IReadOnlyList<string> Roles { get; } = ["CAJERO"];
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
