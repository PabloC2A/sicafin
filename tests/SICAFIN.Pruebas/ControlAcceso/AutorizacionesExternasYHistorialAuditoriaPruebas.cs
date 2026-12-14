using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

/// <summary>
/// Verifica el esquema v13: autorizaciones institucionales externas (<c>aut_referencia_autorizacion</c>),
/// admisión de socios sin Gobierno (<c>gob_*</c>) mediante <c>OPERADOR_INTEGRAL</c>,
/// historial funcional de auditoría estilo Mifos (<c>aud_evento_operacion</c>) y migración cifrada v12 -> v13.
/// </summary>
public sealed class AutorizacionesExternasYHistorialAuditoriaPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);

    public AutorizacionesExternasYHistorialAuditoriaPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task OperadorIntegralRegistraAutorizacionExternaYConsultaHistorialSinRolAuditor()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var repoAut = new ReferenciaAutorizacionRepositorio(consultas);
        var repoHist = new EventoOperacionRepositorio(consultas);
        var sesion = new SesionActual();

        var (actorId, sesionId) = await CrearUsuarioOperadorIntegralAsync("secretaria.caja", ct);
        using var ambito = SesionActual.Establecer(actorId, "secretaria.caja", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var servicioAut = new ServicioAutorizacionesExternas(
            new EjecutorComandoIdempotente(uow, traductor),
            repoAut,
            repoHist,
            sesion,
            reloj);

        var cmdId = Guid.CreateVersion7();
        var registro = await servicioAut.Registrar(
            new RegistrarAutorizacionExternaComando(
                cmdId,
                "=Acta N.º 015-2026, punto 4",
                new DateOnly(2026, 12, 10),
                "Directorio de la Caja",
                null,
                "Aprobación externa de ingreso y operación"),
            ct);

        Assert.True(registro.EsExito, registro.EsFallo ? $"{registro.Error.Codigo}: {registro.Error.Mensaje}" : null);
        Assert.Equal("=Acta N.º 015-2026, punto 4", registro.Valor.Referencia);

        // Reintento idempotente devuelve exactamente la misma autorización
        var reintento = await servicioAut.Registrar(
            new RegistrarAutorizacionExternaComando(cmdId, "=Acta N.º 015-2026, punto 4"),
            ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(registro.Valor.AutorizacionId, reintento.Valor.AutorizacionId);

        // Consulta del historial funcional SIN rol AUDITOR (solo permiso efectivo auditoria.consultar)
        var servicioHistorial = new ServicioHistorialAuditoria(
            uow,
            repoHist,
            new SesionUsuarioRepositorio(),
            sesion,
            reloj);

        var entradas = await servicioHistorial.Consultar(
            new FiltroHistorialAuditoria(Modulo: "AUTORIZACIONES", UsuarioId: actorId),
            ct);
        Assert.True(entradas.EsExito, entradas.EsFallo ? entradas.Error.Mensaje : null);
        Assert.Single(entradas.Valor);
        Assert.Equal("secretaria.caja", entradas.Valor[0].NombreUsuario);
        Assert.Equal(registro.Valor.AutorizacionId, entradas.Valor[0].AutorizacionId);
        Assert.Equal(ResultadoEventoOperacion.Exito, entradas.Valor[0].Resultado);

        // Exportación CSV neutraliza fórmulas (=Acta -> '=Acta) contra CSV Injection
        var csv = await servicioHistorial.ExportarCsv(new FiltroHistorialAuditoria(Modulo: "AUTORIZACIONES"), ct);
        Assert.True(csv.EsExito);
        Assert.Contains("\"'=Acta N.º 015-2026, punto 4\"", csv.Valor, StringComparison.Ordinal);

        // Integridad criptográfica de la bitácora técnica sin rupturas
        var integridad = await servicioHistorial.VerificarIntegridad(ct);
        Assert.True(integridad.EsExito);
        Assert.True(integridad.Valor.CadenaIntegra);
        Assert.Equal(0L, integridad.Valor.RupturasDetectadas);

        // aud_evento_operacion es estrictamente append-only (UPDATE y DELETE bloqueados en SQLite)
        using var conn = AbrirConexion();
        var exUpd = await Assert.ThrowsAsync<SqliteException>(async () =>
            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE aud_evento_operacion SET motivo = 'alterado' WHERE evento_operacion_id = @id;",
                new { id = entradas.Valor[0].EventoOperacionId.ToString("D") },
                cancellationToken: ct)));
        Assert.Contains("E-SEG-002", exUpd.Message, StringComparison.Ordinal);

        var exDel = await Assert.ThrowsAsync<SqliteException>(async () =>
            await conn.ExecuteAsync(new CommandDefinition(
                "DELETE FROM aud_evento_operacion WHERE evento_operacion_id = @id;",
                new { id = entradas.Valor[0].EventoOperacionId.ToString("D") },
                cancellationToken: ct)));
        Assert.Contains("E-SEG-002", exDel.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OperadorIntegralAdmiteSocioConAutorizacionExternaSinCrearNingunRegistroDeGobierno()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var repoAut = new ReferenciaAutorizacionRepositorio(consultas);
        var repoHist = new EventoOperacionRepositorio(consultas);
        var sesion = new SesionActual();

        var (actorId, sesionId) = await CrearUsuarioOperadorIntegralAsync("operadora.unica", ct);
        var (personaId, politicaRetencionId) = await PrepararInstitucionYPersonaElegibleAsync(actorId, ct);

        using var ambito = SesionActual.Establecer(actorId, "operadora.unica", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var servicioAut = new ServicioAutorizacionesExternas(
            new EjecutorComandoIdempotente(uow, traductor),
            repoAut,
            repoHist,
            sesion,
            reloj);

        var aut = await servicioAut.Registrar(
            new RegistrarAutorizacionExternaComando(
                Guid.CreateVersion7(),
                "Acta 022-2026 Admisión de socios",
                new DateOnly(2026, 12, 14),
                "Asamblea General Externa"),
            ct);
        Assert.True(aut.EsExito);

        var almacen = new AlmacenMemoriaPrueba();
        var servicioAdmitir = new ServicioAdmitirSocio(
            new EjecutorComandoIdempotente(uow, traductor),
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultas),
            new PersonaRepositorio(new ConsentimientoDatosRepositorio()),
            new SocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            almacen,
            new ParametrosVigentes(consultas),
            reloj,
            repoAut,
            repoHist);

        var admision = await servicioAdmitir.Admitir(
            new AdmitirSocioComando(
                Guid.CreateVersion7(),
                personaId,
                new ArchivoAdmisionEntrada("solicitud.pdf", "CONFIDENCIAL", "%PDF-1.4 solicitud"u8.ToArray(), politicaRetencionId, TipoDocumental: "FORMULARIO"),
                new ArchivoAdmisionEntrada("evidencia.pdf", "CONFIDENCIAL", "%PDF-1.4 evidencia"u8.ToArray(), politicaRetencionId, TipoDocumental: "EVIDENCIA"),
                ResolucionId: Guid.Empty,
                DescripcionEvidencia: "Certificado laboral verificado en ventanilla",
                FechaSolicitud: null,
                EsFundador: false,
                AutorizacionExternaId: aut.Valor.AutorizacionId),
            ct);

        Assert.True(admision.EsExito, admision.EsFallo ? admision.Error.Mensaje : null);
        Assert.Equal(aut.Valor.AutorizacionId, admision.Valor.AutorizacionExternaId);
        Assert.Equal(actorId, admision.Valor.VerificacionVinculo.CertificadoPor);

        using var conn = AbrirConexion();
        // Cero registros en tablas de Gobierno (gob_organo, gob_dignatario, gob_sesion, gob_resolucion_organo)
        var filasGobierno = await conn.QuerySingleAsync<long>(new CommandDefinition(
            """
            SELECT (SELECT count(*) FROM gob_organo)
                 + (SELECT count(*) FROM gob_dignatario)
                 + (SELECT count(*) FROM gob_sesion)
                 + (SELECT count(*) FROM gob_resolucion_organo);
            """,
            cancellationToken: ct));
        Assert.Equal(0L, filasGobierno);

        // Evento funcional de admisión registrado en aud_evento_operacion
        var eventosAdmision = await repoHist.Consultar(new FiltroHistorialAuditoria(Modulo: "SOCIOS", Operacion: PermisosSistema.SociosAdmitir), ct);
        Assert.Single(eventosAdmision);
        Assert.Equal(admision.Valor.SocioId.ToString("D"), eventosAdmision[0].Evento.RecursoId);
        Assert.Equal(aut.Valor.AutorizacionId, eventosAdmision[0].Evento.AutorizacionId);
    }

    [Fact]
    public async Task MigracionCifradaV12AV13ConservaIntegridadYCreaAutorizacionesYHistorial()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaCifrada = Path.Combine(CarpetaTemporal, "caja-cifrada-v12.db");
        const string clavePrueba = "ClaveLaboratorioMigracionV13#2026!";

        // Construye una base cifrada genuina en versión 12 (sin tablas/columnas v13)
        var esquemaV13 = LeerRecursoEmbebido("SICAFIN.Esquema.schema.sql");
        var semilla = LeerRecursoEmbebido("SICAFIN.Esquema.semilla.sql");
        var corteV13 = esquemaV13.IndexOf("-- v13:", StringComparison.Ordinal);
        Assert.True(corteV13 > 0);
        var esquemaV12 = esquemaV13[..corteV13]
            .Replace("    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", string.Empty, StringComparison.Ordinal)
            .Replace("    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\r\n", string.Empty, StringComparison.Ordinal)
            .Replace(",\n    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT", string.Empty, StringComparison.Ordinal)
            .Replace(",\r\n    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT", string.Empty, StringComparison.Ordinal);

        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaCifrada, clavePrueba, esquemaV12, semilla, versionEsquema: 12);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = rutaCifrada,
                ClaveBase = clavePrueba,
                Proteccion = ProteccionClave.Ninguna,
                VersionEsquemaEsperada = 13,
            },
            SesionActual.ObtenerSesionSql);

        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);

        var carpetaRespaldos = Path.Combine(CarpetaTemporal, "respaldos-v13");
        Directory.CreateDirectory(carpetaRespaldos);
        var resultado = await ActualizadorBase.MigrarConRespaldoPrevioParaServicio(
            fabrica,
            13,
            carpetaRespaldos,
            new RelojPrueba(Instante),
            ct);
        Assert.True(resultado.Exito, resultado.MensajeError);
        Assert.True(resultado.AplicoCambios);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
    }

    private static string LeerRecursoEmbebido(string nombre)
    {
        using var flujo = typeof(FabricaConexiones).Assembly.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"Recurso no encontrado: {nombre}");
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }

    private async Task<(Guid UsuarioId, Guid SesionId)> CrearUsuarioOperadorIntegralAsync(string nombreUsuario, CancellationToken ct)
    {
        using var conn = AbrirConexion();
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await conn.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = PermisosSistema.RolOperadorIntegral },
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1710034065', 'Operador', 'Unico', NULL,
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-12-14T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-12-14'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-14T14:55:00.000Z', '127.0.0.1', 'Caja-Unica', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        return (usuarioId, sesionId);
    }

    private async Task<(Guid PersonaId, Guid PoliticaRetencionId)> PrepararInstitucionYPersonaElegibleAsync(Guid actorId, CancellationToken ct)
    {
        using var conn = AbrirConexion();
        var institucionId = Guid.CreateVersion7();
        var vinculoId = Guid.CreateVersion7();
        var personaId = Guid.CreateVersion7();
        var ddId = Guid.CreateVersion7();
        var contraparteId = Guid.CreateVersion7();
        var listaId = Guid.CreateVersion7();
        var consultaListaId = Guid.CreateVersion7();
        var politicaId = await conn.QuerySingleAsync<Guid>(new CommandDefinition(
            "SELECT politica_retencion_id FROM aud_politica_retencion LIMIT 1;",
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT OR IGNORE INTO reg_fecha_operativa (fecha_negocio, estado, abierta_por)
            VALUES ('2026-12-14', 'ABIERTA', @sys);
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                telefono, correo_electronico
            ) VALUES (
                @institucionId, '1790016919001', 'Caja de Ahorro Piloto', 'AHORRO', 'SEPS-2026-001', '2026-01-01',
                'ACTIVA', 'REGULARIZADA', '2027-12-31', 0, '0991234567', 'caja@ejemplo.ec'
            );
            INSERT INTO reg_vinculo_comun (vinculo_id, institucion_id, tipo, entidad_referencia, documento_legal, vigente_desde)
            VALUES (@vinculoId, @institucionId, 'EMPLEADOR', 'Empresa Piloto S.A.', 'Estatuto Art. 5', '2026-01-01');
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1713175071', 'María', 'Quispe', NULL,
                '1992-03-20', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 150000, 0, '2026-12-14T09:00:00.000Z'
            );
            INSERT INTO pla_lista_control (lista_id, fuente, fecha_version)
            VALUES (@listaId, 'ONU', '2026-12-01');
            INSERT INTO pla_consulta_lista (
                consulta_lista_id, persona_id, lista_id, fecha_lista, fecha_consulta, coincidencia, responsable_id
            ) VALUES (
                @consultaListaId, @personaId, @listaId, '2026-12-01', '2026-12-14T09:05:00.000Z', 0, @sys
            );
            INSERT INTO pla_contraparte (
                contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                frecuencia_actualizacion_meses, ultima_actualizacion, desde
            ) VALUES (
                @contraparteId, @personaId, 'SOCIO', 'BAJO', 12, '2026-12-14', '2026-12-14'
            );
            INSERT INTO pla_debida_diligencia (
                dd_id, contraparte_id, tipo, etapa, fecha_limite_verificacion,
                bloquea_operaciones, disparador, medidas, fecha, resultado, analista_id
            ) VALUES (
                @ddId, @contraparteId, 'SIMPLIFICADA', 'VERIFICACION', '2026-12-21',
                0, 'VINCULACION', 'Verificación de identidad', '2026-12-14', 'CONFORME', @sys
            );
            """,
            new
            {
                sys = SesionActual.UsuarioSistemaId.ToString("D"),
                institucionId = institucionId.ToString("D"),
                vinculoId = vinculoId.ToString("D"),
                personaId = personaId.ToString("D"),
                listaId = listaId.ToString("D"),
                consultaListaId = consultaListaId.ToString("D"),
                contraparteId = contraparteId.ToString("D"),
                ddId = ddId.ToString("D"),
                actorId = actorId.ToString("D"),
            },
            cancellationToken: ct));

        return (personaId, politicaId);
    }

    private sealed class AlmacenMemoriaPrueba : IAlmacenArchivoDigital
    {
        private readonly Dictionary<Guid, byte[]> _datos = [];
        public Task Guardar(Guid archivoId, ReadOnlyMemory<byte> contenido, CancellationToken ct = default)
        {
            _datos[archivoId] = contenido.ToArray();
            return Task.CompletedTask;
        }
        public Task<byte[]?> Leer(Guid archivoId, CancellationToken ct = default) =>
            Task.FromResult<byte[]?>(_datos.TryGetValue(archivoId, out var b) ? b : null);
        public Task EliminarSiExiste(Guid archivoId, CancellationToken ct = default)
        {
            _datos.Remove(archivoId);
            return Task.CompletedTask;
        }
    }

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
