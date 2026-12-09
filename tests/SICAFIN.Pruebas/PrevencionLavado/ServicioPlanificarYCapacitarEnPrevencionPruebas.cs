using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.PrevencionLavado;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-112")]
public sealed class ServicioPlanificarYCapacitarEnPrevencionPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;

    private static readonly Guid IdRolOficial = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");

    public ServicioPlanificarYCapacitarEnPrevencionPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-112/CA-1")]
    [Trait("Criterio", "SCRUM-112/CA-5")]
    public async Task FlujoPrincipal_RegistraPlanAnualYCapacitacionesConAsistentesYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioPlanificarYCapacitarEnPrevencion.RolOficialCumplimiento]);

        var planRes = await servicio.Planificar(
            new PlanificarAnioComando(Guid.CreateVersion7(), 2026, esc.ResolucionId),
            ct);
        Assert.True(planRes.EsExito);
        Assert.Equal(2026, planRes.Valor.Anio);
        Assert.Equal(esc.OficialVigenteId, planRes.Valor.OficialId);
        Assert.Equal(esc.ResolucionId, planRes.Valor.ResolucionAprobacionId);
        Assert.False(planRes.Valor.OficialRegistradoEnFlujo);

        // Capacitación con asistentes (incluye 0 horas clase B permitida por).
        var cap1 = await servicio.Capacitar(
            new CapacitarPrevencionComando(
                Guid.CreateVersion7(),
                planRes.Valor.PlanPlaId,
                "Debida diligencia y señales de alerta UAFE",
                new DateOnly(2026, 11, 26),
                4,
                [
                    new AsistenteCapacitacionEntrada(esc.ContraparteSocioId, true),
                    new AsistenteCapacitacionEntrada(esc.ContraparteOficialId, false),
                ]),
            ct);
        Assert.True(cap1.EsExito);
        Assert.Equal(2, cap1.Valor.Asistentes.Count);

        var cap2 = await servicio.Capacitar(
            new CapacitarPrevencionComando(
                Guid.CreateVersion7(),
                planRes.Valor.PlanPlaId,
                "Charla informativa clase B sin mínimo de horas",
                new DateOnly(2026, 11, 26),
                0,
                [new AsistenteCapacitacionEntrada(esc.ContraparteSocioId, true)]),
            ct);
        Assert.True(cap2.EsExito);
        Assert.Equal(0, cap2.Valor.Horas);

        var consulta = await servicio.ConsultarPlanes(new ConsultarPlanesPrevencionConsulta(Anio: 2026), ct);
        Assert.True(consulta.EsExito);
        var planResumen = Assert.Single(consulta.Valor);
        Assert.Equal(2, planResumen.Capacitaciones.Count);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_plan_anual_pla WHERE anio = 2026;"));
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_capacitacion_pla WHERE plan_pla_id = @id;", new { id = planRes.Valor.PlanPlaId.ToString("D") }));
        Assert.Equal(3L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_asistencia_capacitacion;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-112/CA-2")]
    [Trait("Criterio", "SCRUM-112/CA-5")]
    public async Task Flujo1a_SinOficialPrevioORenovacion_RegistraOficialConVigenciaParametrizadaYPlanifica()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: false);
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioPlanificarYCapacitarEnPrevencion.RolOficialCumplimiento]);

        // Sin oficial previo y sin datos de oficial: rechaza funcionalmente.
        var sinOficial = await servicio.Planificar(new PlanificarAnioComando(Guid.CreateVersion7(), 2026), ct);
        Assert.True(sinOficial.EsFallo);
        Assert.Equal(ServicioPlanificarYCapacitarEnPrevencion.CodigoErrorOficialNoVigente, sinOficial.Error.Codigo);

        // Flujo 1a inline al planificar: registra al oficial usando VIGENCIA_CALIFICACION_OC = 24 meses.
        var datosOficial = new DatosOficialRegistroEntrada(
            esc.ContraparteOficialId,
            PersonaId: null,
            Modalidad: "INTERNO",
            Calidad: "TITULAR",
            ResolucionDesignacionId: esc.ResolucionId,
            NumeroCalificacionSeps: "SEPS-OC-2026-112",
            FechaCalificacion: new DateOnly(2026, 11, 26),
            CodigoUafe: "UAFE-112",
            HorasCapacitacionPla: 20);

        var planConAlta = await servicio.Planificar(
            new PlanificarAnioComando(Guid.CreateVersion7(), 2026, esc.ResolucionId, OficialNuevo: datosOficial),
            ct);
        Assert.True(planConAlta.EsExito);
        Assert.True(planConAlta.Valor.OficialRegistradoEnFlujo);
        Assert.Equal(new DateOnly(2028, 11, 26), planConAlta.Valor.VigenciaCalificacionHasta);

        // Renovación de calificación separando al oficial anterior.
        var renovacion = await servicio.RegistrarOficial(
            new RegistrarOficialCumplimientoComando(
                Guid.CreateVersion7(),
                datosOficial with
                {
                    NumeroCalificacionSeps = "SEPS-OC-2026-113-REN",
                    CodigoUafe = "UAFE-113",
                    SepararOficialAnterior = true,
                    FechaSeparacionAnterior = new DateOnly(2026, 11, 26),
                }),
            ct);
        Assert.True(renovacion.EsExito);
        Assert.Equal(24, renovacion.Valor.MesesVigenciaAplicados);
        Assert.Equal(new DateOnly(2028, 11, 26), renovacion.Valor.VigenciaHasta);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_oficial_cumplimiento WHERE fecha_separacion IS NULL;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_oficial_cumplimiento WHERE fecha_separacion IS NOT NULL;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-112/CA-3")]
    public async Task DisparadorUnoVigente_RechazaSegundoOficialConErrorFuncionalSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioPlanificarYCapacitarEnPrevencion.RolOficialCumplimiento]);

        var segundoOficial = await servicio.RegistrarOficial(
            new RegistrarOficialCumplimientoComando(
                Guid.CreateVersion7(),
                new DatosOficialRegistroEntrada(
                    esc.ContraparteOficialId,
                    PersonaId: null,
                    Modalidad: "TERCERIZADO",
                    Calidad: "TITULAR",
                    ResolucionDesignacionId: esc.ResolucionId,
                    NumeroCalificacionSeps: "SEPS-OC-DUP-002",
                    FechaCalificacion: new DateOnly(2026, 11, 26),
                    CodigoUafe: "UAFE-DUP",
                    SepararOficialAnterior: false)),
            ct);

        Assert.True(segundoOficial.EsFallo);
        Assert.Equal(TipoError.Funcional, segundoOficial.Error.Tipo);
        Assert.Equal("E-PLA-002", segundoOficial.Error.Codigo);
        Assert.DoesNotContain("SQLite Error", segundoOficial.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        var planInexistente = await servicio.Capacitar(
            new CapacitarPrevencionComando(Guid.CreateVersion7(), Guid.CreateVersion7(), "Tema", new DateOnly(2026, 11, 26), 2),
            ct);
        Assert.True(planInexistente.EsFallo);
        Assert.Equal(ServicioPlanificarYCapacitarEnPrevencion.CodigoErrorPlanNoEncontrado, planInexistente.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-112/CA-4")]
    [Trait("Criterio", "SCRUM-112/CA-5")]
    public async Task ComandoRepetido_DevuelveResultadoOriginalSinDuplicarYDetectaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioPlanificarYCapacitarEnPrevencion.RolOficialCumplimiento]);

        var cmdPlan = new PlanificarAnioComando(Guid.CreateVersion7(), 2026, esc.ResolucionId);
        var p1 = await servicio.Planificar(cmdPlan, ct);
        Assert.True(p1.EsExito);

        var p2 = await servicio.Planificar(cmdPlan, ct);
        Assert.True(p2.EsExito);
        Assert.Equal(p1.Valor, p2.Valor);

        var pConflicto = await servicio.Planificar(cmdPlan with { Anio = 2027 }, ct);
        Assert.True(pConflicto.EsFallo);
        Assert.Equal(ServicioPlanificarYCapacitarEnPrevencion.CodigoErrorIdempotenciaConflicto, pConflicto.Error.Codigo);

        var cmdCap = new CapacitarPrevencionComando(
            Guid.CreateVersion7(),
            p1.Valor.PlanPlaId,
            "Prevención de lavado en caja",
            new DateOnly(2026, 11, 26),
            3,
            [new AsistenteCapacitacionEntrada(esc.ContraparteSocioId, true)]);
        var c1 = await servicio.Capacitar(cmdCap, ct);
        Assert.True(c1.EsExito);

        var c2 = await servicio.Capacitar(cmdCap, ct);
        Assert.True(c2.EsExito);
        Assert.Equal(c1.Valor.CapacitacionId, c2.Valor.CapacitacionId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_plan_anual_pla;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_capacitacion_pla;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_asistencia_capacitacion;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-112/CA-1")]
    [Trait("Criterio", "SCRUM-112/CA-5")]
    public async Task AdaptadorGrpcYModuloDI_TraducenPlanificarCapacitarYConsultarYAutorizanAuditorSoloLectura()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);

        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["BaseDeDatos:Ruta"] = RutaBase })
            .Build();
        servicios.AddSingleton<IConfiguration>(config);
        servicios.AddSingleton<IHostEnvironment>(new EntornoPrueba());
        servicios.AddSingleton<ISesion, SesionActual>();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton(_ => CrearFabrica());
        servicios.AddSingleton<ITraductorErrores, TraductorErrores>();
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        servicios.AddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.AddScoped<ConsultaSql>();
        new ModuloPrevencionDeLavado().RegistrarServicios(servicios, config);

        await using var sp = servicios.BuildServiceProvider();
        using var scope = sp.CreateScope();
        var servicioPlan = scope.ServiceProvider.GetRequiredService<ServicioPlanificarYCapacitarEnPrevencion>();
        var mantenimiento = scope.ServiceProvider.GetRequiredService<ServicioMantenerListasFactoresYSenalesDeAlerta>();
        var grpc = new PrevencionDeLavadoGrpc(mantenimiento, planificarYCapacitar: servicioPlan);
        var llamada = new ContextoGrpcPrueba(ct);

        string planIdTexto;
        using (EstablecerSesion(esc.OficialUsuario, [ServicioPlanificarYCapacitarEnPrevencion.RolOficialCumplimiento]))
        {
            var solPlan = CrearContratoPrevencionLavado(
                "PlanificarPrevencionSolicitud",
                ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("anio", 2026),
                ("resolucion_aprobacion_id", esc.ResolucionId.ToString("D")));
            var respPlan = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.PlanificarPrevencion), solPlan, llamada);
            Assert.True(LeerCampo<bool>(respPlan, "exito"));
            planIdTexto = LeerCampo<string>(respPlan, "plan_pla_id");

            var solCap = CrearContratoPrevencionLavado(
                "CapacitarPrevencionSolicitud",
                ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("plan_pla_id", planIdTexto),
                ("tema", "Taller gRPC PLA"),
                ("fecha", "2026-11-26"),
                ("horas", 2));
            var respCap = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.CapacitarPrevencion), solCap, llamada);
            Assert.True(LeerCampo<bool>(respCap, "exito"));
        }

        using (EstablecerSesion(esc.AuditorUsuario, [ServicioPlanificarYCapacitarEnPrevencion.RolAuditor]))
        {
            var solCons = CrearContratoPrevencionLavado("ConsultarPlanesPrevencionSolicitud", ("anio", 2026));
            var respCons = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.ConsultarPlanesPrevencion), solCons, llamada);
            Assert.True(LeerCampo<bool>(respCons, "exito"));

            var solEscritura = CrearContratoPrevencionLavado(
                "PlanificarPrevencionSolicitud",
                ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("anio", 2027));
            var respEscritura = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.PlanificarPrevencion), solEscritura, llamada);
            Assert.False(LeerCampo<bool>(respEscritura, "exito"));
        }
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioPlanificarYCapacitarEnPrevencion CrearServicio()
    {
        var fabrica = CrearFabrica();
        var sesion = new SesionActual();
        var traductor = new TraductorErrores();
        var unidad = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(unidad, traductor);
        var parametros = new ParametrosVigentes(new ConsultaSql(fabrica));
        return new ServicioPlanificarYCapacitarEnPrevencion(
            ejecutor,
            unidad,
            new OficialCumplimientoRepositorio(),
            new PlanPrevencionRepositorio(),
            parametros,
            new SesionUsuarioRepositorio(),
            sesion,
            traductor);
    }

    private EscenarioSembrado SembrarEscenario(bool incluirOficialVigente)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var oficialUsuario = CrearUsuarioConRol(
            cn, tx, "oficial.d115", "1710001121", IdRolOficial,
            ServicioPlanificarYCapacitarEnPrevencion.PermisoPlanificarYCapacitar);
        var auditorUsuario = CrearUsuarioConRol(
            cn, tx, "auditor.d115", "1710001122", IdRolAuditor,
            ServicioPlanificarYCapacitarEnPrevencion.PermisoPlanificarYCapacitar);

        var personaSocioId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();
        var personaOficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrganoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pSocio, 'N', 'C', '0912341121', 'Rosa', 'Mendoza',
                '1988-07-15', 'F', 'CASADO', 'ECU', 'ECU', 'SECUNDARIA',
                'AGRICULTOR', 'AGRICULTURA', 60000, 0, '2026-11-26T08:00:00.000Z'
            ), (
                @pOficial, 'N', 'C', '0923451122', 'Luis', 'Vega',
                '1985-05-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'FINANZAS', 150000, 0, '2026-11-26T08:00:00.000Z'
            );

            INSERT INTO pla_contraparte (
                contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                frecuencia_actualizacion_meses, ultima_actualizacion, desde, hasta
            ) VALUES
                (@cSocio, @pSocio, 'SOCIO', 'BAJO', 12, '2026-11-01', '2025-01-01', NULL),
                (@cOficial, @pOficial, 'EMPLEADO', 'BAJO', 12, '2026-11-01', '2025-01-01', NULL);

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'GOBIERNO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin,
                socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionOrgId, @organoId, 'ORDINARIA', 'PRESENCIAL',
                '2026-01-15T15:00:00.000Z', '2026-01-15T17:00:00.000Z',
                20, 16, 1, 1
            );

            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto,
                votos_favor, votos_contra, abstenciones, voto_secreto
            ) VALUES (
                @resId, @sesionOrgId, 'RES-D115-001', 'OTRA',
                'Aprueba plan anual y designación del oficial.', 16, 0, 0, 0
            );
            """,
            new
            {
                pSocio = personaSocioId.ToString("D"),
                pOficial = personaOficialId.ToString("D"),
                cSocio = contraparteSocioId.ToString("D"),
                cOficial = contraparteOficialId.ToString("D"),
                organoId = organoId.ToString("D"),
                sesionOrgId = sesionOrganoId.ToString("D"),
                resId = resolucionId.ToString("D"),
            },
            tx);

        Guid? oficialVigenteId = null;
        if (incluirOficialVigente)
        {
            oficialVigenteId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO pla_oficial_cumplimiento (
                    oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                    numero_calificacion_seps, fecha_calificacion, vigencia_hasta, codigo_uafe, horas_capacitacion_pla
                ) VALUES (
                    @oficialId, @cOficial, 'INTERNO', 'TITULAR', @resId,
                    'SEPS-OC-2025-112', '2025-11-26', '2027-11-26', 'UAFE-112', 40
                );
                """,
                new
                {
                    oficialId = oficialVigenteId.Value.ToString("D"),
                    cOficial = contraparteOficialId.ToString("D"),
                    resId = resolucionId.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        return new EscenarioSembrado(
            oficialUsuario,
            auditorUsuario,
            contraparteSocioId,
            contraparteOficialId,
            resolucionId,
            oficialVigenteId);
    }

    private static UsuarioSembrado CrearUsuarioConRol(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombreUsuario,
        string identificacion,
        Guid rolId,
        string permiso)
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
                '1990-02-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T09:00:00.000Z', '127.0.0.1', 'ESTACION-GERENCIA', 'EXITO', @huellaToken);

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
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
                permiso,
            },
            tx);

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, IReadOnlyList<string> roles) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, roles);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private static IMessage CrearContratoPrevencionLavado(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato("PrevencionLavado." + nombre, valores);

    private static IMessage CrearContratoComun(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun." + nombre, valores);

    private static T LeerCampo<T>(IMessage mensaje, string campo)
    {
        var descriptor = mensaje.Descriptor.FindFieldByName(campo)
            ?? throw new InvalidOperationException($"No existe el campo '{campo}' en '{mensaje.Descriptor.FullName}'.");
        return (T)descriptor.Accessor.GetValue(mensaje);
    }

    private static async Task<IMessage> InvocarGrpc(
        PrevencionDeLavadoGrpc grpc,
        string metodoNombre,
        IMessage solicitud,
        ServerCallContext llamada)
    {
        var metodo = typeof(PrevencionDeLavadoGrpc).GetMethod(metodoNombre)!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, llamada])!;
        return (IMessage)await tarea;
    }

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record EscenarioSembrado(
        UsuarioSembrado OficialUsuario,
        UsuarioSembrado AuditorUsuario,
        Guid ContraparteSocioId,
        Guid ContraparteOficialId,
        Guid ResolucionId,
        Guid? OficialVigenteId);

    private sealed class EntornoPrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SICAFIN.Pruebas";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.prevencion_lavado.v1.ServicioPrevencionDeLavado/PlanificarPrevencion";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => cancellationToken;
        protected override Metadata ResponseTrailersCore => _responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => _authContext;

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
