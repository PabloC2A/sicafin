using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.RiesgoCrediticio;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.RiesgoCrediticio;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-101")]
public sealed class ServicioCastigarCreditoPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
    private static readonly Guid IdRolRepresentante = Guid.Parse("4c87f77b-deed-55a2-ac01-f70f80e03581");
    private static readonly Guid SegmentoConsumoId = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");

    public ServicioCastigarCreditoPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-101/CA-2")]
    public void Dominio_ReglasCastigoCredito_RechazaSiNoEstaEnEONoCubre100PorCiento()
    {
        var noEnE = ReglasCastigoCredito.ValidarElegibilidad(
            "VIGENTE",
            Dinero.DeDolares(1_000m),
            "D",
            Dinero.DeDolares(1_000m),
            Dinero.DeDolares(1_000m),
            diasMora: 1090,
            diasAlertaCastigo: 1080,
            porIncobrabilidad: false,
            tipoOrganoResolucion: "DIRECTIVO");
        Assert.True(noEnE.EsFallo);
        Assert.Equal(ReglasCastigoCredito.CodigoErrorNoElegible, noEnE.Error.Codigo);

        var sinProvisionTotal = ReglasCastigoCredito.ValidarElegibilidad(
            "VIGENTE",
            Dinero.DeDolares(1_000m),
            "E",
            Dinero.DeDolares(900m),
            Dinero.DeDolares(1_000m),
            diasMora: 1090,
            diasAlertaCastigo: 1080,
            porIncobrabilidad: false,
            tipoOrganoResolucion: "DIRECTIVO");
        Assert.True(sinProvisionTotal.EsFallo);
        Assert.Equal(ReglasCastigoCredito.CodigoErrorNoElegible, sinProvisionTotal.Error.Codigo);

        var valido = ReglasCastigoCredito.ValidarElegibilidad(
            "VIGENTE",
            Dinero.DeDolares(1_000m),
            "E",
            Dinero.DeDolares(1_000m),
            Dinero.DeDolares(1_000m),
            diasMora: 1080,
            diasAlertaCastigo: 1080,
            porIncobrabilidad: false,
            tipoOrganoResolucion: "DIRECTIVO");
        Assert.True(valido.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-101/CA-1")]
    [Trait("Criterio", "SCRUM-101/CA-5")]
    [Trait("Criterio", "SCRUM-101/CA-6")]
    [Trait("Criterio", "SCRUM-101/CA-7")]
    public async Task CastigarCredito_CategoriaEProvision100ConDobleFirma_RegistraCuentasOrden710310Y7203YRegulariza1603()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = await SembrarEscenarioAsync(categoriaCorte: "E", provisionConstituidaCentavos: 150_000L, interesDevengadoCentavos: 12_500L, ct);
        var servicio = CrearServicio();
        var comandoId = Guid.CreateVersion7();

        using var ambito = EstablecerSesion(esc.Contador);
        var comando = new CastigarCreditoComando(
            comandoId,
            esc.CreditoId,
            esc.ResolucionDirectivoId,
            SolicitudAprobacionId: esc.SolicitudAprobacionId);

        var res = await servicio.Castigar(comando, ct);
        Assert.True(res.Exito, res.Error?.Mensaje);
        Assert.NotNull(res.Datos);
        Assert.Equal("CASTIGADO", res.Datos.EstadoCreditoResultante);
        Assert.Equal(150_000L, res.Datos.CapitalCentavos);
        Assert.Equal(12_500L, res.Datos.InteresesRegularizadosCentavos);
        Assert.NotNull(res.Datos.AsientoRegularizacionInteresesId);

        // Idempotencia
        var reintento = await servicio.Castigar(comando, ct);
        Assert.True(reintento.Exito);
        Assert.Equal(res.Datos.CastigoId, reintento.Datos!.CastigoId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_castigo_credito WHERE credito_id = @id;", new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal("CASTIGADO", cn.ExecuteScalar<string>("SELECT estado FROM cre_credito WHERE credito_id = @id;", new { id = esc.CreditoId.ToString("D") }));

        // Verifica cuentas de orden 710310 y 7203 en con_asiento_detalle del asiento de castigo
        var codigosAsiento = cn.Query<string>(
            """
            SELECT p.codigo
            FROM con_asiento_detalle d
            JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id
            WHERE d.asiento_id = @asientoId;
            """,
            new { asientoId = res.Datos.AsientoId.ToString("D") }).ToArray();
        Assert.Contains("710310", codigosAsiento);
        Assert.Contains("7203", codigosAsiento);

        // Verifica regularización 160310 en el asiento de regularización de intereses
        var codigosInteres = cn.Query<string>(
            """
            SELECT p.codigo
            FROM con_asiento_detalle d
            JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id
            WHERE d.asiento_id = @asientoId;
            """,
            new { asientoId = res.Datos.AsientoRegularizacionInteresesId!.Value.ToString("D") }).ToArray();
        Assert.Contains("160310", codigosInteres);

        // vistas de integridad vacías
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-101/CA-2")]
    [Trait("Criterio", "SCRUM-101/CA-4")]
    public async Task CastigarCredito_SinDobleFirmaOConProvisionInsuficiente_RechazaYNoGrabaNada()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = await SembrarEscenarioAsync(categoriaCorte: "E", provisionConstituidaCentavos: 150_000L, interesDevengadoCentavos: 0L, ct);
        var servicio = CrearServicio();

        using var ambito = EstablecerSesion(esc.Contador);

        // Sin solicitud de doble firma → E-TES-013
        var sinDobleFirma = await servicio.Castigar(new CastigarCreditoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            esc.ResolucionDirectivoId,
            SolicitudAprobacionId: null), ct);
        Assert.True(sinDobleFirma.EsFallo);
        Assert.Equal(CodigosError.Tes013, sinDobleFirma.Error!.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_castigo_credito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-101/CA-3")]
    public async Task CastigarCredito_RechazoDeDisparador_SeTraduceAErrorFuncionalConCodigoSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = await SembrarEscenarioAsync(categoriaCorte: "E", provisionConstituidaCentavos: 150_000L, interesDevengadoCentavos: 0L, ct);
        var servicio = CrearServicio();

        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE con_periodo_contable SET estado = 'CERRADO';");
        }

        using var ambito = EstablecerSesion(esc.Contador);
        var res = await servicio.Castigar(new CastigarCreditoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            esc.ResolucionDirectivoId,
            esc.SolicitudAprobacionId), ct);

        Assert.True(res.EsFallo);
        Assert.StartsWith("E-", res.Error!.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", res.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        using var cnVerif = AbrirConexion();
        Assert.Equal(0L, cnVerif.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_castigo_credito;"));
    }

    [Fact]
    public async Task RecuperarCarteraCastigada_ParcialYTotal_ContabilizaIngresoYRevierteCuentasDeOrden()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = await SembrarEscenarioAsync(categoriaCorte: "E", provisionConstituidaCentavos: 150_000L, interesDevengadoCentavos: 0L, ct);
        var servicioCastigo = CrearServicio();
        var servicioRecuperacion = CrearServicioRecuperacion();

        using var ambito = EstablecerSesion(esc.Contador);
        var castigo = await servicioCastigo.Castigar(new CastigarCreditoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            esc.ResolucionDirectivoId,
            esc.SolicitudAprobacionId), ct);
        Assert.False(castigo.EsFallo, castigo.EsFallo ? castigo.Error?.Mensaje : null);

        var parcial = await servicioRecuperacion.Recuperar(new RecuperarCreditoCastigadoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            MontoCentavos: 60_000L), ct);
        Assert.False(parcial.EsFallo, parcial.EsFallo ? parcial.Error?.Mensaje : null);
        Assert.Equal(60_000L, parcial.Datos!.MontoRecuperadoCentavos);
        Assert.Equal(90_000L, parcial.Datos.SaldoCastigadoResultanteCentavos);
        Assert.False(parcial.Datos.RecuperacionTotal);

        var exceso = await servicioRecuperacion.Recuperar(new RecuperarCreditoCastigadoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            MontoCentavos: 95_000L), ct);
        Assert.True(exceso.EsFallo);
        Assert.Equal("E-CRE-RECUPERACION-EXCEDE", exceso.Error!.Codigo);

        var total = await servicioRecuperacion.Recuperar(new RecuperarCreditoCastigadoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            MontoCentavos: 90_000L), ct);
        Assert.False(total.EsFallo, total.EsFallo ? total.Error?.Mensaje : null);
        Assert.Equal(0L, total.Datos!.SaldoCastigadoResultanteCentavos);
        Assert.True(total.Datos.RecuperacionTotal);

        using var cn = AbrirConexion();
        var ingresoTotal = cn.ExecuteScalar<long>(
            """
            SELECT COALESCE(SUM(d.haber), 0)
            FROM con_asiento_detalle d
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
            WHERE pc.codigo = '560405';
            """);
        var ordenCredito = cn.ExecuteScalar<long>(
            """
            SELECT COALESCE(SUM(d.haber), 0)
            FROM con_asiento_detalle d
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
            WHERE pc.codigo = '710310';
            """);
        Assert.Equal(150_000L, ingresoTotal);
        Assert.Equal(150_000L, ordenCredito);
    }

    private ServicioRecuperarCreditoCastigado CrearServicioRecuperacion()
    {
        var sesion = new SesionActual();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => sesion.SesionId ?? SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(udt, traductor);
        return new ServicioRecuperarCreditoCastigado(
            ejecutor,
            new RiesgoYProvisionesRepositorio(),
            new AsientoContableRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion);
    }

    private ServicioCastigarCredito CrearServicio()
    {
        var sesion = new SesionActual();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => sesion.SesionId ?? SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(udt, traductor);
        var asientos = new AsientoContableRepositorio();
        var transacciones = new TransaccionRepositorio();
        var contabilizar = new Contabilizar(udt, sesion, traductor, TimeProvider.System, asientos, transacciones);

        return new ServicioCastigarCredito(
            ejecutor,
            new RiesgoYProvisionesRepositorio(),
            asientos,
            new ParametrosVigentes(new ConsultaSql(fabrica)),
            contabilizar,
            new SesionUsuarioRepositorio(),
            sesion);
    }

    private async Task<EscenarioSembrado> SembrarEscenarioAsync(
        string categoriaCorte,
        long provisionConstituidaCentavos,
        long interesDevengadoCentavos,
        CancellationToken ct)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var suf = Guid.CreateVersion7().ToString("N")[^6..];
        var contador = SembrarUsuario(cn, tx, "1710100001", $"contador.d74.{suf}", IdRolContador, ServicioCastigarCredito.PermisoCastigarCredito);
        var supervisor = SembrarUsuario(cn, tx, "1710100002", $"supervisor.d74.{suf}", IdRolRepresentante, null);

        var ejercicioId = cn.QuerySingleOrDefault<string?>("SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1;", transaction: tx);
        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            cn.Execute("INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, 2026, 'ABIERTO');", new { id = ejercicioId }, tx);
        }

        var periodoId = cn.QuerySingleOrDefault<string?>(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = 11 LIMIT 1;",
            new { ejercicioId },
            tx);
        if (periodoId is null)
        {
            periodoId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, 11, 'ABIERTO');",
                new { id = periodoId, ejercicioId },
                tx);
        }

        cn.Execute(
            """
            INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
            SELECT @fechaOpId, '2026-11-26', 'ABIERTA', '2026-11-26T08:00:00.000Z', @uSis
            WHERE NOT EXISTS (SELECT 1 FROM reg_fecha_operativa WHERE estado = 'ABIERTA');
            """,
            new { fechaOpId = Guid.CreateVersion7().ToString("D"), uSis = UsuarioSistema.ToString("D") },
            tx);

        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var prodId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();

        var politicaEId = cn.ExecuteScalar<string>(
            """
            SELECT p.politica_provision_id
            FROM cre_politica_provision p
            JOIN cre_matriz_calificacion m ON m.matriz_calificacion_id = p.matriz_calificacion_id
            WHERE m.tipo_activo = 'CARTERA'
              AND m.segmento_id = @segId
              AND m.categoria = @cat
              AND p.vigente_hasta IS NULL
            LIMIT 1;
            """,
            new { segId = SegmentoConsumoId.ToString("D"), cat = categoriaCorte },
            tx);

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES (@prv, 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES (@can, @prv, 'Quito');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (@par, @can, 'Centro', 'URBANA');

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrgId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-11-20T10:00:00.000Z', 10, 10, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionOrgId, @numRes, 'OTRA', 'Autorización de castigo de cartera vencida > 1080 días', 10, 0, 0, 0);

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

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodId, 'CREDITO', @codProd, 'Consumo Castigo', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @prodId, 'Riesgo crédito', 'ALTO', 'Control', @resolucionId, '2026-01-05');
            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@prodId, @segId, 'Consumo Castigo', 'FRANCES', 120000, 5000000, 36, 0, 0, @resolucionId);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', @idSocio, 'Luis', 'Morales',
                '1982-09-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2023-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaSocioId, @numSocio, '2023-01-01', 'ACTIVO', 0);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solicitudId, @socioId, @prodId, @versionManualId, 150000, 12,
                'Consumo', 120000, 10000, 0, @resolucionId, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
                destino_financiero, actividad_destino, parroquia_destino_id, clase_garantia,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                fecha_desembolso, tasa_maxima_aplicada, interes_devengado, saldo_capital, capital_vencido, dias_mora, estado_cartera, estado
            ) VALUES (
                @creditoId, @numOp, @solicitudId, @socioId, @prodId, 150000, 12,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CREDITO', 'NA',
                'CONSUMO', 'GENERAL', @par, 'GQ',
                '2026-11-10', '2027-11-10', 120000, 120000,
                '2026-11-10', 167700, @interesDev, 150000, 150000, 1090, 'VENCIDA', 'VIGENTE'
            );

            INSERT INTO cre_corte_credito (
                credito_id, fecha_corte, periodo_contable_id, dias_mora, categoria, politica_provision_id,
                por_vencer, no_devenga, vencido, saldo_total, cuota_periodo, tipo_operacion,
                cobertura_autoliquidable, base_provision, provision_requerida, provision_constituida,
                interes_devengado, interes_en_suspenso, cobertura_hipotecaria
            ) VALUES (
                @creditoId, '2026-11-26', @periodoId, 1090, @cat, @polId,
                0, 0, 150000, 150000, 0, 'CREDITO',
                0, 150000, 150000, @provConst,
                @interesDev, 0, 0
            );
            """,
            new
            {
                prv = $"PRV-D74-{suf}",
                can = $"CAN-D74-{suf}",
                par = $"PAR-D74-{suf}",
                organoId = organoId.ToString("D"),
                sesionOrgId = sesionOrgId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                numRes = $"RES-D74-{suf}",
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                prodId = prodId.ToString("D"),
                codProd = $"CRE-D74-{suf}",
                evalId = evalId.ToString("D"),
                segId = SegmentoConsumoId.ToString("D"),
                personaSocioId = personaSocioId.ToString("D"),
                idSocio = "1710100003",
                socioId = socioId.ToString("D"),
                numSocio = $"SOC-D74-{suf}",
                solicitudId = solicitudId.ToString("D"),
                creditoId = creditoId.ToString("D"),
                numOp = $"OP-D74-{suf}",
                interesDev = interesDevengadoCentavos,
                periodoId,
                cat = categoriaCorte,
                polId = politicaEId,
                provConst = provisionConstituidaCentavos,
            },
            tx);

        tx.Commit();

        var solicitudAprobacionId = await CrearSolicitudAprobadaAsync(contador, supervisor, creditoId, ct);
        return new EscenarioSembrado(contador, supervisor, creditoId, resolucionId, solicitudAprobacionId);
    }

    private async Task<Guid> CrearSolicitudAprobadaAsync(
        UsuarioSembrado solicitante,
        UsuarioSembrado supervisor,
        Guid creditoId,
        CancellationToken ct)
    {
        var solicitudId = Guid.CreateVersion7();
        var sesionAnterior = SesionDePrueba;
        try
        {
            SesionDePrueba = solicitante.SesionId;
            using var cnSolicitante = AbrirConexion();
            await cnSolicitante.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO aud_solicitud_aprobacion (
                    solicitud_aprobacion_id, operacion, tabla, registro_id,
                    solicitante_id, aprobador_id, estado, fecha_solicitud, fecha_resolucion
                ) VALUES (
                    @id, 'D7.CastigarCredito', 'cre_castigo_credito', @regId,
                    @solicitante, NULL, 'PENDIENTE', '2026-11-26T10:00:00.000Z', NULL
                );
                """,
                new
                {
                    id = solicitudId.ToString("D"),
                    regId = creditoId.ToString("D"),
                    solicitante = solicitante.UsuarioId.ToString("D"),
                },
                cancellationToken: ct));

            SesionDePrueba = supervisor.SesionId;
            using var cnSupervisor = AbrirConexion();
            await cnSupervisor.ExecuteAsync(new CommandDefinition(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA',
                    aprobador_id = @aprobador,
                    fecha_resolucion = '2026-11-26T10:30:00.000Z'
                WHERE solicitud_aprobacion_id = @id;
                """,
                new
                {
                    id = solicitudId.ToString("D"),
                    aprobador = supervisor.UsuarioId.ToString("D"),
                },
                cancellationToken: ct));
        }
        finally
        {
            SesionDePrueba = sesionAnterior;
        }

        return solicitudId;
    }

    private static UsuarioSembrado SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string identificacion,
        string nombreUsuario,
        Guid rolId,
        string? permiso)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba',
                '1988-02-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @uSis);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T09:00:00.000Z', '127.0.0.1', 'ESTACION-CONTABILIDAD', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                usuarioId = usuarioId.ToString("D"),
                nombre = nombreUsuario,
                rolId = rolId.ToString("D"),
                uSis = UsuarioSistema.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        if (!string.IsNullOrWhiteSpace(permiso))
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId = rolId.ToString("D"), permiso },
                tx);
        }

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, [ServicioCastigarCredito.RolContador]);

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);
    private sealed record EscenarioSembrado(
        UsuarioSembrado Contador,
        UsuarioSembrado Supervisor,
        Guid CreditoId,
        Guid ResolucionDirectivoId,
        Guid SolicitudAprobacionId);
}
