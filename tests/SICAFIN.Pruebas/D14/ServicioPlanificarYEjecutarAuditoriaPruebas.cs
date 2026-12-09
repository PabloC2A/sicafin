using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.AuditoriaInterna;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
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
[Trait("Historia", "SCRUM-119")]
public sealed class ServicioPlanificarYEjecutarAuditoriaPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid ArticuloNormaSemilla = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");
    private static readonly Guid PoliticaRetencionBitacora = Guid.Parse("01920000-0000-7000-8000-0000000000b1");

    public ServicioPlanificarYEjecutarAuditoriaPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-119/CA-1")]
    [Trait("Criterio", "SCRUM-119/CA-5")]
    public async Task FlujoPrincipal_PlanificarAbrirRegistrarHallazgoYEmitirInforme_PersisteYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var archivoEvidenciaId = SembrarArchivoDigital("evidencia_arqueo_01.pdf", "EVIDENCIA");
        var archivoInformeId = SembrarArchivoDigital("informe_auditoria_2026.pdf", "INFORME");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioPlanificarYEjecutarAuditoria.RolAuditor]);

        var apertura = await servicio.AbrirAuditoria(
            new AbrirAuditoriaComando(
                Guid.CreateVersion7(),
                esc.AuditorId,
                PersonaAuditorId: null,
                TipoAuditor: null,
                RegistroCalificacionSeps: null,
                Auditoria.TipoInterna,
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 12, 31),
                PlanControlId: null,
                PlanAnio: 2026,
                PlanActividades: "Revisión de cartera, arqueo de caja y evaluación de controles internos."),
            ct);

        Assert.True(apertura.EsExito);
        Assert.NotNull(apertura.Valor.PlanControlId);
        Assert.Equal(Auditoria.TipoInterna, apertura.Valor.TipoAuditoria);

        var hallazgo = await servicio.RegistrarHallazgo(
            new RegistrarHallazgoComando(
                Guid.CreateVersion7(),
                apertura.Valor.AuditoriaId,
                "Falta de conciliación diaria de caja",
                "Se verificaron 3 días hábiles sin acta de arqueo firmada.",
                "SEPS-2025-0148 Art. 316 control interno de efectivo",
                ArticuloNormaSemilla,
                Hallazgo.RiesgoAlto,
                "Implementar arqueo diario obligatorio con doble firma.",
                archivoEvidenciaId),
            ct);

        Assert.True(hallazgo.EsExito);
        Assert.Equal(apertura.Valor.AuditoriaId, hallazgo.Valor.AuditoriaId);
        Assert.Equal(Hallazgo.RiesgoAlto, hallazgo.Valor.Riesgo);
        Assert.Equal(archivoEvidenciaId, hallazgo.Valor.EvidenciaArchivoId);

        var informe = await servicio.EmitirInformeAuditoria(
            new EmitirInformeAuditoriaComando(
                Guid.CreateVersion7(),
                apertura.Valor.AuditoriaId,
                new DateOnly(2026, 12, 31),
                Auditoria.OpinionConSalvedades,
                archivoInformeId),
            ct);

        Assert.True(informe.EsExito);
        Assert.Equal(Auditoria.OpinionConSalvedades, informe.Valor.Opinion);
        Assert.Equal(archivoInformeId, informe.Valor.ArchivoInformeId);

        // No admite nuevos hallazgos una vez emitido el informe.
        var hallazgoPosterior = await servicio.RegistrarHallazgo(
            new RegistrarHallazgoComando(
                Guid.CreateVersion7(),
                apertura.Valor.AuditoriaId,
                "Hallazgo tardío",
                "Condición posterior al cierre.",
                "SEPS-2025-0148",
                ArticuloNormaSemilla,
                Hallazgo.RiesgoBajo,
                "Recomendación tardía."),
            ct);

        Assert.True(hallazgoPosterior.EsFallo);
        Assert.Equal(Auditoria.CodigoErrorCerrada, hallazgoPosterior.Error.Codigo);

        // Consulta consolidada (también vía respuesta para servicio gRPC sin tipos de dominio).
        var consultaParaServicio = await servicio.ConsultarAuditoriaParaServicio(apertura.Valor.AuditoriaId, ct);
        Assert.True(consultaParaServicio.Exito);
        Assert.NotNull(consultaParaServicio.Datos);
        Assert.Equal(2026, consultaParaServicio.Datos.PlanAnio);
        Assert.Equal(Auditoria.OpinionConSalvedades, consultaParaServicio.Datos.Opinion);
        Assert.Single(consultaParaServicio.Datos.Hallazgos);
        Assert.Single(consultaParaServicio.Datos.Hallazgos[0].Evidencias);
        Assert.Equal(archivoEvidenciaId, consultaParaServicio.Datos.Hallazgos[0].Evidencias[0].ArchivoId);

        using var cn = AbrirConexion();
        AssertCadenaIntegra(cn);
        var eventosAuditoria = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla IN ('aud_plan_trabajo_control', 'aud_auditoria', 'aud_hallazgo', 'aud_evidencia');");
        Assert.True(eventosAuditoria >= 5);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-119/CA-2")]
    public async Task AuditorExterno_NoRegistradoORenovado_RegistraYActualizaCalificacionSeps()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var personaAuditorExternoId = SembrarPersona("1723456789", "Auditor Externo Calificado");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioPlanificarYEjecutarAuditoria.RolAuditor]);

        // Flujo 1a: auditor externo aún no registrado se registra durante la apertura o comando dedicado.
        var registroInicial = await servicio.RegistrarOActualizarAuditor(
            new RegistrarOActualizarAuditorComando(
                Guid.CreateVersion7(),
                personaAuditorExternoId,
                Auditor.TipoExterno,
                "SEPS-AE-2025-0100"),
            ct);

        Assert.True(registroInicial.EsExito);
        Assert.False(registroInicial.Valor.FueActualizado);
        Assert.Equal(Auditor.TipoExterno, registroInicial.Valor.Tipo);
        Assert.Equal("SEPS-AE-2025-0100", registroInicial.Valor.RegistroCalificacionSeps);

        // Renovación de calificación SEPS actualiza el mismo auditor sin duplicar fila.
        var renovacion = await servicio.RegistrarOActualizarAuditor(
            new RegistrarOActualizarAuditorComando(
                Guid.CreateVersion7(),
                personaAuditorExternoId,
                Auditor.TipoExterno,
                "SEPS-AE-2026-0999",
                registroInicial.Valor.AuditorId),
            ct);

        Assert.True(renovacion.EsExito);
        Assert.True(renovacion.Valor.FueActualizado);
        Assert.Equal(registroInicial.Valor.AuditorId, renovacion.Valor.AuditorId);
        Assert.Equal("SEPS-AE-2026-0999", renovacion.Valor.RegistroCalificacionSeps);

        using var cn = AbrirConexion();
        var filas = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_auditor WHERE persona_id = @personaId;",
            new { personaId = personaAuditorExternoId.ToString("D") });
        Assert.Equal(1L, filas);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-119/CA-3")]
    public async Task AbrirAuditoria_VerificacionIndependientePla_RegistraVerificacionVinculada()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioPlanificarYEjecutarAuditoria.RolAuditor]);

        var apertura = await servicio.AbrirAuditoria(
            new AbrirAuditoriaComando(
                Guid.CreateVersion7(),
                esc.AuditorId,
                PersonaAuditorId: null,
                TipoAuditor: null,
                RegistroCalificacionSeps: null,
                Auditoria.TipoExternaAnual,
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 12, 31),
                PlanControlId: null,
                PlanAnio: 2026,
                PlanActividades: "Verificación independiente del sistema de prevención de lavado de activos.",
                ResolucionId: null,
                EsVerificacionIndependientePla: true,
                VerificacionPlaAnio: 2026,
                VerificacionPlaConclusion: "Sistema PLA opera conforme a SEPS-2025-0174 con observaciones menores."),
            ct);

        Assert.True(apertura.EsExito);
        Assert.NotNull(apertura.Valor.VerificacionPlaId);
        Assert.Equal(2026, apertura.Valor.VerificacionPlaAnio);

        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(int Anio, string Conclusion)>(
            "SELECT anio, conclusion FROM aud_verificacion_independiente_pla WHERE auditoria_id = @auditoriaId;",
            new { auditoriaId = apertura.Valor.AuditoriaId.ToString("D") });
        Assert.Equal(2026, fila.Anio);
        Assert.Contains("SEPS-2025-0174", fila.Conclusion, StringComparison.Ordinal);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-119/CA-4")]
    public async Task ComandosRepetidos_MismoComandoId_DevuelveOriginalSinDuplicarYDetectaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioPlanificarYEjecutarAuditoria.RolAuditor]);

        var comandoId = Guid.CreateVersion7();
        var comando = new AbrirAuditoriaComando(
            comandoId,
            esc.AuditorId,
            PersonaAuditorId: null,
            TipoAuditor: null,
            RegistroCalificacionSeps: null,
            Auditoria.TipoArqueo,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            PlanControlId: null,
            PlanAnio: 2026,
            PlanActividades: "Arqueo sorpresivo de ventanillas.");

        var primero = await servicio.AbrirAuditoria(comando, ct);
        Assert.True(primero.EsExito);

        var reintento = await servicio.AbrirAuditoria(comando, ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(primero.Valor.AuditoriaId, reintento.Valor.AuditoriaId);
        Assert.Equal(primero.Valor.PlanControlId, reintento.Valor.PlanControlId);

        // Mismo ComandoId con carga distinta provoca conflicto de idempotencia.
        var conflicto = await servicio.AbrirAuditoria(comando with { TipoAuditoria = Auditoria.TipoInterna }, ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal(ServicioPlanificarYEjecutarAuditoria.CodigoErrorIdempotenciaConflicto, conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_auditoria;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_plan_trabajo_control;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-119/CA-1")]
    [Trait("Criterio", "SCRUM-119/CA-5")]
    public async Task IndependenciaDec103YDisparadoresInmutabilidad_RechazanViolaciones()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var servicio = CrearServicio();

        // Un usuario con rol operativo CAJERO no puede ejecutar auditorías ni ser registrado como auditor (DEC-103).
        using (EstablecerSesion(esc.CajeroUsuario, ["CAJERO"]))
        {
            var rechazoRol = await servicio.AbrirAuditoria(
                new AbrirAuditoriaComando(
                    Guid.CreateVersion7(),
                    esc.AuditorId,
                    PersonaAuditorId: null,
                    TipoAuditor: null,
                    RegistroCalificacionSeps: null,
                    Auditoria.TipoInterna,
                    new DateOnly(2026, 1, 1)),
                ct);
            Assert.True(rechazoRol.EsFallo);
            Assert.Equal(ServicioPlanificarYEjecutarAuditoria.CodigoErrorPermiso, rechazoRol.Error.Codigo);
        }

        using (EstablecerSesion(esc.AuditorUsuario, [ServicioPlanificarYEjecutarAuditoria.RolAuditor]))
        {
            var rechazoIndependencia = await servicio.RegistrarOActualizarAuditor(
                new RegistrarOActualizarAuditorComando(
                    Guid.CreateVersion7(),
                    esc.CajeroPersonaId,
                    Auditor.TipoInterno,
                    "SEPS-AI-2026-0001"),
                ct);
            Assert.True(rechazoIndependencia.EsFallo);
            Assert.Equal(Auditor.CodigoErrorIndependencia, rechazoIndependencia.Error.Codigo);

            var apertura = await servicio.AbrirAuditoria(
                new AbrirAuditoriaComando(
                    Guid.CreateVersion7(),
                    esc.AuditorId,
                    PersonaAuditorId: null,
                    TipoAuditor: null,
                    RegistroCalificacionSeps: null,
                    Auditoria.TipoInterna,
                    new DateOnly(2026, 1, 1)),
                ct);
            Assert.True(apertura.EsExito);

            // Verifica disparadores SQLite de protección (E-DAT-001 sin borrado, E-DAT-002 inmutable).
            using var cn = AbrirConexion();
            var traductor = new TraductorErrores();

            var exDelete = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    "DELETE FROM aud_auditoria WHERE auditoria_id = @id;",
                    new { id = apertura.Valor.AuditoriaId.ToString("D") }));
            Assert.Equal("E-DAT-001", traductor.Traducir(exDelete).Codigo);

            var exUpdate = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    "UPDATE aud_auditoria SET tipo = 'ARQUEO' WHERE auditoria_id = @id;",
                    new { id = apertura.Valor.AuditoriaId.ToString("D") }));
            Assert.Equal("E-DAT-002", traductor.Traducir(exUpdate).Codigo);

            AssertCadenaIntegra(cn);
        }

        // Verifica registro modular automático IModuloServicio sin tocar Program.cs / RegistroServicios.cs.
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        new ModuloAuditoriaInterna().RegistrarServicios(servicios, config);
        Assert.Contains(servicios, s => s.ServiceType == typeof(IAuditoriaInternaRepositorio));
        Assert.Contains(servicios, s => s.ServiceType == typeof(ServicioPlanificarYEjecutarAuditoria));
    }

    private ServicioPlanificarYEjecutarAuditoria CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var sesion = new SesionActual();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioPlanificarYEjecutarAuditoria(
            ejecutor,
            uow,
            new AuditoriaInternaRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion,
            traductor);
    }

    private EscenarioSembrado SembrarEscenario()
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var (auditorUsuario, auditorPersonaId) = SembrarUsuario(
            cn,
            tx,
            "1710000011",
            "auditor.d14",
            IdRolAuditor,
            ServicioPlanificarYEjecutarAuditoria.PermisoPlanificarYEjecutarAuditoria);

        var (cajeroUsuario, cajeroPersonaId) = SembrarUsuario(
            cn,
            tx,
            "1710000022",
            "cajero.d14",
            IdRolCajero,
            permiso: null);

        var auditorId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO aud_auditor (auditor_id, persona_id, tipo, registro_calificacion_seps)
            VALUES (@auditorId, @personaId, 'INTERNO', 'SEPS-AI-2026-0042');
            """,
            new
            {
                auditorId = auditorId.ToString("D"),
                personaId = auditorPersonaId.ToString("D"),
            },
            tx);

        tx.Commit();
        return new EscenarioSembrado(auditorUsuario, auditorPersonaId, auditorId, cajeroUsuario, cajeroPersonaId);
    }

    private Guid SembrarPersona(string identificacion, string nombres)
    {
        var personaId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombres, 'Calificado', NULL,
                '1985-05-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'INDEPENDIENTE', 'AUDITORIA', 250000, 0, '2026-11-26T08:00:00.000Z'
            );
            """,
            new { personaId = personaId.ToString("D"), identificacion, nombres });
        return personaId;
    }

    private Guid SembrarArchivoDigital(string nombre, string tipoDocumental)
    {
        var archivoId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_en, registrado_por, politica_retencion_id, conservar_hasta
            ) VALUES (
                @archivoId, @nombre, @tipoDocumental, 'CONFIDENCIAL',
                '0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef',
                1024, '2026-11-26T09:00:00.000Z', @usuarioSistema, @politicaId, '2041-11-26'
            );
            """,
            new
            {
                archivoId = archivoId.ToString("D"),
                nombre,
                tipoDocumental,
                usuarioSistema = UsuarioSistema.ToString("D"),
                politicaId = PoliticaRetencionBitacora.ToString("D"),
            });
        return archivoId;
    }

    private static (UsuarioSembrado Usuario, Guid PersonaId) SembrarUsuario(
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
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba', NULL,
                '1990-02-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );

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
                identificacion,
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

    private sealed record EscenarioSembrado(
        UsuarioSembrado AuditorUsuario,
        Guid AuditorPersonaId,
        Guid AuditorId,
        UsuarioSembrado CajeroUsuario,
        Guid CajeroPersonaId);
}
