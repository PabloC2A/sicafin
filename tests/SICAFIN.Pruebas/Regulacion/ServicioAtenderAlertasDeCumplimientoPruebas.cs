using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Historia", "SCRUM-145")]
public sealed class ServicioAtenderAlertasDeCumplimientoPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-145/CA-1")]
    [Trait("Criterio", "SCRUM-145/CA-4")]
    public async Task AtenderAlerta_FlujoPrincipalAbiertaEnGestionACerrada_ConservaHistorialYBitacoraEncadenada()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAlertaAsync(conexion, resultadoInicial: "INCUMPLE", ct);
        var evidenciaId = await SembrarEvidenciaDigitalAsync(conexion, ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.alt",
            ctx.SesionId,
            [ServicioAtenderAlertasDeCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioAtenderAlertasDeCumplimiento>();
        var grpc = scope.ServiceProvider.GetRequiredService<NormasYParametrosGrpc>();
        Assert.NotNull(grpc);

        var gestionRes = await servicio.GestionarAlertaCumplimiento(
            new GestionarAlertaCumplimientoComando(
                Guid.CreateVersion7(),
                ctx.AlertaId,
                ctx.ResponsableId,
                "Se dispone reposición de liquidez y ajuste operativo en ventanilla.",
                evidenciaId),
            ct);

        Assert.True(gestionRes.Exito);
        Assert.NotNull(gestionRes.Datos);
        Assert.Equal("EN_GESTION", gestionRes.Datos.Estado);
        Assert.Equal(ctx.ResponsableId, gestionRes.Datos.ResponsableId);
        Assert.Equal(evidenciaId, gestionRes.Datos.EvidenciaArchivoId);
        Assert.True(gestionRes.Datos.IncumplimientoPersiste);

        // Siguiente evaluación acredita corrección del incumplimiento
        await SembrarEvaluacionAsync(
            conexion,
            ctx.ReglaId,
            FechaHoy.AddDays(1),
            valorMedido: 100_000,
            valorLimite: 150_000,
            resultado: "CUMPLE",
            ct);

        var cierreRes = await servicio.CerrarAlertaCumplimiento(
            new CerrarAlertaCumplimientoComando(
                Guid.CreateVersion7(),
                ctx.AlertaId,
                "Incumplimiento corregido y validado en cierre diario posterior.",
                evidenciaId),
            ct);

        Assert.True(cierreRes.Exito);
        Assert.NotNull(cierreRes.Datos);
        Assert.Equal("CERRADA", cierreRes.Datos.Estado);
        Assert.False(cierreRes.Datos.IncumplimientoPersiste);
        Assert.Equal("CUMPLE", cierreRes.Datos.ResultadoUltimaEvaluacion);
        Assert.Equal("Incumplimiento corregido y validado en cierre diario posterior.", cierreRes.Datos.Justificacion);

        var consultaRes = await servicio.ConsultarAlertasCumplimiento(
            new ConsultarAlertasCumplimientoConsulta(Estado: "CERRADA", ReglaId: ctx.ReglaId),
            ct);
        Assert.True(consultaRes.Exito);
        Assert.Single(consultaRes.Datos!);
        Assert.Equal(ctx.AlertaId, consultaRes.Datos![0].AlertaCumplimientoId);

        var eventosHistorial = await conexion.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_alerta_cumplimiento' AND registro_id = @id;",
            new { id = ctx.AlertaId.ToString("D") },
            cancellationToken: ct));
        Assert.True(eventosHistorial >= 3);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-145/CA-2")]
    [Trait("Criterio", "SCRUM-145/CA-4")]
    public async Task CerrarAlerta_CuandoIncumplimientoPersisteEnSiguienteEvaluacion_MantieneEnGestion()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAlertaAsync(conexion, resultadoInicial: "INCUMPLE", ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.alt",
            ctx.SesionId,
            [ServicioAtenderAlertasDeCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioAtenderAlertasDeCumplimiento>();

        var gestionRes = await servicio.GestionarAlertaCumplimiento(
            new GestionarAlertaCumplimientoComando(
                Guid.CreateVersion7(),
                ctx.AlertaId,
                ctx.ResponsableId,
                "Plan de acción iniciado para corregir límite."),
            ct);
        Assert.True(gestionRes.Exito);
        Assert.Equal("EN_GESTION", gestionRes.Datos!.Estado);

        // Siguiente evaluación continúa incumpliendo (Flujo 3a)
        await SembrarEvaluacionAsync(
            conexion,
            ctx.ReglaId,
            FechaHoy.AddDays(1),
            valorMedido: 220_000,
            valorLimite: 150_000,
            resultado: "INCUMPLE",
            ct);

        var cierreRes = await servicio.CerrarAlertaCumplimiento(
            new CerrarAlertaCumplimientoComando(
                Guid.CreateVersion7(),
                ctx.AlertaId,
                "Se intenta cierre tras nueva evaluación."),
            ct);

        Assert.True(cierreRes.Exito);
        Assert.NotNull(cierreRes.Datos);
        Assert.Equal("EN_GESTION", cierreRes.Datos.Estado);
        Assert.True(cierreRes.Datos.IncumplimientoPersiste);
        Assert.Equal("INCUMPLE", cierreRes.Datos.ResultadoUltimaEvaluacion);

        var estadoEnBase = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM reg_alerta_cumplimiento WHERE alerta_cumplimiento_id = @id;",
            new { id = ctx.AlertaId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal("EN_GESTION", estadoEnBase);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-145/CA-3")]
    [Trait("Criterio", "SCRUM-145/CA-4")]
    public async Task GestionarYCerrar_ComandoRepetidoMismoId_DevuelveResultadoOriginalYNoDuplica()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAlertaAsync(conexion, resultadoInicial: "INCUMPLE", ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.alt",
            ctx.SesionId,
            [ServicioAtenderAlertasDeCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioAtenderAlertasDeCumplimiento>();

        var cmdGestion = new GestionarAlertaCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.AlertaId,
            ctx.ResponsableId,
            "Acción idempotente asignada al responsable.");

        var primeraGestion = await servicio.GestionarAlertaCumplimiento(cmdGestion, ct);
        var segundaGestion = await servicio.GestionarAlertaCumplimiento(cmdGestion, ct);

        Assert.True(primeraGestion.Exito);
        Assert.True(segundaGestion.Exito);
        Assert.Equal(primeraGestion.Datos!.Estado, segundaGestion.Datos!.Estado);
        Assert.Equal(primeraGestion.Datos.Justificacion, segundaGestion.Datos.Justificacion);

        await SembrarEvaluacionAsync(
            conexion,
            ctx.ReglaId,
            FechaHoy.AddDays(1),
            valorMedido: 90_000,
            valorLimite: 150_000,
            resultado: "CUMPLE",
            ct);

        var cmdCierre = new CerrarAlertaCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.AlertaId,
            "Cierre idempotente tras verificación.");

        var primerCierre = await servicio.CerrarAlertaCumplimiento(cmdCierre, ct);
        var segundoCierre = await servicio.CerrarAlertaCumplimiento(cmdCierre, ct);

        Assert.True(primerCierre.Exito);
        Assert.True(segundoCierre.Exito);
        Assert.Equal("CERRADA", segundoCierre.Datos!.Estado);

        var comandosRegistrados = await conexion.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id IN (@g, @c);",
            new { g = cmdGestion.ComandoId.ToString("D"), c = cmdCierre.ComandoId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal(2L, comandosRegistrados);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-145/CA-1")]
    [Trait("Criterio", "SCRUM-145/CA-4")]
    public async Task AtenderAlerta_ActorSistemaOErrorDeIntegridad_RechazaSinTextoSqlYPreservaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAlertaAsync(conexion, resultadoInicial: "INCUMPLE", ct);

        using (var sesionSistema = new SesionActual().AmbitoSistema())
        {
            using var proveedorSis = CrearProveedor();
            using var scopeSis = proveedorSis.CreateScope();
            var servicioSis = scopeSis.ServiceProvider.GetRequiredService<ServicioAtenderAlertasDeCumplimiento>();

            var rechazoSistema = await servicioSis.GestionarAlertaCumplimiento(
                new GestionarAlertaCumplimientoComando(
                    Guid.CreateVersion7(),
                    ctx.AlertaId,
                    ctx.ResponsableId,
                    "Intento automático no permitido."),
                ct);

            Assert.True(rechazoSistema.EsFallo);
            Assert.Equal("E-REG-ALERTA-DECISION-HUMANA", rechazoSistema.Error.Codigo);
        }

        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var traductor = scope.ServiceProvider.GetRequiredService<ITraductorErrores>();

        var exFk = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            "UPDATE reg_alerta_cumplimiento SET responsable_id = @inexistente WHERE alerta_cumplimiento_id = @id;",
            new { inexistente = Guid.CreateVersion7().ToString("D"), id = ctx.AlertaId.ToString("D") }));
        var errorTraducido = traductor.Traducir(exFk);
        Assert.Equal(CodigosError.PersistenciaReferencia, errorTraducido.Codigo);
        Assert.DoesNotContain("SQLite", errorTraducido.Mensaje, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServiceProvider CrearProveedor()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        new ModuloComun().RegistrarServicios(servicios, configuracion);
        servicios.AddSingleton(fabrica);
        new ModuloNormasYParametros().RegistrarServicios(servicios, configuracion);
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, configuracion);
        servicios.AddScoped<NormasYParametrosGrpc>();
        return servicios.BuildServiceProvider();
    }

    private sealed record EscenarioAlerta(
        Guid UsuarioId,
        Guid SesionId,
        Guid ResponsableId,
        Guid ReglaId,
        Guid EvaluacionId,
        Guid AlertaId);

    private async Task<EscenarioAlerta> PrepararEscenarioAlertaAsync(
        SqliteConnection conexion,
        string resultadoInicial,
        CancellationToken ct)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

        var personaRep = Guid.CreateVersion7();
        var usuarioRep = Guid.CreateVersion7();
        var sesionRep = Guid.CreateVersion7();
        var personaResp = Guid.CreateVersion7();
        var usuarioResp = Guid.CreateVersion7();
        var rolId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = ServicioAtenderAlertasDeCumplimiento.RolPermitido },
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, fecha_nacimiento,
                genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion, actividad_sujeto, actividad_economica,
                ingreso_mensual, en_registro_emprendimiento)
            VALUES (@personaRep, 'N', 'C', '1710034145', 'Representante', 'Legal Alertas', '1987-03-15',
                'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'DIRECTIVO', 'GESTION', 120000, 0),
                   (@personaResp, 'N', 'C', '1710034146', 'Responsable', 'Cumplimiento', '1990-07-20',
                'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'ANALISTA', 'OPERACION', 95000, 0);
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioRep, @personaRep, 'rep.legal.alt', '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01'),
                   (@usuarioResp, @personaResp, 'resp.cumpl.alt', '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionRep, @usuarioRep, '2026-11-26T08:00:00.000Z', '127.0.0.1', 'QA', 'EXITO', @huella);
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioRep, @rolId, '2026-01-01', NULL, @sistema);
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                personaRep = personaRep.ToString("D"),
                personaResp = personaResp.ToString("D"),
                usuarioRep = usuarioRep.ToString("D"),
                usuarioResp = usuarioResp.ToString("D"),
                sesionRep = sesionRep.ToString("D"),
                rolId,
                permiso = ServicioAtenderAlertasDeCumplimiento.PermisoAtenderAlertas,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        var articuloId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT articulo_id FROM reg_articulo_norma WHERE estado_vigencia = 'VIGENTE' LIMIT 1;",
            cancellationToken: ct)));
        var parametroId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT parametro_id FROM reg_parametro_normativo LIMIT 1;",
            cancellationToken: ct)));

        var reglaId = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO reg_regla_cumplimiento (
                regla_id, articulo_id, parametro_id, grupo_id, codigo, descripcion,
                tipo_control, momento, expresion, severidad)
            VALUES (
                @reglaId, @articuloId, @parametroId, NULL, @codigo, 'Control de liquidez diaria mínimo.',
                'DETECTIVO', 'CIERRE_DIARIO', 'valor_medido <= valor_limite', 'ALERTA');
            """,
            new
            {
                reglaId = reglaId.ToString("D"),
                articuloId = articuloId.ToString("D"),
                parametroId = parametroId.ToString("D"),
                codigo = $"RGL-145-{reglaId.ToString("N")[..8]}",
            },
            cancellationToken: ct));

        var evaluacionId = await SembrarEvaluacionAsync(
            conexion,
            reglaId,
            FechaHoy,
            valorMedido: 200_000,
            valorLimite: 150_000,
            resultado: resultadoInicial,
            ct);

        var alertaId = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO reg_alerta_cumplimiento (
                alerta_cumplimiento_id, evaluacion_id, fecha, estado, responsable_id, justificacion)
            VALUES (
                @alertaId, @evaluacionId, '2026-11-26T09:00:00.000Z', 'ABIERTA', @responsableId, NULL);
            """,
            new
            {
                alertaId = alertaId.ToString("D"),
                evaluacionId = evaluacionId.ToString("D"),
                responsableId = usuarioRep.ToString("D"),
            },
            cancellationToken: ct));

        return new EscenarioAlerta(usuarioRep, sesionRep, usuarioResp, reglaId, evaluacionId, alertaId);
    }

    private static async Task<Guid> SembrarEvaluacionAsync(
        SqliteConnection conexion,
        Guid reglaId,
        DateOnly fechaCorte,
        long valorMedido,
        long valorLimite,
        string resultado,
        CancellationToken ct)
    {
        var evaluacionId = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO reg_evaluacion_cumplimiento (
                evaluacion_id, regla_id, transaccion_id, fecha_corte, valor_medido, valor_limite, resultado)
            VALUES (
                @evaluacionId, @reglaId, NULL, @fechaCorte, @valorMedido, @valorLimite, @resultado);
            """,
            new
            {
                evaluacionId = evaluacionId.ToString("D"),
                reglaId = reglaId.ToString("D"),
                fechaCorte = fechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                valorMedido,
                valorLimite,
                resultado,
            },
            cancellationToken: ct));
        return evaluacionId;
    }

    private static async Task<Guid> SembrarEvidenciaDigitalAsync(
        SqliteConnection conexion,
        CancellationToken ct)
    {
        var archivoId = Guid.CreateVersion7();
        var politicaId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT politica_retencion_id FROM aud_politica_retencion LIMIT 1;",
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_por, politica_retencion_id)
            VALUES (
                @archivoId, 'evidencia_cumplimiento.pdf', 'EVIDENCIA', 'INTERNA',
                '0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef', 1024,
                @usuarioId, @politicaId);
            """,
            new
            {
                archivoId = archivoId.ToString("D"),
                usuarioId = SesionActual.UsuarioSistemaId.ToString("D"),
                politicaId,
            },
            cancellationToken: ct));

        return archivoId;
    }
}
