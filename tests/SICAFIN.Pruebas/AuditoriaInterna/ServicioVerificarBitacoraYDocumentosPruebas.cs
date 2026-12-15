using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.AuditoriaInterna;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.AuditoriaInterna;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.AuditoriaInterna;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-118")]
public sealed class ServicioVerificarBitacoraYDocumentosPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid PoliticaRetencionBitacora = Guid.Parse("01920000-0000-7000-8000-0000000000b1");
    private DateOnly? _fechaSemillaCache;
    private DateOnly FechaSemilla => _fechaSemillaCache ??= ResolverFechaSemilla();
    private DateTimeOffset InstanteEmision => new(FechaSemilla.AddDays(1).ToDateTime(new TimeOnly(23, 59, 0)), TimeSpan.Zero);

    private DateOnly ResolverFechaSemilla()
    {
        using var cn = AbrirConexion();
        var fecha = cn.ExecuteScalar<string>("SELECT substr(MIN(fecha_hora_utc), 1, 10) FROM aud_bitacora_auditoria;");
        return DateOnly.ParseExact(fecha!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    public ServicioVerificarBitacoraYDocumentosPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-118/CA-1")]
    [Trait("Criterio", "SCRUM-118/CA-3")]
    public async Task FlujoPrincipal_BitacoraSellosYMuestraDocumentosIntegros_DevuelveDictamenPositivo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var almacen = new AlmacenArchivoDigitalLocal(CarpetaArchivos());

        var sellado = await SellarBitacoraSembradaAsync(almacen, ct);
        Assert.True(sellado.Exito);

        var contenidoDoc = "Acta de arqueo mensual verificada."u8.ToArray();
        var archivoAdicionalId = await SembrarArchivoConContenidoAsync(
            almacen,
            "acta_arqueo_verificada.pdf",
            "ACTA",
            contenidoDoc,
            ct);

        var servicio = CrearServicio(almacen);
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioVerificarBitacoraYDocumentos.RolAuditor]);

        var res = await servicio.Verificar(new VerificarBitacoraYDocumentosConsulta(), ct);

        Assert.True(res.EsExito);
        var dictamen = res.Valor;
        Assert.True(dictamen.EsIntegro);
        Assert.True(dictamen.CadenaBitacoraIntegra);
        Assert.True(dictamen.VistaCadenaRotaVacia);
        Assert.True(dictamen.SellosIntegros);
        Assert.True(dictamen.DocumentosIntegros);
        Assert.True(dictamen.CantidadEventosVerificados >= 629);
        Assert.Equal(1L, dictamen.PrimerEventoId);
        Assert.Equal(1L, dictamen.CantidadSellosVerificados);
        Assert.True(dictamen.Sellos[0].Integro);
        Assert.Equal(2L, dictamen.CantidadDocumentosVerificados);
        Assert.All(dictamen.Documentos, d =>
        {
            Assert.True(d.ExisteEnDisco);
            Assert.True(d.Integro);
            Assert.Null(d.Motivo);
        });
        Assert.Contains(dictamen.Documentos, d => d.ArchivoId == archivoAdicionalId);

        using var cn = AbrirConexion();
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-118/CA-1")]
    public async Task Verificar_AlteracionesEnBitacoraSelloODocumento_DetectaInconsistencias()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var almacen = new AlmacenArchivoDigitalLocal(CarpetaArchivos());

        var contenidoOriginal = "Respaldo original firmado."u8.ToArray();
        var archivoAlteradoId = await SembrarArchivoConContenidoAsync(
            almacen,
            "respaldo_alterado.pdf",
            "EVIDENCIA",
            contenidoOriginal,
            ct);
        var archivoFaltanteId = await SembrarArchivoConContenidoAsync(
            almacen,
            "respaldo_faltante.pdf",
            "EVIDENCIA",
            "Contenido temporal."u8.ToArray(),
            ct);

        // Alteramos el binario en disco conservando el mismo tamaño para probar huella SHA-256.
        await almacen.EliminarSiExiste(archivoAlteradoId, ct);
        await almacen.Guardar(archivoAlteradoId, "Respaldo ALTERADO firmado."u8.ToArray(), ct);
        await almacen.EliminarSiExiste(archivoFaltanteId, ct);

        // Simulamos manipulación directa en la tabla de bitácora (retirando el trigger solo en la copia temporal).
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                DROP TRIGGER trg_aud_bitacora_auditoria__solo_insercion;
                UPDATE aud_bitacora_auditoria
                SET hash_actual = @hashFalso
                WHERE evento_id = 10;
                """,
                new { hashFalso = new string('f', 64) });
        }

        var servicio = CrearServicio(almacen);
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioVerificarBitacoraYDocumentos.RolAuditor]);

        var res = await servicio.Verificar(
            new VerificarBitacoraYDocumentosConsulta(
                EventoDesde: 1,
                EventoHasta: 15,
                ArchivoIds: [archivoAlteradoId, archivoFaltanteId],
                VerificarSellos: false),
            ct);

        Assert.True(res.EsExito);
        var dictamen = res.Valor;
        Assert.False(dictamen.EsIntegro);
        Assert.False(dictamen.CadenaBitacoraIntegra);
        Assert.False(dictamen.VistaCadenaRotaVacia);
        Assert.False(dictamen.DocumentosIntegros);
        Assert.Contains(10L, dictamen.EventosEnVistaCadenaRota);
        Assert.Contains(dictamen.InconsistenciasCadena, i =>
            i.EventoId == 10L && i.Motivo == VerificadorIntegridadAuditoria.MotivoHashInconsistente);
        Assert.Contains(dictamen.InconsistenciasCadena, i =>
            i.EventoId == 11L && i.Motivo == VerificadorIntegridadAuditoria.MotivoEnlaceRoto);

        var docAlterado = Assert.Single(dictamen.Documentos, d => d.ArchivoId == archivoAlteradoId);
        Assert.True(docAlterado.ExisteEnDisco);
        Assert.False(docAlterado.Integro);
        Assert.Equal(VerificadorIntegridadAuditoria.MotivoHuellaSha256Inconsistente, docAlterado.Motivo);

        var docFaltante = Assert.Single(dictamen.Documentos, d => d.ArchivoId == archivoFaltanteId);
        Assert.False(docFaltante.ExisteEnDisco);
        Assert.False(docFaltante.Integro);
        Assert.Equal(VerificadorIntegridadAuditoria.MotivoArchivoNoEncontradoEnDisco, docFaltante.Motivo);

        // Verificación pura de dominio de ArchivoDigital y SelloBitacora.
        var archivoDom = ArchivoDigital.CrearValidandoContenido(
            Guid.CreateVersion7(),
            "prueba.bin",
            "EVIDENCIA",
            "INTERNA",
            huellaInformada: null,
            contenidoOriginal.Length,
            contenidoOriginal,
            InstanteEmision,
            UsuarioSistema,
            PoliticaRetencionBitacora).Valor;
        Assert.True(archivoDom.VerificarIntegridad(contenidoOriginal));
        Assert.False(archivoDom.VerificarIntegridad("Respaldo ALTERADO firmado."u8));

        var ev1 = new EventoBitacora(
            1,
            SesionSistema,
            PoliticaRetencionBitacora,
            InstanteEmision,
            "aud_usuario",
            "1",
            "INSERT",
            null,
            "{}",
            null,
            null,
            new string('a', 64),
            null);
        var selloRes = SelloBitacora.SellarEventos(Guid.CreateVersion7(), FechaSemilla, [ev1]);
        Assert.True(selloRes.EsExito);
        Assert.True(selloRes.Valor.VerificarIntegridad([ev1]));
        var selloCorrupto = SelloBitacora.Reconstruir(
            selloRes.Valor.SelloId,
            selloRes.Valor.Fecha,
            selloRes.Valor.EventoDesde,
            selloRes.Valor.EventoHasta,
            new string('0', 64),
            null);
        Assert.False(VerificadorIntegridadAuditoria.VerificarSello(selloCorrupto, [ev1]).Integro);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-118/CA-2")]
    [Trait("Criterio", "SCRUM-118/CA-3")]
    public async Task IdempotenciaConsulta_RepetirVerificacion_DevuelveMismoDictamenSinEscribirNiUsarYaProcesado()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var almacen = new AlmacenArchivoDigitalLocal(CarpetaArchivos());

        var sellado = await SellarBitacoraSembradaAsync(almacen, ct);
        Assert.True(sellado.Exito);

        var servicio = CrearServicio(almacen);
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioVerificarBitacoraYDocumentos.RolAuditor]);

        long comandosAntes;
        long eventosAntes;
        using (var cn = AbrirConexion())
        {
            comandosAntes = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado;");
            eventosAntes = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");
        }

        var consulta = new VerificarBitacoraYDocumentosConsulta(EventoDesde: 1, EventoHasta: 629);
        var primero = await servicio.Verificar(consulta, ct);
        var segundo = await servicio.Verificar(consulta, ct);
        var paraServicio = await servicio.VerificarParaServicio(consulta, ct);

        Assert.True(primero.EsExito);
        Assert.True(segundo.EsExito);
        Assert.True(paraServicio.Exito);
        Assert.Equal(primero.Valor.EsIntegro, segundo.Valor.EsIntegro);
        Assert.Equal(primero.Valor.CantidadEventosVerificados, segundo.Valor.CantidadEventosVerificados);
        Assert.Equal(primero.Valor.UltimoHashActual, segundo.Valor.UltimoHashActual);
        Assert.Equal(primero.Valor.Sellos, segundo.Valor.Sellos);
        Assert.Equal(primero.Valor.Documentos, segundo.Valor.Documentos);
        Assert.Equal(primero.Valor.UltimoHashActual, paraServicio.Datos!.UltimoHashActual);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(comandosAntes, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado;"));
            Assert.Equal(eventosAntes, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;"));
            AssertCadenaIntegra(cn);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-118/CA-1")]
    [Trait("Criterio", "SCRUM-118/CA-3")]
    public async Task AutorizacionDisparadoresYModulo_RechazaAccesosIndebidosYRegistraDependencias()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(concederPermisoAuditor: false);
        var almacen = new AlmacenArchivoDigitalLocal(CarpetaArchivos());
        var servicio = CrearServicio(almacen);

        // Sin sesión autenticada.
        var sinSesion = await servicio.Verificar(new VerificarBitacoraYDocumentosConsulta(), ct);
        Assert.True(sinSesion.EsFallo);
        Assert.Equal(ServicioVerificarBitacoraYDocumentos.CodigoErrorSesion, sinSesion.Error.Codigo);

        // Rol operativo no auditor.
        using (EstablecerSesion(esc.CajeroUsuario, ["CAJERO"]))
        {
            var rechazoCajero = await servicio.Verificar(new VerificarBitacoraYDocumentosConsulta(), ct);
            Assert.True(rechazoCajero.EsFallo);
            Assert.Equal(ServicioVerificarBitacoraYDocumentos.CodigoErrorPermiso, rechazoCajero.Error.Codigo);
        }

        // Auditor sin permiso d14.verificar_bitacora_y_documentos ni su equivalente auditoria.verificar_integridad.
        using (var cnRev = AbrirConexion())
        {
            cnRev.Execute(
                "UPDATE aud_rol_permiso SET permiso = 'auditoria.verificar_integridad.revocado_prueba' WHERE rol_id = @rolId AND permiso = 'auditoria.verificar_integridad';",
                new { rolId = IdRolAuditor.ToString("D") });
        }

        using (EstablecerSesion(esc.AuditorSinPermiso, [ServicioVerificarBitacoraYDocumentos.RolAuditor]))
        {
            var rechazoPermiso = await servicio.Verificar(new VerificarBitacoraYDocumentosConsulta(), ct);
            Assert.True(rechazoPermiso.EsFallo);
            Assert.Equal(ServicioVerificarBitacoraYDocumentos.CodigoErrorPermiso, rechazoPermiso.Error.Codigo);
        }

        ConcederPermisoAuditor();

        // Archivo explícito inexistente en cmp_archivo_digital.
        using (EstablecerSesion(esc.AuditorUsuario, [ServicioVerificarBitacoraYDocumentos.RolAuditor]))
        {
            var inexistente = await servicio.Verificar(
                new VerificarBitacoraYDocumentosConsulta(ArchivoIds: [Guid.CreateVersion7()]),
                ct);
            Assert.True(inexistente.EsFallo);
            Assert.Equal(ServicioVerificarBitacoraYDocumentos.CodigoErrorArchivoNoEncontrado, inexistente.Error.Codigo);
        }

        // Disparadores de protección de bitácora y archivos (E-DAT-001 / E-DAT-002) y cadena íntegra.
        using (var cn = AbrirConexion())
        {
            var traductor = new TraductorErrores();
            var exDelete = Assert.Throws<SqliteException>(() =>
                cn.Execute("DELETE FROM aud_bitacora_auditoria WHERE evento_id = 1;"));
            Assert.Equal("E-DAT-001", traductor.Traducir(exDelete).Codigo);

            var exUpdate = Assert.Throws<SqliteException>(() =>
                cn.Execute("UPDATE aud_bitacora_auditoria SET tabla = 'otra' WHERE evento_id = 1;"));
            Assert.Equal("E-DAT-002", traductor.Traducir(exUpdate).Codigo);

            AssertCadenaIntegra(cn);
        }

        // Registro modular IModuloServicio sin tocar Program.cs ni RegistroServicios.cs.
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        new ModuloAuditoriaInterna().RegistrarServicios(servicios, config);
        Assert.Contains(servicios, s => s.ServiceType == typeof(IVerificacionBitacoraYDocumentosRepositorio));
        Assert.Contains(servicios, s => s.ServiceType == typeof(ServicioVerificarBitacoraYDocumentos));
    }

    private ServicioVerificarBitacoraYDocumentos CrearServicio(AlmacenArchivoDigitalLocal almacen)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);

        return new ServicioVerificarBitacoraYDocumentos(
            uow,
            new VerificacionBitacoraYDocumentosRepositorio(),
            new EventoBitacoraRepositorio(),
            almacen,
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor);
    }

    private async Task<RespuestaAplicacion<SelloBitacoraDto>> SellarBitacoraSembradaAsync(
        AlmacenArchivoDigitalLocal almacen,
        CancellationToken ct)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(InstanteEmision);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var servicioSellado = new ServicioSellarBitacora(
            ejecutor,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new EventoBitacoraRepositorio(),
            new SelloBitacoraRepositorio(new ConsultaSql(fabrica)),
            new ArchivoDigitalRepositorio(),
            reloj,
            almacen);

        using var ambito = new SesionActual().AmbitoSistema();
        return await servicioSellado.SellarDia(new SellarBitacoraComando(Guid.CreateVersion7(), FechaSemilla), ct);
    }

    private async Task<Guid> SembrarArchivoConContenidoAsync(
        AlmacenArchivoDigitalLocal almacen,
        string nombre,
        string tipoDocumental,
        byte[] contenido,
        CancellationToken ct)
    {
        var archivoId = Guid.CreateVersion7();
        var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
        await almacen.Guardar(archivoId, contenido, ct);

        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_en, registrado_por, politica_retencion_id, conservar_hasta
            ) VALUES (
                @archivoId, @nombre, @tipoDocumental, 'INTERNA', @huella, @tamanoBytes,
                '2026-12-05T10:00:00.000Z', @usuarioSistema, @politicaId, '2041-12-05'
            );
            """,
            new
            {
                archivoId = archivoId.ToString("D"),
                nombre,
                tipoDocumental,
                huella,
                tamanoBytes = contenido.LongLength,
                usuarioSistema = UsuarioSistema.ToString("D"),
                politicaId = PoliticaRetencionBitacora.ToString("D"),
            });

        return archivoId;
    }

    private EscenarioSembrado SembrarEscenario(bool concederPermisoAuditor = true)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var auditorUsuario = SembrarUsuario(
            cn,
            tx,
            "1710011801",
            "auditor.d14.4",
            IdRolAuditor,
            concederPermisoAuditor ? ServicioVerificarBitacoraYDocumentos.PermisoVerificarBitacoraYDocumentos : null);

        var auditorSinPermiso = SembrarUsuario(
            cn,
            tx,
            "1710011802",
            "auditor.sinpermiso",
            IdRolAuditor,
            permiso: null,
            asignarRolEnDb: true);

        var cajeroUsuario = SembrarUsuario(
            cn,
            tx,
            "1710011803",
            "cajero.d14.4",
            IdRolCajero,
            permiso: null);

        if (!concederPermisoAuditor)
        {
            cn.Execute(
                """
                UPDATE aud_rol_permiso
                SET permiso = 'd14.verificar_bitacora.revocado_prueba'
                WHERE rol_id = @rolId AND permiso = @permiso;
                """,
                new
                {
                    rolId = IdRolAuditor.ToString("D"),
                    permiso = ServicioVerificarBitacoraYDocumentos.PermisoVerificarBitacoraYDocumentos,
                },
                tx);
        }

        tx.Commit();
        return new EscenarioSembrado(auditorUsuario, auditorSinPermiso, cajeroUsuario);
    }

    private void ConcederPermisoAuditor()
    {
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                rolId = IdRolAuditor.ToString("D"),
                permiso = ServicioVerificarBitacoraYDocumentos.PermisoVerificarBitacoraYDocumentos,
            });
    }

    private static UsuarioSembrado SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string identificacion,
        string nombreUsuario,
        Guid rolId,
        string? permiso,
        bool asignarRolEnDb = true)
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

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T09:00:00.000Z', '127.0.0.1', 'ESTACION-GERENCIA', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                usuarioId = usuarioId.ToString("D"),
                nombre = nombreUsuario,
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        if (asignarRolEnDb)
        {
            cn.Execute(
                """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);
                """,
                new
                {
                    usuarioId = usuarioId.ToString("D"),
                    rolId = rolId.ToString("D"),
                    usuarioSistema = UsuarioSistema.ToString("D"),
                },
                tx);
        }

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

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private string CarpetaArchivos() => Path.Combine(CarpetaTemporal, "archivos_digitales");

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, IReadOnlyList<string> roles) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, roles);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record EscenarioSembrado(
        UsuarioSembrado AuditorUsuario,
        UsuarioSembrado AuditorSinPermiso,
        UsuarioSembrado CajeroUsuario);
}
