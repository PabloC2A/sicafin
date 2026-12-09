using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.AuditoriaInterna;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.D14;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D14;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-121")]
public sealed class ServicioRevisarCarteraPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid SegmentoConsumoId = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly DateOnly FechaInicioPeriodo = new(2026, 11, 1);
    private static readonly DateOnly FechaCortePeriodo = new(2026, 11, 30);

    public ServicioRevisarCarteraPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-121/CA-1")]
    [Trait("Criterio", "SCRUM-121/CA-3")]
    public async Task FlujoPrincipal_SeleccionarMuestraYRevisarCartera_PersisteYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenarioConCreditos();
        var servicio = CrearServicio();

        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioRevisarCartera.RolAuditor]);

        var muestraRes = await servicio.SeleccionarMuestraCartera(
            new SeleccionarMuestraCarteraConsulta(FechaInicioPeriodo, FechaCortePeriodo, TamanoMuestra: 10),
            ct);

        Assert.True(muestraRes.EsExito);
        Assert.Equal(2, muestraRes.Valor.TotalCreditosPeriodo);
        Assert.Equal(2, muestraRes.Valor.Elementos.Count);

        // Prioriza el crédito con factores de riesgo (vinculado, excepción, mora e incompleto).
        var primero = muestraRes.Valor.Elementos[0];
        var segundo = muestraRes.Valor.Elementos[1];
        Assert.Equal(esc.ExpedienteObservadoId, primero.ExpedienteCreditoId);
        Assert.True(primero.EsVinculado);
        Assert.True(primero.CantidadExcepciones > 0);
        Assert.True(primero.DiasMora > 0);
        Assert.Equal("INCOMPLETO", primero.EstadoExpediente);
        Assert.True(primero.TieneConflictoInteresAprobacion);
        Assert.Equal(RevisionCartera.ResultadoObservado, primero.ResultadoSugerido);
        Assert.Equal(RevisionCartera.ResultadoConforme, segundo.ResultadoSugerido);

        var revisionParaServicio = await servicio.RevisarCarteraParaServicio(
            new RevisarCarteraComando(
                Guid.CreateVersion7(),
                RevisionCartera.PeriodicidadMensual,
                FechaInicioPeriodo,
                FechaCortePeriodo,
                "Se evidencian observaciones en expediente vinculado con excepción.",
                [
                    new ExpedienteRevisadoEntrada(primero.ExpedienteCreditoId, primero.ResultadoSugerido, primero.ObservacionesSugeridas),
                    new ExpedienteRevisadoEntrada(segundo.ExpedienteCreditoId, segundo.ResultadoSugerido, "Expediente completo y al día."),
                ]),
            ct);

        Assert.True(revisionParaServicio.Exito);
        Assert.NotNull(revisionParaServicio.Datos);
        Assert.Equal(esc.AuditorUsuario.UsuarioId, revisionParaServicio.Datos.RevisadoPor);
        Assert.Equal(2, revisionParaServicio.Datos.Expedientes.Count);

        var consulta = await servicio.ConsultarRevisionCarteraParaServicio(
            revisionParaServicio.Datos.RevisionCarteraId,
            ct);
        Assert.True(consulta.Exito);
        Assert.NotNull(consulta.Datos);
        Assert.Equal(RevisionCartera.PeriodicidadMensual, consulta.Datos.Periodicidad);
        Assert.Equal(2, consulta.Datos.Expedientes.Count);

        using var cn = AbrirConexion();
        AssertCadenaIntegra(cn);
        var eventos = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla IN ('cre_revision_cartera', 'cre_revision_expediente');");
        Assert.Equal(3L, eventos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-121/CA-2")]
    [Trait("Criterio", "SCRUM-121/CA-3")]
    public async Task ComandoRepetido_MismoComandoId_DevuelveOriginalSinDuplicarYDetectaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenarioConCreditos();
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioRevisarCartera.RolAuditor]);

        var comandoId = Guid.CreateVersion7();
        var comando = new RevisarCarteraComando(
            comandoId,
            RevisionCartera.PeriodicidadTrimestral,
            FechaInicioPeriodo,
            FechaCortePeriodo,
            "Revisión trimestral de muestra priorizada.",
            [
                new ExpedienteRevisadoEntrada(esc.ExpedienteObservadoId, RevisionCartera.ResultadoObservado, "Falta acta de comité sin conflicto."),
            ],
            MorosidadAmpliada: 6_250_000L,
            CoberturaProvisiones: 110_000_000L);

        var primero = await servicio.RevisarCartera(comando, ct);
        Assert.True(primero.EsExito);

        var reintento = await servicio.RevisarCartera(comando, ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(primero.Valor.RevisionCarteraId, reintento.Valor.RevisionCarteraId);
        Assert.Equal(primero.Valor.Expedientes.Count, reintento.Valor.Expedientes.Count);

        var conflicto = await servicio.RevisarCartera(
            comando with { Periodicidad = RevisionCartera.PeriodicidadMensual },
            ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal(ServicioRevisarCartera.CodigoErrorIdempotenciaConflicto, conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_revision_cartera;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_revision_expediente;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-121/CA-1")]
    [Trait("Criterio", "SCRUM-121/CA-3")]
    public async Task IndependenciaPrecondicionYDisparadores_RechazanViolacionesYProtegenIntegridad()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenarioBaseSinCreditos();
        var servicio = CrearServicio();

        // Precondición CA-1: sin créditos concedidos en el período rechaza la revisión.
        using (EstablecerSesion(esc.AuditorUsuario, [ServicioRevisarCartera.RolAuditor]))
        {
            var sinCreditos = await servicio.SeleccionarMuestraCartera(
                new SeleccionarMuestraCarteraConsulta(FechaInicioPeriodo, FechaCortePeriodo),
                ct);
            Assert.True(sinCreditos.EsFallo);
            Assert.Equal(RevisionCartera.CodigoErrorSinCreditos, sinCreditos.Error.Codigo);
        }

        // Rol operativo no puede revisar cartera (DEC-103).
        using (EstablecerSesion(esc.CajeroUsuario, ["CAJERO"]))
        {
            var rechazoRol = await servicio.RevisarCartera(
                new RevisarCarteraComando(
                    Guid.CreateVersion7(),
                    RevisionCartera.PeriodicidadMensual,
                    FechaInicioPeriodo,
                    FechaCortePeriodo,
                    "Intento sin rol Auditor.",
                    [new ExpedienteRevisadoEntrada(Guid.CreateVersion7(), RevisionCartera.ResultadoConforme)]),
                ct);
            Assert.True(rechazoRol.EsFallo);
            Assert.Equal(ServicioRevisarCartera.CodigoErrorPermiso, rechazoRol.Error.Codigo);
        }

        // Sembramos créditos y ejecutamos una revisión válida para probar disparadores SQLite.
        var (expConformeId, _) = SembrarDosCreditosConExpedientes();
        Guid revisionId;
        using (EstablecerSesion(esc.AuditorUsuario, [ServicioRevisarCartera.RolAuditor]))
        {
            var res = await servicio.RevisarCartera(
                new RevisarCarteraComando(
                    Guid.CreateVersion7(),
                    RevisionCartera.PeriodicidadMensual,
                    FechaInicioPeriodo,
                    FechaCortePeriodo,
                    "Revisión válida para validar disparadores de inmutabilidad.",
                    [new ExpedienteRevisadoEntrada(expConformeId, RevisionCartera.ResultadoConforme, "Conforme.")],
                    MorosidadAmpliada: 1_500_000L,
                    CoberturaProvisiones: 100_000_000L),
                ct);
            Assert.True(res.EsExito);
            revisionId = res.Valor.RevisionCarteraId;
        }

        using var cn = AbrirConexion();
        var traductor = new TraductorErrores();

        // E-SEG-001: actor distinto de la sesión activa al insertar en cre_revision_cartera.
        var exActor = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO cre_revision_cartera (
                    revision_cartera_id, periodicidad, fecha_corte,
                    morosidad_ampliada, cobertura_provisiones, conclusiones, revisado_por
                ) VALUES (
                    @id, 'MENSUAL', '2026-11-30', 0, 100000000, 'Actor suplantado', @actorAjeno
                );
                """,
                new
                {
                    id = Guid.CreateVersion7().ToString("D"),
                    actorAjeno = esc.CajeroUsuario.UsuarioId.ToString("D"),
                }));
        Assert.Equal("E-SEG-001", traductor.Traducir(exActor).Codigo);

        // E-DAT-002: inmutabilidad de cre_revision_cartera y cre_revision_expediente.
        var exUpdateCab = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cre_revision_cartera SET conclusiones = 'Alterada' WHERE revision_cartera_id = @id;",
                new { id = revisionId.ToString("D") }));
        Assert.Equal("E-DAT-002", traductor.Traducir(exUpdateCab).Codigo);

        var exUpdateDet = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cre_revision_expediente SET resultado = 'OBSERVADO' WHERE revision_cartera_id = @id;",
                new { id = revisionId.ToString("D") }));
        Assert.Equal("E-DAT-002", traductor.Traducir(exUpdateDet).Codigo);

        // E-DAT-001: prohibición de borrado.
        var exDeleteDet = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "DELETE FROM cre_revision_expediente WHERE revision_cartera_id = @id;",
                new { id = revisionId.ToString("D") }));
        Assert.Equal("E-DAT-001", traductor.Traducir(exDeleteDet).Codigo);

        var exDeleteCab = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "DELETE FROM cre_revision_cartera WHERE revision_cartera_id = @id;",
                new { id = revisionId.ToString("D") }));
        Assert.Equal("E-DAT-001", traductor.Traducir(exDeleteCab).Codigo);

        AssertCadenaIntegra(cn);

        // Verifica registro modular automático IModuloServicio sin tocar Program.cs / RegistroServicios.cs.
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        new ModuloAuditoriaInterna().RegistrarServicios(servicios, config);
        Assert.Contains(servicios, s => s.ServiceType == typeof(IRevisionCarteraRepositorio));
        Assert.Contains(servicios, s => s.ServiceType == typeof(ServicioRevisarCartera));
    }

    private ServicioRevisarCartera CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var sesion = new SesionActual();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioRevisarCartera(
            ejecutor,
            uow,
            new RevisionCarteraRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion,
            traductor);
    }

    private EscenarioBase SembrarEscenarioBaseSinCreditos()
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var (auditorUsuario, _) = SembrarUsuario(
            cn,
            tx,
            "1720000011",
            "auditor.cartera",
            IdRolAuditor,
            ServicioRevisarCartera.PermisoRevisarCartera);

        var (cajeroUsuario, _) = SembrarUsuario(
            cn,
            tx,
            "1720000022",
            "cajero.cartera",
            IdRolCajero,
            permiso: null);

        tx.Commit();
        return new EscenarioBase(auditorUsuario, cajeroUsuario);
    }

    private EscenarioConCreditos SembrarEscenarioConCreditos()
    {
        var baseEsc = SembrarEscenarioBaseSinCreditos();
        var (expConformeId, expObservadoId) = SembrarDosCreditosConExpedientes();
        return new EscenarioConCreditos(
            baseEsc.AuditorUsuario,
            baseEsc.CajeroUsuario,
            expConformeId,
            expObservadoId);
    }

    private (Guid ExpedienteConformeId, Guid ExpedienteObservadoId) SembrarDosCreditosConExpedientes()
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var provinciaId = "17";
        var cantonId = "1701";
        var parroquiaId = "170101";

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES (@provinciaId, 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES (@cantonId, @provinciaId, 'Quito');
            INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (@parroquiaId, @cantonId, 'Centro', 'URBANA');
            """,
            new { provinciaId, cantonId, parroquiaId },
            tx);

        var socioNormalPersonaId = SembrarPersonaBasica(cn, tx, "1730000002", "SocioRegular");
        var socioVinculadoPersonaId = SembrarPersonaBasica(cn, tx, "1730000003", "SocioVinculado");

        var socioNormalId = Guid.CreateVersion7();
        var socioVinculadoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioNormalId, @socioNormalPersonaId, 'SOC-001', '2024-01-10', 'ACTIVO', 0);

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioVinculadoId, @socioVinculadoPersonaId, 'SOC-002', '2024-01-10', 'ACTIVO', 1);
            """,
            new
            {
                socioNormalId = socioNormalId.ToString("D"),
                socioNormalPersonaId = socioNormalPersonaId.ToString("D"),
                socioVinculadoId = socioVinculadoId.ToString("D"),
                socioVinculadoPersonaId = socioVinculadoPersonaId.ToString("D"),
            },
            tx);

        var organoId = Guid.CreateVersion7();
        var sesionGobId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var dignatarioId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var nivelId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionGobId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-15T10:00:00.000Z', '2026-01-15T12:00:00.000Z', 5, 4, 1, 1);

            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionGobId, 'RES-2026-01', 'CREDITO', 'Aprueba manual y producto de crédito', 4, 0, 0, 0);

            INSERT INTO gob_dignatario (dignatario_id, organo_id, socio_id, cargo, calidad, posesion)
            VALUES (@dignatarioId, @organoId, @socioNormalId, 'PRESIDENTE', 'PRINCIPAL', '2026-01-15');

            INSERT INTO pla_manual_interno (manual_id, tipo)
            VALUES (@manualId, 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucionId, '2026-01-15');

            INSERT INTO cre_nivel_aprobacion (nivel_id, version_manual_id, monto_desde, monto_hasta, riesgo_max, organo_id, firmas_requeridas)
            VALUES (@nivelId, @versionManualId, 0, 5000000, 'MEDIO', @organoId, 1);

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, vigente_desde)
            VALUES (@productoId, 'CREDITO', 'CRE-ORD-01', 'Crédito Ordinario', 'EN_EVALUACION', '2026-01-15');

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoId, @segmentoId, 'Crédito Ordinario', 'FRANCES', 150000, 5000000, 36, 50000, 0, @resolucionId);
            """,
            new
            {
                organoId = organoId.ToString("D"),
                sesionGobId = sesionGobId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                dignatarioId = dignatarioId.ToString("D"),
                socioNormalId = socioNormalId.ToString("D"),
                manualId = manualId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                nivelId = nivelId.ToString("D"),
                productoId = productoId.ToString("D"),
                segmentoId = SegmentoConsumoId.ToString("D"),
            },
            tx);

        // Crédito 1: limpio, al día, expediente completo.
        var sol1Id = Guid.CreateVersion7();
        var cred1Id = Guid.CreateVersion7();
        var exp1Id = Guid.CreateVersion7();
        InsertarCreditoConExpediente(
            cn,
            tx,
            sol1Id,
            cred1Id,
            exp1Id,
            socioNormalId,
            productoId,
            versionManualId,
            resolucionId,
            parroquiaId,
            "OP-2026-0101",
            socioEsDignatario: 0,
            causalVinculacion: null,
            saldoCapital: 100_000,
            capitalVencido: 0,
            diasMora: 0,
            estadoCartera: "POR_VENCER",
            estadoExpediente: "COMPLETO");

        // Crédito 2: vinculado, con excepción, mora, conflicto de interés y expediente incompleto.
        var sol2Id = Guid.CreateVersion7();
        var cred2Id = Guid.CreateVersion7();
        var exp2Id = Guid.CreateVersion7();
        InsertarCreditoConExpediente(
            cn,
            tx,
            sol2Id,
            cred2Id,
            exp2Id,
            socioVinculadoId,
            productoId,
            versionManualId,
            resolucionId,
            parroquiaId,
            "OP-2026-0102",
            socioEsDignatario: 1,
            causalVinculacion: "DIGNATARIO",
            saldoCapital: 250_000,
            capitalVencido: 50_000,
            diasMora: 42,
            estadoCartera: "VENCIDA",
            estadoExpediente: "INCOMPLETO");

        cn.Execute(
            """
            INSERT INTO cre_excepcion_credito (excepcion_id, solicitud_id, politica_exceptuada, justificacion, resolucion_id)
            VALUES (@excepcionId, @solicitudId, 'Plazo máximo sin garante', 'Aprobado por excepción de comité.', @resolucionId);

            INSERT INTO cre_aprobacion_credito (aprobacion_credito_id, solicitud_id, nivel_id, dignatario_id, decision, resolucion_id, fecha, conflicto_interes)
            VALUES (@aprobacionId, @solicitudId, @nivelId, @dignatarioId, 'APRUEBA', @resolucionId, '2026-11-05T15:00:00.000Z', 1);
            """,
            new
            {
                excepcionId = Guid.CreateVersion7().ToString("D"),
                aprobacionId = Guid.CreateVersion7().ToString("D"),
                solicitudId = sol2Id.ToString("D"),
                nivelId = nivelId.ToString("D"),
                dignatarioId = dignatarioId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
            },
            tx);

        tx.Commit();
        return (exp1Id, exp2Id);
    }

    private static void InsertarCreditoConExpediente(
        SqliteConnection cn,
        SqliteTransaction tx,
        Guid solicitudId,
        Guid creditoId,
        Guid expedienteId,
        Guid socioId,
        Guid productoId,
        Guid versionManualId,
        Guid resolucionId,
        string parroquiaId,
        string numeroOperacion,
        int socioEsDignatario,
        string? causalVinculacion,
        long saldoCapital,
        long capitalVencido,
        long diasMora,
        string estadoCartera,
        string estadoExpediente)
    {
        cn.Execute(
            """
            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solicitudId, @socioId, @productoId, @versionManualId, @monto, 12,
                'Capital de trabajo', 50000, 1000000, @socioEsDignatario, @resolucionId, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, destino_financiero,
                actividad_destino, parroquia_destino_id, causal_vinculacion, clase_garantia,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                saldo_capital, capital_vencido, dias_mora, estado_cartera, estado
            ) VALUES (
                @creditoId, @numeroOperacion, @solicitudId, @socioId, @productoId, @monto, 12,
                'MENSUAL', 'NUEVA', 'NORMAL', 'CONSUMO', 'PRODUCTIVO',
                'COMERCIO', @parroquiaId, @causalVinculacion, 'GQ',
                '2026-11-10', '2027-11-10', 150000, 160000,
                @saldoCapital, @capitalVencido, @diasMora, @estadoCartera, 'VIGENTE'
            );

            INSERT INTO cre_expediente_credito (
                expediente_credito_id, solicitud_id, ubicacion_fisica, estado, fecha_cierre
            ) VALUES (
                @expedienteId, @solicitudId, 'ARCHIVO-CREDITO-01', @estadoExpediente, NULL
            );
            """,
            new
            {
                solicitudId = solicitudId.ToString("D"),
                creditoId = creditoId.ToString("D"),
                expedienteId = expedienteId.ToString("D"),
                socioId = socioId.ToString("D"),
                productoId = productoId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                parroquiaId,
                numeroOperacion,
                socioEsDignatario,
                causalVinculacion,
                monto = saldoCapital,
                saldoCapital,
                capitalVencido,
                diasMora,
                estadoCartera,
                estadoExpediente,
            },
            tx);
    }

    private static Guid SembrarPersonaBasica(
        SqliteConnection cn,
        SqliteTransaction tx,
        string identificacion,
        string nombres)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombres, 'Prueba', NULL,
                '1988-03-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'COMERCIANTE', 'COMERCIO', 180000, 0, '2026-11-01T08:00:00.000Z'
            );
            """,
            new { personaId = personaId.ToString("D"), identificacion, nombres },
            tx);
        return personaId;
    }

    private static (UsuarioSembrado Usuario, Guid PersonaId) SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string identificacion,
        string nombreUsuario,
        Guid rolId,
        string? permiso)
    {
        var personaId = SembrarPersonaBasica(cn, tx, identificacion, nombreUsuario);
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T09:00:00.000Z', '127.0.0.1', 'ESTACION-GERENCIA', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                nombre = nombreUsuario,
                rolId = rolId.ToString("D"),
                usuarioSistema = UsuarioSistema.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        if (!string.IsNullOrWhiteSpace(permiso))
        {
            cn.Execute(
                """
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolId, @permiso, 0);
                """,
                new { rolId = rolId.ToString("D"), permiso },
                tx);
        }

        return (new UsuarioSembrado(usuarioId, sesionId, nombreUsuario), personaId);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, IReadOnlyList<string> roles) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, roles);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record EscenarioBase(
        UsuarioSembrado AuditorUsuario,
        UsuarioSembrado CajeroUsuario);

    private sealed record EscenarioConCreditos(
        UsuarioSembrado AuditorUsuario,
        UsuarioSembrado CajeroUsuario,
        Guid ExpedienteConformeId,
        Guid ExpedienteObservadoId);
}
