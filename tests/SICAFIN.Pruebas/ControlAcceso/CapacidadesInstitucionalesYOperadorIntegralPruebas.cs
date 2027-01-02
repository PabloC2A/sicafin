using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

/// <summary>
/// Verifica el sistema de capacidades institucionales v12, la deshabilitación por defecto de
/// Presupuesto/Nómina/Gobierno/Auditoría Interna, el rol unipersonal OPERADOR_INTEGRAL
/// y la migración real v11 -> v12 contra SQLite3MC.
/// </summary>
public sealed class CapacidadesInstitucionalesYOperadorIntegralPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    public CapacidadesInstitucionalesYOperadorIntegralPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task BaseNuevaV12SiembraCapacidadesPorDefectoYRolOperadorIntegral()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var repo = new CapacidadInstitucionalRepositorio(new ConsultaSql(fabrica));

        var todas = await repo.ListarTodas(ct);
        Assert.Equal(23, todas.Count);

        var porCodigo = todas.ToDictionary(c => c.Codigo, StringComparer.Ordinal);
        Assert.Equal(EstadoCapacidadInstitucional.Activa, porCodigo[CodigosCapacidad.Ahorro].Estado);
        Assert.False(porCodigo[CodigosCapacidad.Ahorro].PuedeDeshabilitarse);
        Assert.Equal(EstadoCapacidadInstitucional.Activa, porCodigo[CodigosCapacidad.Contabilidad].Estado);
        Assert.Equal(EstadoCapacidadInstitucional.Deshabilitada, porCodigo[CodigosCapacidad.Presupuesto].Estado);
        Assert.Equal(ModalidadCapacidad.Externa, porCodigo[CodigosCapacidad.Presupuesto].Modalidad);
        Assert.Equal(EstadoCapacidadInstitucional.Deshabilitada, porCodigo[CodigosCapacidad.Nomina].Estado);
        Assert.Equal(EstadoCapacidadInstitucional.Deshabilitada, porCodigo[CodigosCapacidad.Gobierno].Estado);
        Assert.Equal(EstadoCapacidadInstitucional.Deshabilitada, porCodigo[CodigosCapacidad.AuditoriaInterna].Estado);
        Assert.Equal(EstadoCapacidadInstitucional.Deshabilitada, porCodigo[CodigosCapacidad.GestionNormativa].Estado);

        using var conn = AbrirConexion();
        var permisosOperador = await conn.QuerySingleAsync<long>(new CommandDefinition(
            """
            SELECT count(*)
            FROM aud_rol_permiso rp
            INNER JOIN aud_rol r ON r.rol_id = rp.rol_id
            WHERE r.nombre = @rol;
            """,
            new { rol = PermisosSistema.RolOperadorIntegral },
            cancellationToken: ct));

        Assert.True(permisosOperador > 40, $"OPERADOR_INTEGRAL debería heredar permisos operativos, pero tiene {permisosOperador}.");
    }

    [Fact]
    public async Task PresupuestoYNominaRechazanOperacionCuandoEstanDeshabilitadosPorDefecto()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var evaluador = new EvaluadorCapacidadInstitucional(new CapacidadInstitucionalRepositorio(consultas));
        var sesion = new SesionActual();

        var servicioPresupuesto = new ServicioElaborarPresupuestoYSeguirEjecucion(
            new EjecutorComandoIdempotente(uow, traductor),
            uow,
            traductor,
            new EjercicioRepositorio(),
            new PresupuestoRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion,
            evaluador);

        var respPresupuesto = await servicioPresupuesto.ConsultarEjecucion(
            new ConsultarEjecucionPresupuestoConsulta(Guid.CreateVersion7()),
            ct);
        Assert.False(respPresupuesto.Exito);
        Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", respPresupuesto.Error!.Codigo);

        var contabilizar = new Contabilizar(
            uow,
            sesion,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        var servicioNomina = new ServicioLiquidarRolDePagos(
            new EjecutorComandoIdempotente(uow, traductor),
            new RolPagosRepositorio(),
            new ParametrosVigentes(consultas),
            contabilizar,
            new SesionUsuarioRepositorio(),
            sesion,
            evaluador);

        var respNomina = await servicioNomina.LiquidarRol(
            new LiquidarRolComando(Guid.CreateVersion7(), Guid.CreateVersion7()),
            ct);
        Assert.False(respNomina.Exito);
        Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", respNomina.Error!.Codigo);
    }

    [Fact]
    public async Task ServicioConfigurarCapacidadesProtegeNucleoYPermiteTransicionesAuditadas()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var repo = new CapacidadInstitucionalRepositorio(new ConsultaSql(fabrica));
        var sesion = new SesionActual();

        var (actorId, sesionId) = await CrearUsuarioConRolAsync(PermisosSistema.RolOperadorIntegral, "op.integral", ct);
        using var ambito = SesionActual.Establecer(actorId, "op.integral", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var servicio = new ServicioConfigurarCapacidadesInstitucionales(
            new EjecutorComandoIdempotente(uow, traductor),
            repo,
            new SesionUsuarioRepositorio(),
            sesion,
            reloj);

        // No se puede deshabilitar una capacidad esencial del núcleo
        var intentoNucleo = await servicio.Actualizar(
            new ActualizarCapacidadInstitucionalComando(
                Guid.CreateVersion7(),
                CodigosCapacidad.Ahorro,
                EstadoCapacidadInstitucional.Deshabilitada,
                ModalidadCapacidad.Interna,
                new DateOnly(2026, 12, 14),
                null,
                "Intento indebido"),
            ct);
        Assert.True(intentoNucleo.EsFallo);
        Assert.Equal("E-INS-CAPACIDAD-OBLIGATORIA", intentoNucleo.Error.Codigo);

        // Habilitar PRESUPUESTO en modalidad interna
        var cmdActivar = Guid.CreateVersion7();
        var activacion = await servicio.Actualizar(
            new ActualizarCapacidadInstitucionalComando(
                cmdActivar,
                CodigosCapacidad.Presupuesto,
                EstadoCapacidadInstitucional.Activa,
                ModalidadCapacidad.Interna,
                new DateOnly(2026, 12, 14),
                null,
                "Habilitado por decisión institucional"),
            ct);
        Assert.True(activacion.EsExito, activacion.EsFallo ? activacion.Error.Mensaje : null);
        Assert.Equal(EstadoCapacidadInstitucional.Activa, activacion.Valor.Estado);
        Assert.True(activacion.Valor.PermiteOperacionEscritura);

        // Reintento idempotente con el mismo ComandoId devuelve mismo resultado sin duplicar cambios
        var reintento = await servicio.Actualizar(
            new ActualizarCapacidadInstitucionalComando(
                cmdActivar,
                CodigosCapacidad.Presupuesto,
                EstadoCapacidadInstitucional.Activa,
                ModalidadCapacidad.Interna,
                new DateOnly(2026, 12, 14),
                null,
                "Habilitado por decisión institucional"),
            ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(activacion.Valor.CapacidadInstitucionId, reintento.Valor.CapacidadInstitucionId);

        // Transición a SOLO_CONSULTA: ya no permite escritura pero sí consulta
        var soloConsulta = await servicio.Actualizar(
            new ActualizarCapacidadInstitucionalComando(
                Guid.CreateVersion7(),
                CodigosCapacidad.Presupuesto,
                EstadoCapacidadInstitucional.SoloConsulta,
                ModalidadCapacidad.Interna,
                new DateOnly(2026, 12, 14),
                null,
                "Cierre histórico"),
            ct);
        Assert.True(soloConsulta.EsExito);
        Assert.False(soloConsulta.Valor.PermiteOperacionEscritura);
        Assert.True(soloConsulta.Valor.PermiteConsulta);

        // Verifica que el trigger BEFORE DELETE impide borrado directo en SQLite
        using var conn = AbrirConexion();
        var ex = await Assert.ThrowsAsync<SqliteException>(async () =>
            await conn.ExecuteAsync(new CommandDefinition(
                "DELETE FROM cfg_capacidad_institucion WHERE capacidad_institucion_id = @id;",
                new { id = activacion.Valor.CapacidadInstitucionId.ToString("D") },
                cancellationToken: ct)));
        Assert.Contains("E-SEG-002", ex.Message, StringComparison.Ordinal);

        // Cadena de bitácora encadenada intacta
        Assert.Equal(0L, await conn.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    public async Task InicioDeSesionOperadorIntegralFiltraModulosDeshabilitadosYExponeNucleo()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var derivador = new DerivadorClavesRapidoPrueba();
        var sesion = new SesionActual();
        var consultas = new ConsultaSql(fabrica);
        var repoCap = new CapacidadInstitucionalRepositorio(consultas);

        await CrearUsuarioConRolAsync(
            PermisosSistema.RolOperadorIntegral,
            "secretaria.unica",
            ct,
            derivador.Derivar("ClaveSegura#2026"));

        var servicioLogin = new ServicioIniciarSesion(
            uow,
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            derivador,
            sesion,
            reloj,
            maxIntentosFallidos: 5,
            capacidadesInstitucionales: repoCap);

        var inicio = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "secretaria.unica", "ClaveSegura#2026", "127.0.0.1", "Caja-01"),
            ct);

        Assert.True(inicio.EsExito, inicio.EsFallo ? inicio.Error.Mensaje : null);
        var caps = inicio.Valor.Capacidades;

        // Núcleo financiero presente para el operador integral
        Assert.Contains("d1.depositar_ahorro", caps);
        Assert.Contains("d5.desembolsar_credito", caps);
        Assert.Contains("d8.registrar_asiento_manual", caps);
        Assert.Contains(PermisosSistema.ConfigurarCapacidades, caps);
        Assert.Contains(PermisosSistema.AuditoriaConsultar, caps);

        // Módulos deshabilitados por defecto omitidos automáticamente de la sesión de escritorio
        Assert.DoesNotContain("d8.elaborar_presupuesto_y_seguir_su_ejecucion", caps);
        Assert.DoesNotContain("d8.liquidar_rol_de_pagos", caps);
        Assert.DoesNotContain("d4.registrar_sesion_y_resoluciones", caps);
        Assert.DoesNotContain("d14.auditoria_interna", caps);
    }

    [Fact]
    public async Task MigracionV11AV12ConservaIntegridadYCreaCapacidadesYOperadorIntegral()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaCifrada = Path.Combine(CarpetaTemporal, "caja-cifrada-v11.db");
        const string clavePrueba = "ClaveLaboratorioMigracion#2026!";
        FabricaConexiones.CrearBaseCifradaParaPruebas(rutaCifrada, clavePrueba, versionEsquema: 11);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = rutaCifrada,
                ClaveBase = clavePrueba,
                Proteccion = ProteccionClave.Ninguna,
                VersionEsquemaEsperada = 12,
            },
            SesionActual.ObtenerSesionSql);

        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);

        using (var conn = fabrica.AbrirAdministracionTecnica())
        {
            await conn.ExecuteAsync(new CommandDefinition(
                """
                DROP TRIGGER IF EXISTS trg_cfg_capacidad_institucion__aud_update;
                DROP TRIGGER IF EXISTS trg_cfg_capacidad_institucion__aud_insert;
                DROP TRIGGER IF EXISTS trg_cfg_capacidad__aud_update;
                DROP TRIGGER IF EXISTS trg_cfg_capacidad__aud_insert;
                DROP TRIGGER IF EXISTS trg_cfg_capacidad_institucion__no_delete;
                DROP TRIGGER IF EXISTS trg_cfg_capacidad__no_delete;
                DROP TABLE IF EXISTS cfg_capacidad_institucion;
                DROP TABLE IF EXISTS cfg_capacidad;
                PRAGMA user_version = 11;
                """,
                cancellationToken: ct));
        }

        var carpetaRespaldos = Path.Combine(CarpetaTemporal, "respaldos");
        Directory.CreateDirectory(carpetaRespaldos);
        var resultado = await ActualizadorBase.MigrarConRespaldoPrevioParaServicio(
            fabrica,
            12,
            carpetaRespaldos,
            new RelojPrueba(Instante),
            ct);
        Assert.True(resultado.Exito, resultado.MensajeError);
        Assert.True(resultado.AplicoCambios);
        Assert.False(string.IsNullOrWhiteSpace(resultado.RutaRespaldoPrevio));

        var actualizador = new ActualizadorBase(fabrica);
        var versionFinal = await actualizador.ObtenerVersionActual(ct);
        Assert.Equal(12, versionFinal);

        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var repo = new CapacidadInstitucionalRepositorio(new ConsultaSql(fabrica));
        var todas = await repo.ListarTodas(ct);
        Assert.Equal(23, todas.Count);
        Assert.Equal(EstadoCapacidadInstitucional.Deshabilitada, todas.Single(c => c.Codigo == CodigosCapacidad.Presupuesto).Estado);
    }

    private async Task<(Guid UsuarioId, Guid SesionId)> CrearUsuarioConRolAsync(
        string nombreRol,
        string nombreUsuario,
        CancellationToken ct,
        string? hashClave = null)
    {
        using var conn = AbrirConexion();
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await conn.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = nombreRol },
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Operador', 'Integral', NULL,
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-12-14T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 'ACTIVO', 0, '2026-12-14'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-14T11:55:00.000Z', '127.0.0.1', 'Caja-01', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion = "1710034065",
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave = hashClave ?? "$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo",
                urId = Guid.CreateVersion7().ToString("D"),
                rolId,
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        return (usuarioId, sesionId);
    }

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
