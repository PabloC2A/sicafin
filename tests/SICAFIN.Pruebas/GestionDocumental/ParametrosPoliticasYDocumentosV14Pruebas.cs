using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.GestionDocumental;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.GestionDocumental;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Infraestructura;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.GestionDocumental;

/// <summary>
/// Pruebas reales contra SQLite3MC (v14) para parámetros institucionales desacoplados de normas,
/// políticas institucionales fuera de PLA, gestión documental financiera inmutable y migración v13 -> v14.
/// </summary>
public sealed class ParametrosPoliticasYDocumentosV14Pruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);

    public ParametrosPoliticasYDocumentosV14Pruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task ParametroInstitucionalVersionadoTienePrioridadSobreRegulacionSinArticulosNormativos()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consulta = new ConsultaSql(fabrica);
        var sesion = new SesionActual();

        var (usuarioId, sesionId) = await CrearUsuarioOperadorIntegralAsync("operador.par.v14", ct);
        using var ambito = SesionActual.Establecer(usuarioId, "operador.par.v14", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var repoParams = new ParametroInstitucionalRepositorio(consulta);
        var repoHistorial = new EventoOperacionRepositorio(consulta);
        var repoSesiones = new SesionUsuarioRepositorio(consulta);
        var servicio = new ServicioParametrosInstitucionales(
            ejecutor, repoParams, repoHistorial, repoSesiones, sesion, reloj);

        const string codigo = "PLAZO_DEVOLUCION_HABERES_SOCIO";
        var registro = await servicio.Registrar(new RegistrarParametroInstitucionalComando(
            Guid.CreateVersion7(),
            codigo,
            90,
            "DIAS_CALENDARIO",
            new DateOnly(2026, 1, 1),
            null,
            "Estatuto Caja Piloto Art. 14",
            null), ct);

        Assert.True(registro.EsExito, registro.EsFallo ? registro.Error.Mensaje : null);
        Assert.Equal(90, registro.Valor.Valor);

        // ParametrosVigentes debe resolver el valor institucional desde cfg_parametro_institucional
        var parametrosVigentes = new ParametrosVigentes(consulta);
        var resuelto = await parametrosVigentes.ObtenerVigente(codigo, new DateOnly(2026, 12, 14), ct);
        Assert.NotNull(resuelto);
        Assert.Equal(90, resuelto.Valor);
        Assert.Equal("DIAS_CALENDARIO", resuelto.Unidad);

        // Una nueva vigencia posterior debe prevalecer sin eliminar el histórico
        var registro2 = await servicio.Registrar(new RegistrarParametroInstitucionalComando(
            Guid.CreateVersion7(),
            codigo,
            60,
            "DIAS_CALENDARIO",
            new DateOnly(2026, 6, 1),
            null,
            "Reforma Estatuto 2026",
            null), ct);
        Assert.True(registro2.EsExito, registro2.EsFallo ? registro2.Error.Mensaje : null);

        var resueltoJunio = await parametrosVigentes.ObtenerVigente(codigo, new DateOnly(2026, 12, 14), ct);
        Assert.NotNull(resueltoJunio);
        Assert.Equal(60, resueltoJunio.Valor);

        var resueltoFebrero = await parametrosVigentes.ObtenerVigente(codigo, new DateOnly(2026, 2, 15), ct);
        Assert.NotNull(resueltoFebrero);
        Assert.Equal(90, resueltoFebrero.Valor);
    }

    [Fact]
    public async Task PoliticaInstitucionalYDocumentoFinancieroInmutableOperanSinPlaNiGobierno()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consulta = new ConsultaSql(fabrica);
        var sesion = new SesionActual();

        var (usuarioId, sesionId) = await CrearUsuarioOperadorIntegralAsync("operador.doc.v14", ct);
        using var ambito = SesionActual.Establecer(usuarioId, "operador.doc.v14", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var repoPoliticas = new PoliticaInstitucionalRepositorio(consulta);
        var repoDocs = new DocumentoFinancieroRepositorio(consulta);
        var repoHistorial = new EventoOperacionRepositorio(consulta);
        var repoSesiones = new SesionUsuarioRepositorio(consulta);

        var servicio = new ServicioPoliticasYDocumentosFinancieros(
            ejecutor, uow, repoPoliticas, repoDocs, repoHistorial, repoSesiones, sesion, reloj);

        // 1. Crear política de crédito fuera de PLA y sin gobierno
        var pol = await servicio.RegistrarPolitica(new RegistrarPoliticaInstitucionalComando(
            Guid.CreateVersion7(),
            "POL-CRE-2026",
            AmbitoPolitica.Credito,
            "Política Institucional de Crédito y Garantías",
            new DateOnly(2026, 1, 1),
            ResumenCambios: "Versión inicial desacoplada de PLA"), ct);
        Assert.True(pol.EsExito, pol.EsFallo ? pol.Error.Mensaje : null);
        Assert.Equal(1, pol.Valor.NumeroVersion);

        var ver2 = await servicio.RegistrarVersionPolitica(new RegistrarVersionPoliticaComando(
            Guid.CreateVersion7(),
            pol.Valor.PoliticaId,
            new DateOnly(2026, 7, 1),
            ResumenCambios: "Actualización de montos máximos"), ct);
        Assert.True(ver2.EsExito, ver2.EsFallo ? ver2.Error.Mensaje : null);
        Assert.Equal(2, ver2.Valor.NumeroVersion);

        using (var conn = AbrirConexion())
        {
            var manualesPla = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pla_manual_interno;");
            var organosGob = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM gob_organo;");
            Assert.Equal(0, manualesPla);
            Assert.Equal(0, organosGob);
        }

        // 2. Ciclo de vida documental financiero: Pagaré generado -> Pagaré firmado vinculado (sin sobrescribir original)
        var archivoOriginalId = await InsertarArchivoDigitalPruebaAsync(fabrica, "pagare-001-generado.pdf", usuarioId, ct);
        var archivoFirmadoId = await InsertarArchivoDigitalPruebaAsync(fabrica, "pagare-001-firmado.pdf", usuarioId, ct);
        var creditoId = Guid.CreateVersion7();

        var docGenerado = await servicio.RegistrarDocumentoFinanciero(new RegistrarDocumentoFinancieroComando(
            Guid.CreateVersion7(),
            archivoOriginalId,
            CategoriaDocumentoFinanciero.Pagare,
            OrigenDocumentoFinanciero.Generado,
            EstadoCicloDocumento.Generado,
            EntidadDocumentoFinanciero.Credito,
            creditoId,
            "PAG-2026-0001",
            "v1.0"), ct);
        Assert.True(docGenerado.EsExito, docGenerado.EsFallo ? docGenerado.Error.Mensaje : null);

        var docFirmado = await servicio.RegistrarVersionFirmada(new RegistrarVersionFirmadaDocumentoComando(
            Guid.CreateVersion7(),
            docGenerado.Valor.DocumentoId,
            archivoFirmadoId), ct);
        Assert.True(docFirmado.EsExito, docFirmado.EsFallo ? docFirmado.Error.Mensaje : null);
        Assert.Equal(docGenerado.Valor.DocumentoId, docFirmado.Valor.DocumentoOrigenId);
        Assert.Equal(EstadoCicloDocumento.Firmado, docFirmado.Valor.EstadoCiclo);

        var expediente = await servicio.ListarExpediente(EntidadDocumentoFinanciero.Credito, creditoId, ct);
        Assert.True(expediente.EsExito);
        Assert.Equal(2, expediente.Valor.Count);

        // 3. Defensa en profundidad en SQLite: prohibido sobrescribir archivo_id o eliminar documento
        using (var conn = AbrirConexion())
        {
            var exUpdate = await Assert.ThrowsAsync<SqliteException>(() =>
                conn.ExecuteAsync(new CommandDefinition(
                    "UPDATE doc_documento_financiero SET archivo_id = @nuevo WHERE documento_id = @id;",
                    new { nuevo = archivoFirmadoId.ToString("D"), id = docGenerado.Valor.DocumentoId.ToString("D") },
                    cancellationToken: ct)));
            Assert.Contains("E-DOC-INMUTABLE", exUpdate.Message, StringComparison.Ordinal);

            var exDelete = await Assert.ThrowsAsync<SqliteException>(() =>
                conn.ExecuteAsync(new CommandDefinition(
                    "DELETE FROM doc_documento_financiero WHERE documento_id = @id;",
                    new { id = docGenerado.Valor.DocumentoId.ToString("D") },
                    cancellationToken: ct)));
            Assert.Contains("E-SEG-002", exDelete.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task MigracionCifradaV13AV14ConservaIntegridadYCreaTablasDeParametrosPoliticasYDocumentos()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaCifrada = Path.Combine(CarpetaTemporal, "caja-cifrada-v13.db");
        const string clavePrueba = "ClaveLaboratorioMigracionV14#2026!";

        var esquemaV16 = RespaldoRestauracionPruebas.ConstruirEsquemaV16DesdeActual(
            LeerRecursoEmbebido("SICAFIN.Esquema.schema.sql"));
        var semilla = LeerRecursoEmbebido("SICAFIN.Esquema.semilla.sql");
        var corteV14 = esquemaV16.IndexOf("-- v14:", StringComparison.Ordinal);
        Assert.True(corteV14 > 0);
        var esquemaV13 = esquemaV16[..corteV14];

        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaCifrada, clavePrueba, esquemaV13, semilla, versionEsquema: 13);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = rutaCifrada,
                ClaveBase = clavePrueba,
                Proteccion = ProteccionClave.Ninguna,
            },
            SesionActual.ObtenerSesionSql);

        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);

        var carpetaRespaldos = Path.Combine(CarpetaTemporal, "respaldos-v14");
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

        using var conn = fabrica.Abrir();
        var tablasV14 = await conn.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'table'
              AND name IN ('cfg_parametro_institucional', 'doc_politica_institucional', 'doc_version_politica', 'doc_documento_financiero');
            """);
        Assert.Equal(4, tablasV14);
    }

    private static async Task<Guid> InsertarArchivoDigitalPruebaAsync(
        FabricaConexiones fabrica,
        string nombre,
        Guid usuarioId,
        CancellationToken ct)
    {
        using var conn = fabrica.Abrir();
        var archivoId = Guid.CreateVersion7();
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{archivoId}:{nombre}")));
        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella,
                tamano_bytes, registrado_en, registrado_por, politica_retencion_id
            ) VALUES (
                @id, @nombre, 'PAGARE', 'CONFIDENCIAL', @hash,
                128, @creadoEn, @creadoPor, '01920000-0000-7000-8000-0000000000b1'
            );
            """,
            new
            {
                id = archivoId.ToString("D"),
                nombre,
                hash,
                creadoEn = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                creadoPor = usuarioId.ToString("D"),
            },
            cancellationToken: ct));
        return archivoId;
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
                @personaId, 'N', 'C', @identificacion, 'Operadora', 'Integral', NULL,
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-12-14T08:00:00.000Z'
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
                identificacion = $"17{Random.Shared.Next(10000000, 99999999)}",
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

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
