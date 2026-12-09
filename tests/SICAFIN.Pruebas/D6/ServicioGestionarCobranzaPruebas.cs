using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.CreditoYCobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D6;

[Trait("Historia", "SCRUM-94")]
public sealed class ServicioGestionarCobranzaPruebas : BaseDePrueba
{
    private const string SegmentoConsumoId = "bbfb78f8-c75f-59c3-9964-80402e2768a4";
    private const string Fecha = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private static int _secuencia;

    [Fact]
    [Trait("Categoria", "Unidad")]
    [Trait("Criterio", "SCRUM-94/CA-1")]
    [Trait("Criterio", "SCRUM-94/CA-3")]
    [Trait("Criterio", "SCRUM-94/CA-4")]
    [Trait("Criterio", "SCRUM-94/CA-5")]
    public void Dominio_GestionCobranza_ValidaEtapasSinCargoJuicioYRespaldo()
    {
        Assert.Equal(EtapaCobranza.Preventiva, GestionCobranza.DeterminarEtapaSugerida(0, 180));
        Assert.Equal(EtapaCobranza.Extrajudicial, GestionCobranza.DeterminarEtapaSugerida(45, 180));
        Assert.Equal(EtapaCobranza.Judicial, GestionCobranza.DeterminarEtapaSugerida(180, 180));

        var cargoNoPermitido = GestionCobranza.Registrar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EtapaCobranza.Extrajudicial,
            new DateOnly(2026, 11, 26),
            MedioCobranza.Llamada,
            ResultadoCobranza.Contactado,
            Guid.CreateVersion7(),
            diasMoraCredito: 30,
            diasMoraJudicialVigente: 180,
            cargoNotificacionIntentado: Dinero.DeCentavos(500L));
        Assert.True(cargoNoPermitido.EsFallo);
        Assert.Equal("E-CRE-COB-CARGO-NO-PERMITIDO", cargoNoPermitido.Error.Codigo);

        var judicialSinJuicio = GestionCobranza.Registrar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EtapaCobranza.Judicial,
            new DateOnly(2026, 11, 26),
            MedioCobranza.Demanda,
            ResultadoCobranza.Negativa,
            Guid.CreateVersion7(),
            diasMoraCredito: 190,
            diasMoraJudicialVigente: 180,
            numeroJuicio: null,
            abogadoPatrocinador: "Abg. María Zambrano");
        Assert.True(judicialSinJuicio.EsFallo);
        Assert.Equal("E-CRE-COB-JUICIO-REQUERIDO", judicialSinJuicio.Error.Codigo);

        var prorrogaSinRespaldo = GestionCobranza.Registrar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EtapaCobranza.Extrajudicial,
            new DateOnly(2026, 11, 26),
            MedioCobranza.Visita,
            ResultadoCobranza.CompromisoPago,
            Guid.CreateVersion7(),
            diasMoraCredito: 20,
            diasMoraJudicialVigente: 180,
            compromisoPago: new DateOnly(2026, 12, 5),
            esProrrogaOJustificacion: true,
            archivoRespaldoId: null);
        Assert.True(prorrogaSinRespaldo.EsFallo);
        Assert.Equal("E-CRE-COB-RESPALDO-REQUERIDO", prorrogaSinRespaldo.Error.Codigo);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-94/CA-1")]
    [Trait("Criterio", "SCRUM-94/CA-5")]
    [Trait("Criterio", "SCRUM-94/CA-7")]
    [Trait("Criterio", "SCRUM-94/CA-8")]
    public async Task FlujoPrincipal_ConsultarMoraYRegistrarGestionSinCargo_IdempotenteYBitacoraEncadenada()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(vencimientoCuota1: "2026-10-20"); // 37 días de mora al 2026-11-26
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.Oficial);

        var consulta = await servicio.ConsultarMora(new ConsultarMoraConsulta(esc.CreditoId), ct);
        Assert.True(consulta.Exito);
        Assert.NotNull(consulta.Datos);
        Assert.Equal(180, consulta.Datos.DiasMoraJudicialVigente);
        var item = Assert.Single(consulta.Datos.Creditos);
        Assert.Equal(esc.CreditoId, item.CreditoId);
        Assert.True(item.DiasMora >= 37);
        Assert.Equal("EXTRAJUDICIAL", item.EtapaSugerida);
        Assert.False(item.ElegibleEtapaJudicial);

        // Intento de cobrar cargo por notificación es rechazado.
        var conCargo = await servicio.RegistrarGestion(
            new RegistrarGestionCobranzaComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "EXTRAJUDICIAL",
                "LLAMADA",
                "CONTACTADO",
                CargoNotificacionCentavos: 250L),
            ct);
        Assert.False(conCargo.Exito);
        Assert.Equal("E-CRE-COB-CARGO-NO-PERMITIDO", conCargo.Error!.Codigo);

        // Prórroga/justificación sin archivo de respaldo es rechazada (CA-5).
        var prorrogaSinArchivo = await servicio.RegistrarGestion(
            new RegistrarGestionCobranzaComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "EXTRAJUDICIAL",
                "VISITA",
                "COMPROMISO_PAGO",
                CompromisoPago: new DateOnly(2026, 12, 10),
                EsProrrogaOJustificacion: true,
                ArchivoRespaldoId: null),
            ct);
        Assert.False(prorrogaSinArchivo.Exito);
        Assert.Equal("E-CRE-COB-RESPALDO-REQUERIDO", prorrogaSinArchivo.Error!.Codigo);

        // Registro exitoso con respaldo documental + idempotencia (CA-1, CA-5, CA-7).
        var cmd = new RegistrarGestionCobranzaComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            "EXTRAJUDICIAL",
            "VISITA",
            "COMPROMISO_PAGO",
            CompromisoPago: new DateOnly(2026, 12, 10),
            EsProrrogaOJustificacion: true,
            ArchivoRespaldoId: esc.ArchivoEvidenciaId);

        var res1 = await servicio.RegistrarGestion(cmd, ct);
        Assert.True(res1.Exito);
        Assert.NotNull(res1.Datos);
        Assert.Equal(0L, res1.Datos.CargoCobradoCentavos);
        Assert.Equal("EXTRAJUDICIAL", res1.Datos.Etapa);
        Assert.Equal(esc.ArchivoEvidenciaId, res1.Datos.ArchivoRespaldoId);

        var res2 = await servicio.RegistrarGestion(cmd, ct);
        Assert.True(res2.Exito);
        Assert.Equal(res1.Datos.GestionId, res2.Datos!.GestionId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_gestion_cobranza WHERE credito_id = @id;",
            new { id = esc.CreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-94/CA-3")]
    [Trait("Criterio", "SCRUM-94/CA-4")]
    public async Task EtapaJudicial_ExigePlazoParametricoJuicioYAbogado()
    {
        var ct = TestContext.Current.CancellationToken;
        // 190 días de mora (vencimiento 2026-05-20 respecto a 2026-11-26)
        var esc = Preparar(vencimientoCuota1: "2026-05-20");
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.Oficial);

        // Sin número de juicio -> rechazado (CA-3).
        var sinJuicio = await servicio.RegistrarGestion(
            new RegistrarGestionCobranzaComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "JUDICIAL",
                "DEMANDA",
                "NEGATIVA",
                NumeroJuicio: null,
                AbogadoPatrocinador: "Abg. Roberto Paredes"),
            ct);
        Assert.False(sinJuicio.Exito);
        Assert.Equal("E-CRE-COB-JUICIO-REQUERIDO", sinJuicio.Error!.Codigo);

        // Sin abogado patrocinador -> rechazado (CA-4).
        var sinAbogado = await servicio.RegistrarGestion(
            new RegistrarGestionCobranzaComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "JUDICIAL",
                "DEMANDA",
                "NEGATIVA",
                NumeroJuicio: "17230-2026-00412",
                AbogadoPatrocinador: null),
            ct);
        Assert.False(sinAbogado.Exito);
        Assert.Equal("E-CRE-COB-ABOGADO-REQUERIDO", sinAbogado.Error!.Codigo);

        // Subir DIAS_MORA_JUDICIAL a 200 días en reg_parametro_normativo bloquea pase judicial (CA-4).
        using (var cn = AbrirConexion())
        {
            ActualizarParametroVigente(cn, "DIAS_MORA_JUDICIAL", 200L, "DIAS", "2026-11-24", "2026-11-25");
        }

        var bajoNuevoUmbral = await servicio.RegistrarGestion(
            new RegistrarGestionCobranzaComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "JUDICIAL",
                "DEMANDA",
                "NEGATIVA",
                NumeroJuicio: "17230-2026-00412",
                AbogadoPatrocinador: "Abg. Roberto Paredes"),
            ct);
        Assert.False(bajoNuevoUmbral.Exito);
        Assert.Equal("E-CRE-COB-MORA-JUDICIAL", bajoNuevoUmbral.Error!.Codigo);

        // Bajar DIAS_MORA_JUDICIAL a 180 permite el registro judicial con juicio y abogado.
        using (var cn = AbrirConexion())
        {
            ActualizarParametroVigente(cn, "DIAS_MORA_JUDICIAL", 180L, "DIAS", "2026-11-25", "2026-11-26");
        }

        var okJudicial = await servicio.RegistrarGestion(
            new RegistrarGestionCobranzaComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "JUDICIAL",
                "DEMANDA",
                "NEGATIVA",
                NumeroJuicio: "17230-2026-00412",
                AbogadoPatrocinador: "Abg. Roberto Paredes"),
            ct);
        Assert.True(okJudicial.Exito);
        Assert.NotNull(okJudicial.Datos);
        Assert.Equal("JUDICIAL", okJudicial.Datos.Etapa);
        Assert.Equal("17230-2026-00412", okJudicial.Datos.NumeroJuicio);
        Assert.Equal("Abg. Roberto Paredes", okJudicial.Datos.AbogadoPatrocinador);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-94/CA-2")]
    [Trait("Criterio", "SCRUM-94/CA-7")]
    [Trait("Criterio", "SCRUM-94/CA-8")]
    public async Task DiferimientoExtraordinario_Jprfm2026051F_ValidaTope90DiasUnicidadYTrasladaCuotas()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(vencimientoCuota1: "2026-11-10");
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.Oficial);

        // Más de 90 días -> rechazado.
        var masDe90 = await servicio.Diferir(
            new DiferirCreditoComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                esc.MedidaAlivioId,
                DiasDiferimiento: 91,
                esc.ResolucionId,
                esc.ArchivoEvidenciaId,
                EvaluacionAfectacionRealizada: true,
                TablaInformadaAlDeudor: true,
                AceptacionEscritaDeudor: true),
            ct);
        Assert.False(masDe90.Exito);
        Assert.Equal("E-CRE-ALIVIO-MAX-90-DIAS", masDe90.Error!.Codigo);

        // Sin aceptación escrita del deudor -> rechazado.
        var sinAceptacion = await servicio.Diferir(
            new DiferirCreditoComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                esc.MedidaAlivioId,
                DiasDiferimiento: 60,
                esc.ResolucionId,
                esc.ArchivoEvidenciaId,
                EvaluacionAfectacionRealizada: true,
                TablaInformadaAlDeudor: true,
                AceptacionEscritaDeudor: false),
            ct);
        Assert.False(sinAceptacion.Exito);
        Assert.Equal("E-CRE-ALIVIO-REQUISITOS", sinAceptacion.Error!.Codigo);

        // Diferimiento válido de 90 días.
        var cmd = new DiferirCreditoComando(
            Guid.CreateVersion7(),
            esc.CreditoId,
            esc.MedidaAlivioId,
            DiasDiferimiento: 90,
            esc.ResolucionId,
            esc.ArchivoEvidenciaId,
            EvaluacionAfectacionRealizada: true,
            TablaInformadaAlDeudor: true,
            AceptacionEscritaDeudor: true);

        var ok = await servicio.Diferir(cmd, ct);
        Assert.True(ok.Exito);
        Assert.NotNull(ok.Datos);
        Assert.Equal("KI", ok.Datos.PeriodoGracia);
        Assert.Equal(3, ok.Datos.NumeroPeriodosGracia);
        Assert.Equal(2, ok.Datos.CuotasDiferidas);
        Assert.Equal(new DateOnly(2027, 3, 10), ok.Datos.NuevaFechaVencimiento);

        // Idempotencia (CA-7).
        var repetido = await servicio.Diferir(cmd, ct);
        Assert.True(repetido.Exito);
        Assert.Equal(ok.Datos.NuevaFechaVencimiento, repetido.Datos!.NuevaFechaVencimiento);

        // Segundo diferimiento para el mismo deudor -> rechazado (una sola vez por deudor).
        var segundo = await servicio.Diferir(
            new DiferirCreditoComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                esc.MedidaAlivioId,
                DiasDiferimiento: 30,
                esc.ResolucionId,
                esc.ArchivoEvidenciaId,
                EvaluacionAfectacionRealizada: true,
                TablaInformadaAlDeudor: true,
                AceptacionEscritaDeudor: true),
            ct);
        Assert.False(segundo.Exito);
        Assert.Equal("E-CRE-ALIVIO-UNICO-POR-DEUDOR", segundo.Error!.Codigo);

        using var cn = AbrirConexion();
        var nuevoVencCuota1 = cn.ExecuteScalar<string>(
            "SELECT vencimiento FROM cre_cuota_credito WHERE cuota_id = @id;",
            new { id = esc.Cuota1Id.ToString("D") });
        Assert.Equal("2027-02-08", nuevoVencCuota1); // 2026-11-10 + 90 días
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-94/CA-6")]
    public async Task DisparadoresInmutabilidadYSinBorrado_SeTraducenAErrorFuncionalConCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = Preparar(vencimientoCuota1: "2026-10-20");
        var servicio = CrearServicio();
        using var sesion = Establecer(esc.Oficial);

        var res = await servicio.RegistrarGestion(
            new RegistrarGestionCobranzaComando(
                Guid.CreateVersion7(),
                esc.CreditoId,
                "EXTRAJUDICIAL",
                "LLAMADA",
                "CONTACTADO"),
            ct);
        Assert.True(res.Exito);

        var traductor = new TraductorErrores();
        using var cn = AbrirConexion();

        var exUpdate = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cre_gestion_cobranza SET resultado = 'PAGO' WHERE gestion_id = @id;",
                new { id = res.Datos!.GestionId.ToString("D") }));
        var errUpdate = traductor.Traducir(exUpdate);
        Assert.Equal(TipoError.Funcional, errUpdate.Tipo);
        Assert.StartsWith("E-", errUpdate.Codigo, StringComparison.Ordinal);

        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "DELETE FROM cre_gestion_cobranza WHERE gestion_id = @id;",
                new { id = res.Datos!.GestionId.ToString("D") }));
        var errDelete = traductor.Traducir(exDelete);
        Assert.Equal(TipoError.Funcional, errDelete.Tipo);
        Assert.StartsWith("E-", errDelete.Codigo, StringComparison.Ordinal);
    }

    private ServicioGestionarCobranza CrearServicio()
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

        return new ServicioGestionarCobranza(
            ejecutor,
            uow,
            new CobranzaRepositorio(),
            new CreditoRepositorio(),
            new MedidaAlivioRepositorio(consultaSql),
            parametros,
            new UsuarioRepositorio(consultaSql),
            new SesionUsuarioRepositorio(),
            sesion,
            traductor);
    }

    private EscenarioD61 Preparar(string vencimientoCuota1)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

        var seq = Interlocked.Increment(ref _secuencia);
        var sufijo = $"{seq:D4}{Guid.CreateVersion7().ToString("N")[^6..]}";
        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var evalId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();
        var cuota1Id = Guid.CreateVersion7();
        var cuota2Id = Guid.CreateVersion7();
        var medidaAlivioId = Guid.CreateVersion7();
        var archivoId = Guid.CreateVersion7();

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        SemillaContablePrueba.AsegurarTodoBase(cn, tx);

        var rolOficialId = cn.QuerySingle<string>(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'OFICIAL_CREDITO' LIMIT 1;",
            transaction: tx);
        var normaId = cn.QuerySingle<string>(
            "SELECT norma_id FROM reg_norma LIMIT 1;",
            transaction: tx);
        var politicaRetId = cn.QuerySingle<string>(
            "SELECT politica_retencion_id FROM aud_politica_retencion LIMIT 1;",
            transaction: tx);

        var oficial = SembrarUsuario(cn, tx, $"oficial.d61.{sufijo}", $"171{seq:D7}", rolOficialId);
        var socioPersonaId = SembrarPersona(cn, tx, $"174{seq:D7}", "Luis", "Deudor");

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

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolOficial, @permiso, 0);

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrg, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', '2026-01-05T11:00:00.000Z', 10, 10, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucion, @sesionOrg, @numRes, 'CREDITO', 'Resolucion alivio prueba D6.1', 10, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo) VALUES (@manualId, 'CREDITO');
            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucion, '2026-01-05');

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socio, @personaSocio, @numeroSocio, '2026-01-10', 'ACTIVO', 1);

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodId, 'CREDITO', @codProd, 'Microcredito D6.1', 'EN_EVALUACION', 0, @resolucion, '2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @prodId, 'Riesgo crediticio', 'MEDIO', 'Control', @resolucion, '2026-01-05');
            UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;
            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@prodId, @segId, 'Credito Consumo D6.1', 'FRANCES', 120000, 5000000, 36, 0, 0, @resolucion);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solId, @socio, @prodId, @versionManualId, 100000, 2,
                'Capital de trabajo', 100000, 20000, 0, @resolucion, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
                destino_financiero, actividad_destino, parroquia_destino_id, clase_garantia,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                fecha_desembolso, tasa_maxima_aplicada, interes_devengado, saldo_capital, capital_vencido,
                dias_mora, estado_cartera, estado
            ) VALUES (
                @credId, @numOp, @solId, @socio, @prodId, 100000, 2,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CREDITO', 'NA',
                'CONSUMO', 'GENERAL', '170101', 'GQ',
                '2026-11-05', '2026-12-10', 120000, 126825,
                '2026-11-05', @tasaMax, 5000, 100000, 50000,
                30, 'VENCIDA', 'VIGENTE'
            );

            INSERT INTO cre_titulo_credito (titulo_id, credito_id, tipo, numero, fecha_suscripcion, custodio)
            VALUES (@tituloId, @credId, 'PAGARE', @numPagare, '2026-11-05', 'Boveda Central');

            INSERT INTO cre_cuota_credito (cuota_id, credito_id, numero, vencimiento, capital, interes, capital_pagado, interes_pagado, estado)
            VALUES (@cuota1Id, @credId, 1, @venc1, 50000, 2500, 0, 0, 'VENCIDA'),
                   (@cuota2Id, @credId, 2, '2026-12-10', 50000, 2500, 0, 0, 'PENDIENTE');

            INSERT INTO cre_medida_alivio (medida_id, norma_id, codigo_reporte, aplicable_desde, aplicable_hasta, reportar_hasta)
            VALUES (@medidaId, @normaId, 'JPRFM-2026-051-F', '2026-01-01', '2027-12-31', '2028-12-31');

            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_en, registrado_por, politica_retencion_id, conservar_hasta
            ) VALUES (
                @archivoId, 'evidencia_cobranza.pdf', 'EVIDENCIA', 'CONFIDENCIAL', @huellaArchivo, 4096,
                @ahora, @oficialId, @politicaRetId, '2036-11-26'
            );
            """,
            new
            {
                fecha = Fecha,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                ahora = Instante,
                rolOficial = rolOficialId,
                permiso = ServicioGestionarCobranza.PermisoGestionarCobranza,
                organo = organoId.ToString("D"),
                sesionOrg = sesionOrgId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
                numRes = $"RES-D61-{sufijo}",
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                socio = socioId.ToString("D"),
                personaSocio = socioPersonaId.ToString("D"),
                numeroSocio = $"SOC-D61-{sufijo}",
                prodId = productoId.ToString("D"),
                codProd = $"PROD-D61-{sufijo}",
                evalId = evalId.ToString("D"),
                segId = SegmentoConsumoId,
                solId = solicitudId.ToString("D"),
                credId = creditoId.ToString("D"),
                numOp = $"OP-D61-{sufijo}",
                tasaMax = tasaMaximaSegmento,
                tituloId = Guid.CreateVersion7().ToString("D"),
                numPagare = $"PAG-D61-{sufijo}",
                cuota1Id = cuota1Id.ToString("D"),
                cuota2Id = cuota2Id.ToString("D"),
                venc1 = vencimientoCuota1,
                medidaId = medidaAlivioId.ToString("D"),
                normaId,
                archivoId = archivoId.ToString("D"),
                huellaArchivo = new string('c', 64),
                oficialId = SesionActual.UsuarioSistemaId.ToString("D"),
                politicaRetId,
            },
            tx);

        tx.Commit();
        return new EscenarioD61(oficial, creditoId, cuota1Id, resolucionId, medidaAlivioId, archivoId);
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
            VALUES (@sesion, @usuario, @ahora, '127.0.0.1', 'Prueba D6.1', 'EXITO', @huella);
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

    private static void ActualizarParametroVigente(
        SqliteConnection cn,
        string codigo,
        long nuevoValor,
        string unidad,
        string vigenteHastaAnterior,
        string vigenteDesdeNueva)
    {
        var articuloId = cn.QuerySingle<string>(
            "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = @codigo AND vigente_hasta IS NULL LIMIT 1;",
            new { codigo });
        cn.Execute(
            "UPDATE reg_parametro_normativo SET vigente_hasta = @vigenteHastaAnterior WHERE codigo = @codigo AND vigente_hasta IS NULL;",
            new { codigo, vigenteHastaAnterior });
        cn.Execute(
            """
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
            VALUES (@id, @articuloId, @codigo, @valor, @unidad, @vigenteDesdeNueva, @ahora);
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                articuloId,
                codigo,
                valor = nuevoValor,
                unidad,
                vigenteDesdeNueva,
                ahora = Instante,
            });
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, ["OFICIAL_CREDITO"]);

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record EscenarioD61(
        UsuarioPrueba Oficial,
        Guid CreditoId,
        Guid Cuota1Id,
        Guid ResolucionId,
        Guid MedidaAlivioId,
        Guid ArchivoEvidenciaId);
}
