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
[Trait("Historia", "SCRUM-120")]
public sealed class ServicioSeguirPlanDeAccionPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid ArticuloNormaSemilla = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");
    private static readonly Guid PoliticaRetencionBitacora = Guid.Parse("01920000-0000-7000-8000-0000000000b1");

    public ServicioSeguirPlanDeAccionPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-120/CA-1")]
    [Trait("Criterio", "SCRUM-120/CA-3")]
    public async Task FlujoPrincipal_ComprometerYSeguirHastaCierreConEvidencia_ActualizaEstadoYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var archivoDescargoId = SembrarArchivoDigital("descargo_arqueo_01.pdf", "EVIDENCIA");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioSeguirPlanDeAccion.RolAuditor]);

        var compromiso = await servicio.ComprometerAccion(
            new ComprometerPlanAccionComando(
                Guid.CreateVersion7(),
                esc.HallazgoId,
                "Implementar acta diaria de arqueo con doble firma de cajero y tesorero.",
                esc.ResponsableUsuario.UsuarioId,
                new DateOnly(2026, 12, 15)),
            ct);

        Assert.True(compromiso.EsExito);
        Assert.Equal(PlanAccion.EstadoPendiente, compromiso.Valor.Estado);
        Assert.Equal(esc.HallazgoId, compromiso.Valor.HallazgoId);

        var sinAvance = await servicio.Seguir(
            new RegistrarSeguimientoPlanAccionComando(
                Guid.CreateVersion7(),
                compromiso.Valor.PlanAccionId,
                new DateOnly(2026, 12, 5),
                SeguimientoPlanAccion.AvanceSinAvance),
            ct);

        Assert.True(sinAvance.EsExito);
        Assert.Equal(PlanAccion.EstadoPendiente, sinAvance.Valor.EstadoPlan);

        var parcial = await servicio.Seguir(
            new RegistrarSeguimientoPlanAccionComando(
                Guid.CreateVersion7(),
                compromiso.Valor.PlanAccionId,
                new DateOnly(2026, 12, 10),
                SeguimientoPlanAccion.AvanceParcial),
            ct);

        Assert.True(parcial.EsExito);
        Assert.Equal(PlanAccion.EstadoEnCurso, parcial.Valor.EstadoPlan);

        var cierre = await servicio.Seguir(
            new RegistrarSeguimientoPlanAccionComando(
                Guid.CreateVersion7(),
                compromiso.Valor.PlanAccionId,
                new DateOnly(2026, 12, 14),
                SeguimientoPlanAccion.AvanceCumplido,
                archivoDescargoId),
            ct);

        Assert.True(cierre.EsExito);
        Assert.Equal(PlanAccion.EstadoCumplido, cierre.Valor.EstadoPlan);
        Assert.Equal(esc.AuditorUsuario.UsuarioId, cierre.Valor.VerificadoPor);
        Assert.Equal(archivoDescargoId, cierre.Valor.EvidenciaArchivoId);
        Assert.NotNull(cierre.Valor.EvidenciaId);

        var seguimientoPosterior = await servicio.Seguir(
            new RegistrarSeguimientoPlanAccionComando(
                Guid.CreateVersion7(),
                compromiso.Valor.PlanAccionId,
                new DateOnly(2026, 12, 20),
                SeguimientoPlanAccion.AvanceParcial),
            ct);

        Assert.True(seguimientoPosterior.EsFallo);
        Assert.Equal(PlanAccion.CodigoErrorTransicion, seguimientoPosterior.Error.Codigo);

        var consulta = await servicio.ConsultarPlanAccionParaServicio(compromiso.Valor.PlanAccionId, ct);
        Assert.True(consulta.Exito);
        Assert.NotNull(consulta.Datos);
        Assert.Equal(PlanAccion.EstadoCumplido, consulta.Datos.Estado);
        Assert.Equal(3, consulta.Datos.Seguimientos.Count);
        Assert.Single(consulta.Datos.Evidencias);
        Assert.Equal(archivoDescargoId, consulta.Datos.Evidencias[0].ArchivoId);

        using var cn = AbrirConexion();
        AssertCadenaIntegra(cn);
        var eventos = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla IN ('aud_plan_accion', 'aud_seguimiento', 'aud_evidencia');");
        Assert.True(eventos >= 7);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-120/CA-2")]
    [Trait("Criterio", "SCRUM-120/CA-3")]
    public async Task ComandosRepetidos_MismoComandoId_DevuelveOriginalSinDuplicarYDetectaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioSeguirPlanDeAccion.RolAuditor]);

        var comandoPlanId = Guid.CreateVersion7();
        var cmdPlan = new ComprometerPlanAccionComando(
            comandoPlanId,
            esc.HallazgoId,
            "Conciliar saldos de caja mensualmente.",
            esc.ResponsableUsuario.UsuarioId,
            new DateOnly(2026, 12, 20));

        var plan1 = await servicio.ComprometerAccion(cmdPlan, ct);
        Assert.True(plan1.EsExito);

        var plan2 = await servicio.ComprometerAccion(cmdPlan, ct);
        Assert.True(plan2.EsExito);
        Assert.Equal(plan1.Valor.PlanAccionId, plan2.Valor.PlanAccionId);

        var conflictoPlan = await servicio.ComprometerAccion(
            cmdPlan with { Accion = "Otra acción distinta." },
            ct);
        Assert.True(conflictoPlan.EsFallo);
        Assert.Equal(ServicioSeguirPlanDeAccion.CodigoErrorIdempotenciaConflicto, conflictoPlan.Error.Codigo);

        var comandoSegId = Guid.CreateVersion7();
        var cmdSeg = new RegistrarSeguimientoPlanAccionComando(
            comandoSegId,
            plan1.Valor.PlanAccionId,
            new DateOnly(2026, 12, 12),
            SeguimientoPlanAccion.AvanceParcial);

        var seg1 = await servicio.SeguirParaServicio(cmdSeg, ct);
        Assert.True(seg1.Exito);
        Assert.NotNull(seg1.Datos);

        var seg2 = await servicio.SeguirParaServicio(cmdSeg, ct);
        Assert.True(seg2.Exito);
        Assert.NotNull(seg2.Datos);
        Assert.Equal(seg1.Datos.SeguimientoId, seg2.Datos.SeguimientoId);

        var conflictoSeg = await servicio.Seguir(
            cmdSeg with { Avance = SeguimientoPlanAccion.AvanceCumplido },
            ct);
        Assert.True(conflictoSeg.EsFallo);
        Assert.Equal(ServicioSeguirPlanDeAccion.CodigoErrorIdempotenciaConflicto, conflictoSeg.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_plan_accion;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_seguimiento;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-120/CA-1")]
    [Trait("Criterio", "SCRUM-120/CA-3")]
    public async Task IndependenciaDec103ReglasDominioYDisparadores_RechazanViolaciones()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var servicio = CrearServicio();

        // Reglas de dominio sin base: cierre requiere verificador distinto al responsable.
        var planDominio = PlanAccion.Crear(
            esc.HallazgoId,
            "Depurar auxiliares contables.",
            esc.ResponsableUsuario.UsuarioId,
            new DateOnly(2026, 12, 30));
        Assert.True(planDominio.EsExito);

        var cierreSinVerificador = planDominio.Valor.Seguir(
            new DateOnly(2026, 12, 20),
            SeguimientoPlanAccion.AvanceCumplido,
            verificadoPor: null);
        Assert.True(cierreSinVerificador.EsFallo);
        Assert.Equal(PlanAccion.CodigoErrorIndependencia, cierreSinVerificador.Error.Codigo);

        // Usuario operativo sin rol AUDITOR no puede registrar compromisos ni seguimientos (DEC-103).
        using (EstablecerSesion(esc.ResponsableUsuario, ["CAJERO"]))
        {
            var rechazoRol = await servicio.ComprometerAccion(
                new ComprometerPlanAccionComando(
                    Guid.CreateVersion7(),
                    esc.HallazgoId,
                    "Acción sin autorización",
                    esc.ResponsableUsuario.UsuarioId),
                ct);
            Assert.True(rechazoRol.EsFallo);
            Assert.Equal(ServicioSeguirPlanDeAccion.CodigoErrorPermiso, rechazoRol.Error.Codigo);
        }

        // Auditor que figura como responsable no puede verificar ni cerrar su propio plan (DEC-103).
        using (EstablecerSesion(esc.AuditorUsuario, [ServicioSeguirPlanDeAccion.RolAuditor]))
        {
            var autoPlan = await servicio.ComprometerAccion(
                new ComprometerPlanAccionComando(
                    Guid.CreateVersion7(),
                    esc.HallazgoId,
                    "Plan con auto-responsable para validar independencia.",
                    esc.AuditorUsuario.UsuarioId),
                ct);
            Assert.True(autoPlan.EsExito);

            var autoCierre = await servicio.Seguir(
                new RegistrarSeguimientoPlanAccionComando(
                    Guid.CreateVersion7(),
                    autoPlan.Valor.PlanAccionId,
                    new DateOnly(2026, 12, 18),
                    SeguimientoPlanAccion.AvanceCumplido),
                ct);
            Assert.True(autoCierre.EsFallo);
            Assert.Equal(PlanAccion.CodigoErrorIndependencia, autoCierre.Error.Codigo);

            // Plan válido con seguimiento para probar disparadores SQLite.
            var planValido = await servicio.ComprometerAccion(
                new ComprometerPlanAccionComando(
                    Guid.CreateVersion7(),
                    esc.HallazgoId,
                    "Actualizar manual de arqueos.",
                    esc.ResponsableUsuario.UsuarioId),
                ct);
            Assert.True(planValido.EsExito);

            var segValido = await servicio.Seguir(
                new RegistrarSeguimientoPlanAccionComando(
                    Guid.CreateVersion7(),
                    planValido.Valor.PlanAccionId,
                    new DateOnly(2026, 12, 19),
                    SeguimientoPlanAccion.AvanceParcial),
                ct);
            Assert.True(segValido.EsExito);

            using var cn = AbrirConexion();
            var traductor = new TraductorErrores();

            var exDelete = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    "DELETE FROM aud_seguimiento WHERE seguimiento_id = @id;",
                    new { id = segValido.Valor.SeguimientoId.ToString("D") }));
            Assert.Equal("E-DAT-001", traductor.Traducir(exDelete).Codigo);

            var exUpdate = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    "UPDATE aud_seguimiento SET avance = 'CUMPLIDO' WHERE seguimiento_id = @id;",
                    new { id = segValido.Valor.SeguimientoId.ToString("D") }));
            Assert.Equal("E-DAT-002", traductor.Traducir(exUpdate).Codigo);

            var exActor = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    """
                    INSERT INTO aud_seguimiento (seguimiento_id, plan_accion_id, fecha, avance, verificado_por)
                    VALUES (@seguimientoId, @planId, '2026-12-20', 'PARCIAL', @otroActor);
                    """,
                    new
                    {
                        seguimientoId = Guid.CreateVersion7().ToString("D"),
                        planId = planValido.Valor.PlanAccionId.ToString("D"),
                        otroActor = esc.ResponsableUsuario.UsuarioId.ToString("D"),
                    }));
            Assert.Equal("E-SEG-001", traductor.Traducir(exActor).Codigo);

            AssertCadenaIntegra(cn);
        }

        // Verifica registro modular IModuloServicio sin tocar Program.cs / RegistroServicios.cs.
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        new ModuloAuditoriaInterna().RegistrarServicios(servicios, config);
        Assert.Contains(servicios, s => s.ServiceType == typeof(IPlanAccionAuditoriaRepositorio));
        Assert.Contains(servicios, s => s.ServiceType == typeof(ServicioSeguirPlanDeAccion));
    }

    private ServicioSeguirPlanDeAccion CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var sesion = new SesionActual();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioSeguirPlanDeAccion(
            ejecutor,
            uow,
            new PlanAccionAuditoriaRepositorio(),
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
            "1720000011",
            "auditor.d14.p2",
            IdRolAuditor,
            ServicioSeguirPlanDeAccion.PermisoSeguirPlanDeAccion);

        var (responsableUsuario, _) = SembrarUsuario(
            cn,
            tx,
            "1720000022",
            "responsable.d14.p2",
            IdRolCajero,
            permiso: null);

        var auditorId = Guid.CreateVersion7();
        var auditoriaId = Guid.CreateVersion7();
        var hallazgoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO aud_auditor (auditor_id, persona_id, tipo, registro_calificacion_seps)
            VALUES (@auditorId, @personaId, 'INTERNO', 'SEPS-AI-2026-0120');

            INSERT INTO aud_auditoria (auditoria_id, auditor_id, tipo, periodo_desde)
            VALUES (@auditoriaId, @auditorId, 'INTERNA', '2026-01-01');

            INSERT INTO aud_hallazgo (
                hallazgo_id, auditoria_id, titulo, condicion, criterio, articulo_id, riesgo, recomendacion
            ) VALUES (
                @hallazgoId, @auditoriaId, 'Arqueo incompleto de caja',
                'Faltaron actas firmadas de cierre diario.',
                'SEPS-2025-0148 control interno',
                @articuloId, 'ALTO',
                'Implementar acta diaria con doble firma.'
            );
            """,
            new
            {
                auditorId = auditorId.ToString("D"),
                personaId = auditorPersonaId.ToString("D"),
                auditoriaId = auditoriaId.ToString("D"),
                hallazgoId = hallazgoId.ToString("D"),
                articuloId = ArticuloNormaSemilla.ToString("D"),
            },
            tx);

        tx.Commit();
        return new EscenarioSembrado(auditorUsuario, responsableUsuario, hallazgoId);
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
                2048, '2026-12-01T09:00:00.000Z', @usuarioSistema, @politicaId, '2041-12-01'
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
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-12-01T08:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-01T09:00:00.000Z', '127.0.0.1', 'ESTACION-GERENCIA', 'EXITO', @huellaToken);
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
        UsuarioSembrado ResponsableUsuario,
        Guid HallazgoId);
}
