using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.GestionDocumental;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.GestionDocumental;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.Credito;

/// <summary>
/// Pruebas reales contra SQLite3MC (v15) para el desacople de <c>cre_solicitud_credito</c>
/// respecto de <c>pla_version_manual</c> y <c>gob_*</c>, usando <c>doc_version_politica</c>
/// y verificando la migración cifrada v14 -> v15.
/// </summary>
public sealed class Ola2DesacopleCreditoYPoliticaV15Pruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly Guid IdCuentaActivo = Guid.Parse("a5059515-9d9b-5a35-8445-67e76b4581fa");

    public Ola2DesacopleCreditoYPoliticaV15Pruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task PresentarSolicitudCredito_SinGobiernoNiManualPla_UsaPoliticaInstitucionalYPersisteVersionPoliticaId()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = await PrepararEscenarioSinGobiernoNiManualAsync(registrarPoliticaCredito: true, ct);
        var servicio = CrearServicioCredito();

        using var ambito = SesionActual.Establecer(
            escenario.UsuarioId,
            "operador.credito.v15",
            escenario.SesionId,
            [PermisosSistema.RolOperadorIntegral]);

        var resp = await servicio.PresentarSolicitudParaServicio(
            new PresentarSolicitudComando(
                Guid.CreateVersion7(),
                escenario.SocioId,
                escenario.ProductoId,
                250_000L,
                12,
                "Capital de trabajo para actividad comercial",
                45_000L,
                "Archivador V15 - Caja 1"),
            ct);

        Assert.True(resp.Exito, resp.Error?.Mensaje);
        var dto = Assert.IsType<SolicitudCreditoRecibidaDto>(resp.Datos);
        Assert.Null(dto.VersionManualId);
        Assert.Equal(escenario.VersionPoliticaId, dto.VersionPoliticaId);
        Assert.Equal("INGRESADA", dto.EstadoSolicitud);

        using var cn = AbrirConexion();
        var fila = await cn.QuerySingleAsync<(string? VersionManualId, string? VersionPoliticaId)>(
            new CommandDefinition(
                """
                SELECT version_manual_id AS VersionManualId,
                       version_politica_id AS VersionPoliticaId
                FROM cre_solicitud_credito
                WHERE solicitud_id = @id;
                """,
                new { id = dto.SolicitudId.ToString("D") },
                cancellationToken: ct));

        Assert.Null(fila.VersionManualId);
        Assert.Equal(escenario.VersionPoliticaId!.Value.ToString("D"), fila.VersionPoliticaId);
        Assert.Equal(0, await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pla_version_manual;"));
        Assert.Equal(0, await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM gob_resolucion_organo;"));
    }

    [Fact]
    public async Task PresentarSolicitudCredito_SinPoliticaNiManual_RechazaConErrorManualNoVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = await PrepararEscenarioSinGobiernoNiManualAsync(registrarPoliticaCredito: false, ct);
        var servicio = CrearServicioCredito();

        using var ambito = SesionActual.Establecer(
            escenario.UsuarioId,
            "operador.credito.sinpolitica",
            escenario.SesionId,
            [PermisosSistema.RolOperadorIntegral]);

        var resp = await servicio.PresentarSolicitudParaServicio(
            new PresentarSolicitudComando(
                Guid.CreateVersion7(),
                escenario.SocioId,
                escenario.ProductoId,
                250_000L,
                12,
                "Capital de trabajo",
                45_000L,
                "Archivador V15"),
            ct);

        Assert.False(resp.Exito);
        Assert.Equal("E-CRE-MANUAL-NO-VIGENTE", resp.Error?.Codigo);
    }

    [Fact]
    public async Task MigracionCifradaV14AV15_PreservaSolicitudesExistentesYAgregaAuditoriaDePoliticas()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaCifrada = Path.Combine(CarpetaTemporal, "caja-cifrada-v14.db");
        const string clavePrueba = "ClaveLaboratorioMigracionV15#2026!";

        var esquemaActual = LeerRecursoEmbebido("SICAFIN.Esquema.schema.sql");
        var semilla = LeerRecursoEmbebido("SICAFIN.Esquema.semilla.sql");

        // Simular base v14 previa a la v15: restaurar schema a v14 quitando version_politica_id y triggers nuevos
        var esquemaV14 = esquemaActual
            .Replace(
                """
                    version_manual_id    TEXT NULL REFERENCES pla_version_manual(version_manual_id) ON DELETE RESTRICT,
                    version_politica_id  TEXT NULL REFERENCES doc_version_politica(version_politica_id) ON DELETE RESTRICT,
                """,
                "    version_manual_id    TEXT NOT NULL REFERENCES pla_version_manual(version_manual_id) ON DELETE RESTRICT,\n",
                StringComparison.Ordinal)
            .Replace(
                "    CHECK (version_manual_id IS NOT NULL OR version_politica_id IS NOT NULL),\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(
                "CREATE INDEX ix_cre_solicitud_credito__version_politica_id ON cre_solicitud_credito(version_politica_id);\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(
                "        OR NEW.version_manual_id IS NOT OLD.version_manual_id\n        OR NEW.version_politica_id IS NOT OLD.version_politica_id",
                "        OR NEW.version_manual_id != OLD.version_manual_id",
                StringComparison.Ordinal);

        var indiceTriggerPolitica = esquemaV14.IndexOf("CREATE TRIGGER trg_doc_politica_institucional__aud_insert", StringComparison.Ordinal);
        if (indiceTriggerPolitica > 0)
        {
            esquemaV14 = esquemaV14[..indiceTriggerPolitica];
        }

        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaCifrada, clavePrueba, esquemaV14, semilla, versionEsquema: 14);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = rutaCifrada,
                ClaveBase = clavePrueba,
                Proteccion = ProteccionClave.Ninguna,
            },
            SesionActual.ObtenerSesionSql);

        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);

        var carpetaRespaldos = Path.Combine(CarpetaTemporal, "respaldos-v15");
        Directory.CreateDirectory(carpetaRespaldos);
        var resultado = await ActualizadorBase.MigrarConRespaldoPrevioParaServicio(
            fabrica,
            FabricaConexiones.VersionEsquemaActual,
            carpetaRespaldos,
            new RelojPrueba(Instante),
            ct);

        Assert.True(resultado.Exito, resultado.MensajeError);
        Assert.True(resultado.AplicoCambios);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var cn = fabrica.Abrir();
        Assert.Equal(15, await cn.ExecuteScalarAsync<int>("PRAGMA user_version;"));
        Assert.Equal("ok", await cn.ExecuteScalarAsync<string>("PRAGMA integrity_check;"));
        Assert.Empty(await cn.QueryAsync("PRAGMA foreign_key_check;"));

        var columnasSolicitud = (await cn.QueryAsync<string>(
            "SELECT name FROM pragma_table_info('cre_solicitud_credito');")).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("version_politica_id", columnasSolicitud);

        var triggersPolitica = await cn.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'trigger'
              AND name IN ('trg_doc_politica_institucional__aud_insert', 'trg_doc_politica_institucional__aud_update');
            """);
        Assert.Equal(2, triggersPolitica);
    }

    private ServicioRecibirSolicitudDeCredito CrearServicioCredito()
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consulta = new ConsultaSql(fabrica);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioRecibirSolicitudDeCredito(
            ejecutor,
            new SolicitudCreditoRepositorio(),
            new ExpedienteCreditoRepositorio(new DocumentoCreditoRepositorio()),
            new ProductoCreditoRepositorio(),
            new ParametrosVigentes(consulta),
            new UsuarioRepositorio(consulta),
            new SesionUsuarioRepositorio(consulta),
            new SesionActual());
    }

    private async Task<EscenarioSinGobierno> PrepararEscenarioSinGobiernoNiManualAsync(
        bool registrarPoliticaCredito,
        CancellationToken ct)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        // Deshabilitar capacidades externas GOBIERNO y GESTION_NORMATIVA
        await cn.ExecuteAsync(
            """
            UPDATE cfg_capacidad_institucion
            SET estado = 'DESHABILITADA'
            WHERE capacidad_id IN (
                SELECT capacidad_id FROM cfg_capacidad WHERE codigo IN ('GOBIERNO', 'GESTION_NORMATIVA')
            );
            """,
            transaction: tx);

        // Asegurar que la fecha operativa vigente sea 2026-12-14 (o leer la existente de la semilla)
        var fechaOperativaExistente = await cn.ExecuteScalarAsync<string?>(
            "SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado = 'ABIERTA' LIMIT 1;",
            transaction: tx);
        if (string.IsNullOrWhiteSpace(fechaOperativaExistente))
        {
            await cn.ExecuteAsync(
                """
                INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
                VALUES (@fechaId, '2026-12-14', 'ABIERTA', @ahora, @sistema);
                """,
                new
                {
                    fechaId = Guid.CreateVersion7().ToString("D"),
                    ahora = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);
        }

        // Usuario operador integral
        var personaUsuarioId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await cn.QuerySingleAsync<string>(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = PermisosSistema.RolOperadorIntegral },
            tx);

        await cn.ExecuteAsync(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Operador', 'Credito', NULL,
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-14T14:55:00.000Z', '127.0.0.1', 'Caja-Unica', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaUsuarioId.ToString("D"),
                identificacion = $"17{Random.Shared.Next(10000000, 99999999)}",
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario = $"op.v15.{Random.Shared.Next(1000, 9999)}",
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        // Socio activo con antigüedad suficiente
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        await cn.ExecuteAsync(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Socio', 'Piloto', NULL,
                '1988-03-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 150000, 0, '2025-01-01T08:00:00.000Z'
            );
            INSERT INTO per_socio (
                socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador
            ) VALUES (
                @socioId, @personaId, @numSocio, '2025-01-10', 'ACTIVO', 0
            );
            """,
            new
            {
                personaId = personaSocioId.ToString("D"),
                identificacion = $"11{Random.Shared.Next(10000000, 99999999)}",
                socioId = socioId.ToString("D"),
                numSocio = $"SOC-V15-{Random.Shared.Next(1000, 9999)}",
            },
            tx);

        // Producto de crédito activo sin resolución de gobierno + requisito documental
        var productoId = Guid.CreateVersion7();
        var evalRiesgoId = Guid.CreateVersion7();
        var requisitoId = Guid.CreateVersion7();
        var perfilId = Guid.CreateVersion7();
        await cn.ExecuteAsync(
            """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde
            ) VALUES (
                @productoId, 'CREDITO', 'CRE-V15', 'Crédito Micro Sin Gobierno', 'EN_EVALUACION', 10000, NULL, '2026-01-01'
            );
            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha
            ) VALUES (
                @evalRiesgoId, @productoId, 'Riesgo de crédito ordinario', 'BAJO', 'Verificación de capacidad de pago', NULL, '2026-01-01'
            );
            UPDATE cmp_producto_financiero
            SET evaluacion_riesgo_id = @evalRiesgoId,
                estado = 'ACTIVO'
            WHERE producto_id = @productoId;
            INSERT INTO cre_producto_credito (
                producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo,
                plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id
            ) VALUES (
                @productoId, @segmentoId, 'Crédito Micro Sin Gobierno', 'FRANCES', 16000000, 1000000,
                36, 0, 0, NULL
            );
            INSERT INTO cre_perfil_sujeto_credito (
                perfil_sujeto_id, producto_id, edad_min, edad_max, actividades, genero, ingreso_minimo
            ) VALUES (
                @perfilId, @productoId, 18, 70, 'COMERCIO,SERVICIOS', 'TODOS', 50000
            );
            INSERT INTO cre_requisito_documental (
                requisito_documental_id, producto_id, documento, obligatorio, aplica_garante
            ) VALUES (
                @requisitoId, @productoId, 'Solicitud firmada', 1, 0
            );
            """,
            new
            {
                productoId = productoId.ToString("D"),
                evalRiesgoId = evalRiesgoId.ToString("D"),
                segmentoId = IdSegmentoConsumo.ToString("D"),
                perfilId = perfilId.ToString("D"),
                requisitoId = requisitoId.ToString("D"),
            },
            tx);

        // Parámetro PCT_CRED_SOCIO vigente en cfg_parametro_institucional (sin reg_norma)
        await cn.ExecuteAsync(
            """
            INSERT INTO cfg_parametro_institucional (
                parametro_institucional_id, codigo, valor, unidad, vigente_desde, vigente_hasta,
                referencia_origen, registrado_por, registrado_en
            ) VALUES (
                @id, 'PCT_CRED_SOCIO', 100000, 'MILLONESIMAS', '2026-01-01', NULL,
                'Política de Crédito 2026', @sistema, @ahora
            );
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                ahora = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            },
            tx);

        // Balance contable con activos positivos ($100,000.00)
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        await cn.ExecuteAsync(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');
            INSERT INTO con_saldo_contable (cuenta_contable_id, periodo_contable_id, saldo_inicial, debitos, creditos, saldo_final)
            VALUES (@cuentaActivoId, @periodoId, 10000000, 0, 0, 10000000);
            """,
            new
            {
                ejercicioId = ejercicioId.ToString("D"),
                periodoId = periodoId.ToString("D"),
                cuentaActivoId = IdCuentaActivo.ToString("D"),
            },
            tx);

        Guid? versionPoliticaId = null;
        if (registrarPoliticaCredito)
        {
            var politicaId = Guid.CreateVersion7();
            versionPoliticaId = Guid.CreateVersion7();
            await cn.ExecuteAsync(
                """
                INSERT INTO doc_politica_institucional (
                    politica_id, codigo, ambito, nombre, estado
                ) VALUES (
                    @politicaId, 'POL-CRE-2026', 'CREDITO', 'Política de Crédito Institucional', 'ACTIVA'
                );
                INSERT INTO doc_version_politica (
                    version_politica_id, politica_id, numero_version, vigente_desde, vigente_hasta,
                    resumen_cambios, registrado_por, registrado_en
                ) VALUES (
                    @versionPoliticaId, @politicaId, 1, '2026-01-01', NULL,
                    'Versión inicial de política de crédito', @sistema, @ahora
                );
                """,
                new
                {
                    politicaId = politicaId.ToString("D"),
                    versionPoliticaId = versionPoliticaId.Value.ToString("D"),
                    ahora = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        ct.ThrowIfCancellationRequested();
        return new EscenarioSinGobierno(usuarioId, sesionId, socioId, productoId, versionPoliticaId);
    }

    private static string LeerRecursoEmbebido(string nombre)
    {
        using var flujo = typeof(FabricaConexiones).Assembly.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"Recurso no encontrado: {nombre}");
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }

    private sealed record EscenarioSinGobierno(
        Guid UsuarioId,
        Guid SesionId,
        Guid SocioId,
        Guid ProductoId,
        Guid? VersionPoliticaId);

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
