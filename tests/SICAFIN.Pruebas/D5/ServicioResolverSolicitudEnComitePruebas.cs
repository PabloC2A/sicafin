using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.D5;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D5;

[Trait("Historia", "SCRUM-70")]
public sealed class ServicioResolverSolicitudEnComitePruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficialCredito = Guid.Parse("9798af13-7c10-5ba2-8dc0-92c718ff0a8b");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-1")]
    [Trait("Criterio", "SCRUM-70/CA-5")]
    public async Task FlujoPrincipal_VotosFavorablesSuficientes_ApruebaSolicitudConResolucionVotosYBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true, sobreendeudado: false);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var presentacion = await servicio.PresentarAComiteParaServicio(escenario.SolicitudId, ct);
        Assert.True(presentacion.Exito, presentacion.Error?.Mensaje);
        var presDto = Assert.IsType<PresentacionComiteDto>(presentacion.Datos);
        Assert.Equal(escenario.NivelId, presDto.NivelId);
        Assert.Equal(escenario.OrganoComiteId, presDto.OrganoId);
        Assert.Equal(2, presDto.FirmasRequeridas);
        Assert.True(presDto.ExpedienteCompleto);

        var comando = new ResolverSolicitudEnComiteComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.SesionComiteId,
            "RES-COM-2026-001",
            "Se aprueba la solicitud de crédito conforme análisis de capacidad de pago.",
            [
                new VotoComiteEntrada(escenario.Vocal1Id, "APRUEBA"),
                new VotoComiteEntrada(escenario.Vocal2Id, "APRUEBA"),
                new VotoComiteEntrada(escenario.Vocal3Id, "NIEGA"),
            ]);

        var respuesta = await servicio.ResolverParaServicio(comando, ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);

        var dto = Assert.IsType<ResolucionSolicitudComiteDto>(respuesta.Datos);
        Assert.Equal("APROBADA", dto.EstadoSolicitud);
        Assert.Equal(2, dto.FirmasRequeridas);
        Assert.Equal(2, dto.VotosFavor);
        Assert.Equal(1, dto.VotosContra);
        Assert.Equal(3, dto.VotosRegistrados.Count);
        Assert.Null(dto.ExcepcionRegistrada);
        Assert.Contains("APROBADA", dto.NotificacionSocio, StringComparison.Ordinal);

        using var cn = AbrirConexion();
        Assert.Equal("APROBADA", cn.QuerySingle<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Equal(dto.ResolucionId.ToString("D"), cn.QuerySingle<string>(
            "SELECT resolucion_id FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM gob_resolucion_organo WHERE resolucion_id = @id AND materia = 'CREDITO';",
            new { id = dto.ResolucionId.ToString("D") }));
        Assert.Equal(3L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_aprobacion_credito WHERE solicitud_id = @id AND conflicto_interes = 0;",
            new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-1")]
    [Trait("Criterio", "SCRUM-70/CA-5")]
    public async Task FlujoPrincipal_VotosFavorablesInsuficientes_NiegaSolicitudConMotivoYResolucion()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true, sobreendeudado: false);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = new ResolverSolicitudEnComiteComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.SesionComiteId,
            "RES-COM-2026-002",
            "Se niega la solicitud de crédito por riesgo sectorial.",
            [
                new VotoComiteEntrada(escenario.Vocal1Id, "APRUEBA"),
                new VotoComiteEntrada(escenario.Vocal2Id, "NIEGA"),
                new VotoComiteEntrada(escenario.Vocal3Id, "NIEGA"),
            ],
            MotivoNegacion: "No alcanza las firmas favorables requeridas por deterioro de actividad económica.");

        var respuesta = await servicio.ResolverParaServicio(comando, ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);

        var dto = Assert.IsType<ResolucionSolicitudComiteDto>(respuesta.Datos);
        Assert.Equal("NEGADA", dto.EstadoSolicitud);
        Assert.Equal(1, dto.VotosFavor);
        Assert.Equal(2, dto.VotosContra);
        Assert.Equal("No alcanza las firmas favorables requeridas por deterioro de actividad económica.", dto.MotivoNegacion);
        Assert.Contains("NEGADA", dto.NotificacionSocio, StringComparison.Ordinal);

        using var cn = AbrirConexion();
        Assert.Equal("NEGADA", cn.QuerySingle<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-1")]
    public async Task VocalConConflictoDeInteres_RechazaVotoSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true, sobreendeudado: false);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = new ResolverSolicitudEnComiteComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.SesionComiteId,
            "RES-COM-2026-003",
            "Intento con vocal en conflicto de interés.",
            [
                new VotoComiteEntrada(escenario.Vocal1Id, "APRUEBA", ConflictoInteres: true),
                new VotoComiteEntrada(escenario.Vocal2Id, "APRUEBA"),
            ]);

        var respuesta = await servicio.ResolverParaServicio(comando, ct);
        VerificarRechazo(respuesta, "E-CRE-CONFLICTO-INTERES");

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_aprobacion_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Equal("EN_ANALISIS", cn.QuerySingle<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-2")]
    public async Task ExpedienteIncompleto_NoPresentaNiResuelveSolicitud()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: false, sobreendeudado: false);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var presentacion = await servicio.PresentarAComiteParaServicio(escenario.SolicitudId, ct);
        VerificarRechazo(presentacion, "E-CRE-EXPEDIENTE-INCOMPLETO");

        var comando = new ResolverSolicitudEnComiteComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.SesionComiteId,
            "RES-COM-2026-004",
            "Intento con expediente incompleto.",
            [
                new VotoComiteEntrada(escenario.Vocal1Id, "APRUEBA"),
                new VotoComiteEntrada(escenario.Vocal2Id, "APRUEBA"),
            ]);

        var resolucion = await servicio.ResolverParaServicio(comando, ct);
        VerificarRechazo(resolucion, "E-CRE-EXPEDIENTE-INCOMPLETO");

        using var cn = AbrirConexion();
        Assert.Equal("EN_ANALISIS", cn.QuerySingle<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-3")]
    [Trait("Criterio", "SCRUM-70/CA-5")]
    public async Task SocioSobreendeudado_ExigeExcepcionJustificadaYLaRegistraAlAprobar()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true, sobreendeudado: true);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var sinExcepcion = new ResolverSolicitudEnComiteComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.SesionComiteId,
            "RES-COM-2026-005",
            "Intento de aprobación sin excepción.",
            [
                new VotoComiteEntrada(escenario.Vocal1Id, "APRUEBA"),
                new VotoComiteEntrada(escenario.Vocal2Id, "APRUEBA"),
            ]);

        var rechazo = await servicio.ResolverParaServicio(sinExcepcion, ct);
        VerificarRechazo(rechazo, "E-CRE-EXCEPCION-REQUERIDA");

        var conExcepcion = sinExcepcion with
        {
            ComandoId = Guid.CreateVersion7(),
            ExcepcionSobreendeudamiento = new ExcepcionSobreendeudamientoEntrada(
                "El socio acredita ingresos estacionales documentados y garantía personal solidaria.",
                "RATIO_MAX_ENDEUDAMIENTO"),
        };

        var aprobacion = await servicio.ResolverParaServicio(conExcepcion, ct);
        Assert.True(aprobacion.Exito, aprobacion.Error?.Mensaje);

        var dto = Assert.IsType<ResolucionSolicitudComiteDto>(aprobacion.Datos);
        Assert.Equal("APROBADA", dto.EstadoSolicitud);
        Assert.NotNull(dto.ExcepcionRegistrada);
        Assert.Equal("RATIO_MAX_ENDEUDAMIENTO", dto.ExcepcionRegistrada.PoliticaExceptuada);
        Assert.Equal(escenario.OficialCredito.Id, dto.ExcepcionRegistrada.AprobadoPor);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_excepcion_credito WHERE solicitud_id = @id AND resolucion_id = @resId;",
            new { id = escenario.SolicitudId.ToString("D"), resId = dto.ResolucionId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-4")]
    public async Task ComandoRepetido_DevuelveResultadoOriginalSinDuplicarYRechazaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true, sobreendeudado: false);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = new ResolverSolicitudEnComiteComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.SesionComiteId,
            "RES-COM-2026-006",
            "Aprobación idempotente en comité.",
            [
                new VotoComiteEntrada(escenario.Vocal1Id, "APRUEBA"),
                new VotoComiteEntrada(escenario.Vocal2Id, "CONDICIONA"),
            ]);

        var primera = await servicio.ResolverParaServicio(comando, ct);
        Assert.True(primera.Exito, primera.Error?.Mensaje);

        var segunda = await servicio.ResolverParaServicio(comando, ct);
        Assert.True(segunda.Exito, segunda.Error?.Mensaje);
        Assert.Equal(primera.Datos!.ResolucionId, segunda.Datos!.ResolucionId);
        Assert.Equal(primera.Datos.VotosRegistrados.Count, segunda.Datos.VotosRegistrados.Count);

        var conflicto = await servicio.ResolverParaServicio(
            comando with { NumeroResolucion = "RES-COM-2026-999" },
            ct);
        VerificarRechazo(conflicto, "E-COM-IDEMPOTENCIA-CONFLICTO");

        using var cn = AbrirConexion();
        Assert.Equal(2L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_aprobacion_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-5")]
    public async Task SeguridadRbacYDisparadores_RechazaAuditorSinPermisoYProtegeInmutabilidad()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(expedienteCompleto: true, sobreendeudado: false);
        var servicio = CrearServicio();

        using (Establecer(escenario.Auditor))
        {
            var respAuditor = await servicio.PresentarAComiteParaServicio(escenario.SolicitudId, ct);
            VerificarRechazo(respAuditor, "E-SEG-AUDITOR-SOLO-LECTURA");
        }

        using (Establecer(escenario.Cajero))
        {
            var respCajero = await servicio.PresentarAComiteParaServicio(escenario.SolicitudId, ct);
            VerificarRechazo(respCajero, "E-SEG-PERMISO-DENEGADO");
        }

        using (Establecer(escenario.OficialCredito))
        {
            var res = await servicio.ResolverParaServicio(
                new ResolverSolicitudEnComiteComando(
                    Guid.CreateVersion7(),
                    escenario.SolicitudId,
                    escenario.SesionComiteId,
                    "RES-COM-2026-007",
                    "Aprobación para verificar disparadores.",
                    [
                        new VotoComiteEntrada(escenario.Vocal1Id, "APRUEBA"),
                        new VotoComiteEntrada(escenario.Vocal2Id, "APRUEBA"),
                    ]),
                ct);
            Assert.True(res.Exito, res.Error?.Mensaje);
        }

        using var cn = AbrirConexion();
        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM cre_aprobacion_credito WHERE solicitud_id = @id;", new { id = escenario.SolicitudId.ToString("D") }));
        Assert.Contains("E-DAT-001", exDelete.Message, StringComparison.Ordinal);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Unitaria")]
    [Trait("Criterio", "SCRUM-70/CA-1")]
    public void Dominio_NivelPara_SeleccionaNivelCorrectoYRechazaConflictoInteres()
    {
        var manualId = Guid.CreateVersion7();
        var versionId = Guid.CreateVersion7();
        var organoComite = Guid.CreateVersion7();
        var organoDirectivo = Guid.CreateVersion7();

        var nivelComite = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            versionId,
            Dinero.DeCentavos(100),
            Dinero.DeCentavos(500_000),
            NivelRiesgoAprobacion.Medio,
            organoComite,
            2,
            AhoraBaseUtc).Valor;

        var nivelDirectivo = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            versionId,
            Dinero.DeCentavos(100),
            Dinero.DeCentavos(2_000_000),
            NivelRiesgoAprobacion.Alto,
            organoDirectivo,
            3,
            AhoraBaseUtc).Valor;

        var version = VersionManualCredito.Crear(
            versionId,
            manualId,
            1,
            Guid.CreateVersion7(),
            new DateOnly(2026, 1, 1),
            [nivelComite, nivelDirectivo]).Valor;

        var manual = ManualCredito.Rehidratar(manualId, ManualCredito.TipoCredito, [version]);

        var resBajo = manual.NivelPara(Dinero.DeCentavos(200_000), NivelRiesgoAprobacion.Bajo, versionManualId: versionId);
        Assert.True(resBajo.EsExito);
        Assert.Equal(nivelComite.NivelId, resBajo.Valor.NivelId);

        var resAlto = manual.NivelPara(Dinero.DeCentavos(200_000), NivelRiesgoAprobacion.Alto, versionManualId: versionId);
        Assert.True(resAlto.EsExito);
        Assert.Equal(nivelDirectivo.NivelId, resAlto.Valor.NivelId);

        var votoConflicto = AprobacionCredito.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            nivelComite.NivelId,
            Guid.CreateVersion7(),
            DecisionVotoComite.Aprueba,
            AhoraBaseUtc,
            conflictoInteres: true);
        Assert.True(votoConflicto.EsFallo);
        Assert.Equal("E-CRE-CONFLICTO-INTERES", votoConflicto.Error.Codigo);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-70/CA-1")]
    public void ModuloCredito_RegistraServicioResolverSolicitudEnComiteEnDi()
    {
        var servicios = new ServiceCollection();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Clave"] = string.Empty,
            })
            .Build();

        servicios.AddSingleton(fabrica);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton<ITraductorErrores, TraductorErrores>();
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        servicios.AddSingleton<ConsultaSql>();
        servicios.AddSingleton<ISesion, SesionActual>();
        new ModuloCredito().RegistrarServicios(servicios, config);

        using var provider = servicios.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioResolverSolicitudEnComite>();
        Assert.NotNull(servicio);
    }

    private ServicioResolverSolicitudEnComite CrearServicio()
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
        var docRepo = new DocumentoCreditoRepositorio();

        return new ServicioResolverSolicitudEnComite(
            ejecutor,
            uow,
            new SolicitudCreditoRepositorio(),
            new ExpedienteCreditoRepositorio(docRepo),
            new AnalisisCreditoRepositorio(),
            new ProductoCreditoRepositorio(),
            new ManualCreditoRepositorio(),
            new SesionRepositorio(),
            new ResolucionComiteRepositorio(),
            new ParametrosVigentes(consultas),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            reloj);
    }

    private EscenarioD54 PrepararEscenario(bool expedienteCompleto, bool sobreendeudado)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var oficial = SembrarUsuario(cn, tx, "oficial.d54", "1765000101", IdRolOficialCredito, "OFICIAL_CREDITO");
        var auditor = SembrarUsuario(cn, tx, "auditor.d54", "1765000102", IdRolAuditor, "AUDITOR");
        var cajero = SembrarUsuario(cn, tx, "cajero.d54", "1765000103", IdRolCajero, "CAJERO");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new
            {
                rol = IdRolOficialCredito.ToString("D"),
                permiso = ServicioResolverSolicitudEnComite.PermisoResolverSolicitudEnComite,
            },
            tx);

        var organoDirectivoId = Guid.CreateVersion7();
        var sesionDirectivoId = Guid.CreateVersion7();
        var resolucionManualId = Guid.CreateVersion7();
        var organoComiteId = Guid.CreateVersion7();
        var sesionComiteId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var nivelId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var expedienteId = Guid.CreateVersion7();
        var analisisId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoDirectivoId, 'DIRECTIVO', 0, 'SOCIOS'),
                   (@organoComiteId, 'COMITE_CREDITO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionDirectivoId, @organoDirectivoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1),
                   (@sesionComiteId, @organoComiteId, 'ORDINARIA', 'PRESENCIAL', '2026-11-26T14:00:00.000Z', 3, 3, 1, 1);

            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionManualId, @sesionDirectivoId, 'RES-MAN-D54-001', 'REGLAMENTO', 'Aprueba manual de crédito D5.4', 5, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo)
            VALUES (@manualId, 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucionManualId, '2026-01-05');

            INSERT INTO cre_nivel_aprobacion (nivel_id, version_manual_id, monto_desde, monto_hasta, riesgo_max, organo_id, firmas_requeridas, registrado_en)
            VALUES (@nivelId, @versionManualId, 100, 1000000, 'ALTO', @organoComiteId, 2, '2026-01-05T10:05:00.000Z');

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoId, 'CREDITO', 'CRED-D54-001', 'Crédito Consumo D54', 'EN_EVALUACION', 0, @resolucionManualId, '2026-01-05');

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoId, @segmentoId, 'Crédito Consumo D54', 'FRANCES', 150000, 1000000, 36, 0, 0, @resolucionManualId);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', '1775000101', 'María', 'Quispe',
                '1989-04-12', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 120000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaSocioId, 'SOC-D54-001', '2024-01-15', 'ACTIVO', 0);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, estado
            ) VALUES (
                @solicitudId, @socioId, @productoId, @versionManualId, 200000, 12,
                'Capital de trabajo agrícola', 70000, 15000, 0, 'EN_ANALISIS'
            );

            INSERT INTO cre_expediente_credito (expediente_credito_id, solicitud_id, ubicacion_fisica, estado, fecha_cierre)
            VALUES (@expedienteId, @solicitudId, 'Archivador Crédito D54', @estadoExpediente, @fechaCierre);

            INSERT INTO cre_analisis_credito (
                analisis_id, solicitud_id, ingresos, gastos, capacidad_pago, cuota_propuesta,
                ratio_endeudamiento, sobreendeudado,
                puntaje_caracter, puntaje_capacidad, puntaje_capital, puntaje_colateral, puntaje_condiciones,
                recomendacion, analista_id
            ) VALUES (
                @analisisId, @solicitudId, 120000, 40000, @capacidad, 18052,
                @ratio, @sobreendeudado,
                82, 80, 78, 80, 80,
                @recomendacion, @analistaId
            );
            """,
            new
            {
                organoDirectivoId = organoDirectivoId.ToString("D"),
                organoComiteId = organoComiteId.ToString("D"),
                sesionDirectivoId = sesionDirectivoId.ToString("D"),
                sesionComiteId = sesionComiteId.ToString("D"),
                resolucionManualId = resolucionManualId.ToString("D"),
                manualId = manualId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                nivelId = nivelId.ToString("D"),
                productoId = productoId.ToString("D"),
                segmentoId = IdSegmentoConsumo.ToString("D"),
                personaSocioId = personaSocioId.ToString("D"),
                socioId = socioId.ToString("D"),
                solicitudId = solicitudId.ToString("D"),
                expedienteId = expedienteId.ToString("D"),
                estadoExpediente = expedienteCompleto ? "COMPLETO" : "INCOMPLETO",
                fechaCierre = expedienteCompleto ? "2026-11-26" : null,
                analisisId = analisisId.ToString("D"),
                capacidad = sobreendeudado ? 15_000L : 70_000L,
                ratio = sobreendeudado ? 692_100L : 233_767L,
                sobreendeudado = sobreendeudado ? 1 : 0,
                recomendacion = sobreendeudado ? "NEGAR" : "APROBAR",
                analistaId = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);

        var vocal1Id = SembrarVocalComite(cn, tx, organoComiteId, "1775000201", "SOC-VOC-1", "PRESIDENTE");
        var vocal2Id = SembrarVocalComite(cn, tx, organoComiteId, "1775000202", "SOC-VOC-2", "VOCAL");
        var vocal3Id = SembrarVocalComite(cn, tx, organoComiteId, "1775000203", "SOC-VOC-3", "SECRETARIO");

        tx.Commit();
        return new EscenarioD54(
            oficial,
            auditor,
            cajero,
            solicitudId,
            organoComiteId,
            sesionComiteId,
            nivelId,
            vocal1Id,
            vocal2Id,
            vocal3Id);
    }

    private static Guid SembrarVocalComite(
        SqliteConnection cn,
        SqliteTransaction tx,
        Guid organoComiteId,
        string identificacion,
        string numeroSocio,
        string cargo)
    {
        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var dignatarioId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @numeroSocio, 'Vocal',
                '1985-03-10', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 130000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, @numeroSocio, '2023-01-10', 'ACTIVO', 0);

            INSERT INTO gob_dignatario (dignatario_id, organo_id, socio_id, cargo, calidad, posesion, cese)
            VALUES (@dignatarioId, @organoId, @socioId, @cargo, 'PRINCIPAL', '2025-01-15', NULL);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                numeroSocio,
                socioId = socioId.ToString("D"),
                dignatarioId = dignatarioId.ToString("D"),
                organoId = organoComiteId.ToString("D"),
                cargo,
            },
            tx);

        return dignatarioId;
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
                @personaId, 'N', 'C', @identificacion, @nombre, 'Usuario',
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
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D5.4', 'EXITO', @huella);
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

    private sealed record EscenarioD54(
        UsuarioPrueba OficialCredito,
        UsuarioPrueba Auditor,
        UsuarioPrueba Cajero,
        Guid SolicitudId,
        Guid OrganoComiteId,
        Guid SesionComiteId,
        Guid NivelId,
        Guid Vocal1Id,
        Guid Vocal2Id,
        Guid Vocal3Id);
}
