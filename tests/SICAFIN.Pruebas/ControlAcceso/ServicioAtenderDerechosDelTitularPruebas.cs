using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-110")]
public sealed class ServicioAtenderDerechosDelTitularPruebas : BaseDePrueba
{
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private const string Instante = "2026-12-04T15:00:00.000Z";

    public ServicioAtenderDerechosDelTitularPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-1")]
    [Trait("Criterio", "SCRUM-110/CA-5")]
    public async Task FlujoPrincipalPorGrpc_RegistrarResponderYListar_CumplePlazoYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.lopdp", "1710011001", concederPermiso: true);
        var socio = SembrarSocioCompleto(cn, "1710011002", "María", "Quishpe", "SOC-001101", incluirAhorro: true);
        var eventosIniciales = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var grpc = CrearGrpc(reloj);
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");
        var callContext = new ContextoGrpcPrueba(ct);

        var respReg = await InvocarRpcAsync(
            grpc,
            "RegistrarSolicitudDerecho",
            CrearContrato(
                "ControlAcceso.RegistrarSolicitudDerechoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("socio_id", socio.SocioId.ToString("D")),
                ("derecho", 1), // ACCESO
                ("recibida_utc", "2026-12-04T15:00:00.000Z")),
            callContext);

        AssertExitoGrpc(respReg);
        var solReg = LeerSubmensaje(respReg, "solicitud");
        var solicitudId = LeerTexto(solReg, "solicitud_derecho_id");
        Assert.Equal("2026-12-19", LeerTexto(solReg, "fecha_limite"));
        Assert.Equal("PLAZO_DERECHOS_TITULAR", LeerTexto(solReg, "codigo_parametro_plazo"));
        Assert.False(string.IsNullOrWhiteSpace(LeerTexto(solReg, "acceso_dato_id")));

        var respResp = await InvocarRpcAsync(
            grpc,
            "ResponderSolicitudDerecho",
            CrearContrato(
                "ControlAcceso.ResponderSolicitudDerechoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("solicitud_derecho_id", solicitudId),
                ("resultado", 1), // ATENDIDA
                ("motivo", "Se entregó copia íntegra de datos personales registrados."),
                ("respondida_utc", "2026-12-06T16:00:00.000Z")),
            callContext);

        AssertExitoGrpc(respResp);
        var solAtendida = LeerSubmensaje(respResp, "solicitud");
        Assert.Equal(2, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_log_acceso_dato WHERE socio_id = @socioId;",
            new { socioId = socio.SocioId.ToString("D") }));
        Assert.Equal("ATENDIDA", cn.ExecuteScalar<string>(
            "SELECT resultado FROM aud_solicitud_derecho_datos WHERE solicitud_derecho_id = @id;",
            new { id = solicitudId }));

        var respLista = await InvocarRpcAsync(
            grpc,
            "ListarSolicitudesDerechos",
            CrearContrato("ControlAcceso.ListarSolicitudesDerechosSolicitud", ("socio_id", socio.SocioId.ToString("D"))),
            callContext);
        AssertExitoGrpc(respLista);
        var lista = LeerLista(respLista, "solicitudes");
        Assert.Single(lista);
        Assert.Equal(solicitudId, LeerTexto(lista[0], "solicitud_derecho_id"));

        // bitácora encadenada y sin roturas.
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;") > eventosIniciales);
        Assert.Equal(1, LeerInt(solAtendida, "resultado"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-2")]
    public async Task RegistrarSolicitud_LeeParametrosVigentesYFeriados_YReflejaCambiosEnBase()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.plazos", "1710011003", concederPermiso: true);
        var socio = SembrarSocioCompleto(cn, "1710011004", "Carlos", "Mendoza", "SOC-001102");

        // Feriado local vigente el lunes 2026-12-07: viernes 2026-12-04 + 3 días término -> jueves 2026-12-10.
        cn.Execute(
            """
            INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde, vigente_hasta, norma_id)
            VALUES (@id, '2026-12-07', 'Feriado prueba término', 'NACIONAL', '2026-01-01', NULL, NULL);
            """,
            new { id = Guid.CreateVersion7().ToString("D") });

        var servicio = CrearServicio(cn);
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        var suspension = await servicio.RegistrarSolicitud(
            new RegistrarSolicitudDerechoComando(
                Guid.CreateVersion7(),
                socio.SocioId,
                "SUSPENSION",
                new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero)),
            ct);

        Assert.True(suspension.Exito);
        Assert.Equal(new DateOnly(2026, 12, 10), suspension.Datos!.FechaLimite);
        Assert.Equal("PLAZO_SUSPENSION_DATOS", suspension.Datos.CodigoParametroPlazo);

        // Versionar el parámetro PLAZO_DERECHOS_TITULAR en base a 20 días debe reflejarse sin tocar código.
        var articuloId = cn.ExecuteScalar<string>(
            "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'PLAZO_DERECHOS_TITULAR' AND vigente_hasta IS NULL LIMIT 1;");
        cn.Execute(
            "UPDATE reg_parametro_normativo SET vigente_hasta = '2026-12-03' WHERE codigo = 'PLAZO_DERECHOS_TITULAR' AND vigente_hasta IS NULL;");
        cn.Execute(
            """
            INSERT INTO reg_parametro_normativo (
                parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta, registrado_en
            ) VALUES (
                @id, @articuloId, 'PLAZO_DERECHOS_TITULAR', 20, 'DIAS', '2026-12-04', NULL, @instante
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), articuloId, instante = Instante });

        var acceso = await servicio.RegistrarSolicitud(
            new RegistrarSolicitudDerechoComando(
                Guid.CreateVersion7(),
                socio.SocioId,
                "ACCESO",
                new DateTimeOffset(2026, 12, 4, 11, 0, 0, TimeSpan.Zero)),
            ct);

        Assert.True(acceso.Exito);
        Assert.Equal(new DateOnly(2026, 12, 24), acceso.Datos!.FechaLimite);
        Assert.Equal("PLAZO_DERECHOS_TITULAR", acceso.Datos.CodigoParametroPlazo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-3")]
    [Trait("Criterio", "SCRUM-110/CA-5")]
    public async Task ResponderSolicitud_EliminacionConConservacionLegal_ExigeSustentoSinBorradoFisicoYTrazadoEnBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.conservacion", "1710011005", concederPermiso: true);
        var socio = SembrarSocioCompleto(cn, "1710011006", "Lucía", "Guamán", "SOC-001103", incluirAhorro: true);

        var servicio = CrearServicio(cn);
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        var reg = await servicio.RegistrarSolicitud(
            new RegistrarSolicitudDerechoComando(
                Guid.CreateVersion7(),
                socio.SocioId,
                "ELIMINACION",
                new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero)),
            ct);
        Assert.True(reg.Exito);
        var solicitudId = reg.Datos!.SolicitudDerechoId;

        var sinSustento = await servicio.Responder(
            new ResponderSolicitudDerechoComando(
                Guid.CreateVersion7(),
                solicitudId,
                "NEGADA",
                "No es posible suprimir datos.",
                SustentoConservacion: null,
                RespondidaUtc: new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero)),
            ct);
        Assert.True(sinSustento.EsFallo);
        Assert.Equal("E-AUD-SUSTENTO-CONSERVACION-REQUERIDO", sinSustento.Error!.Codigo);

        var atendidaIlegal = await servicio.Responder(
            new ResponderSolicitudDerechoComando(
                Guid.CreateVersion7(),
                solicitudId,
                "ATENDIDA",
                "Eliminación solicitada",
                SustentoConservacion: "RGLOPDP Art. 9",
                RespondidaUtc: new DateTimeOffset(2026, 12, 5, 12, 5, 0, TimeSpan.Zero)),
            ct);
        Assert.True(atendidaIlegal.EsFallo);
        Assert.Equal("E-AUD-CONSERVACION-DOCUMENTAL", atendidaIlegal.Error!.Codigo);

        var respuestaMotivada = await servicio.Responder(
            new ResponderSolicitudDerechoComando(
                Guid.CreateVersion7(),
                solicitudId,
                "NEGADA",
                "Se niega eliminación por subsistir plazo legal de conservación.",
                SustentoConservacion: "RGLOPDP Art. 9 y SEPS-2025-0174 Art. 53 (10 años físico / 15 años digital).",
                RespondidaUtc: new DateTimeOffset(2026, 12, 5, 12, 10, 0, TimeSpan.Zero)),
            ct);

        Assert.True(respuestaMotivada.Exito);
        Assert.Equal("NEGADA", respuestaMotivada.Datos!.Resultado);
        Assert.True(respuestaMotivada.Datos.SubsisteConservacionLegal);

        // Verificar que no existe borrado físico y el sustento quedó en bitácora sin romper la cadena.
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM per_socio WHERE socio_id = @id;",
            new { id = socio.SocioId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aho_cuenta_ahorro WHERE socio_id = @id;",
            new { id = socio.SocioId.ToString("D") }));
        var motivoBitacora = cn.ExecuteScalar<string>(
            """
            SELECT motivo FROM aud_bitacora_auditoria
            WHERE tabla = 'aud_solicitud_derecho_datos'
              AND registro_id = @id
              AND motivo IS NOT NULL
            ORDER BY evento_id DESC
            LIMIT 1;
            """,
            new { id = solicitudId.ToString("D") });
        Assert.Contains("SEPS-2025-0174 Art. 53", motivoBitacora, StringComparison.Ordinal);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-4")]
    public async Task ComandosRepetidos_DevuelvenMismoResultadoSinDuplicarYRechazanConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.idem", "1710011007", concederPermiso: true);
        var socio = SembrarSocioCompleto(cn, "1710011008", "Pedro", "Lozano", "SOC-001104");

        var servicio = CrearServicio(cn);
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        var comandoId = Guid.CreateVersion7();
        var recibida = new DateTimeOffset(2026, 12, 4, 14, 0, 0, TimeSpan.Zero);

        var primero = await servicio.RegistrarSolicitud(
            new RegistrarSolicitudDerechoComando(comandoId, socio.SocioId, "RECTIFICACION", recibida),
            ct);
        var segundo = await servicio.RegistrarSolicitud(
            new RegistrarSolicitudDerechoComando(comandoId, socio.SocioId, "RECTIFICACION", recibida),
            ct);

        Assert.True(primero.Exito);
        Assert.True(segundo.Exito);
        Assert.Equal(primero.Datos!.SolicitudDerechoId, segundo.Datos!.SolicitudDerechoId);
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_solicitud_derecho_datos WHERE socio_id = @id;",
            new { id = socio.SocioId.ToString("D") }));

        var conflicto = await servicio.RegistrarSolicitud(
            new RegistrarSolicitudDerechoComando(comandoId, socio.SocioId, "OPOSICION", recibida),
            ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error!.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-6")]
    [Trait("Criterio", "SCRUM-110/CA-5")]
    public async Task ExportarDatosPortabilidad_CsvYJson_GeneraSoloDatosDelTitularYTrazabilidad()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.portabilidad", "1710011009", concederPermiso: true);
        var titular = SembrarSocioCompleto(cn, "1710011010", "Elena", "Vargas", "SOC-001105", incluirAhorro: true);
        var tercero = SembrarSocioCompleto(cn, "1710011011", "Tercero", "Confidencial", "SOC-001106", incluirAhorro: true);

        var grpc = CrearGrpc();
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");
        var callContext = new ContextoGrpcPrueba(ct);

        var respReg = await InvocarRpcAsync(
            grpc,
            "RegistrarSolicitudDerecho",
            CrearContrato(
                "ControlAcceso.RegistrarSolicitudDerechoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("socio_id", titular.SocioId.ToString("D")),
                ("derecho", 5), // PORTABILIDAD
                ("recibida_utc", Instante)),
            callContext);
        AssertExitoGrpc(respReg);
        var solicitudId = LeerTexto(LeerSubmensaje(respReg, "solicitud"), "solicitud_derecho_id");

        // Antes de resolver en estado ATENDIDA, la exportación debe rechazarse (Ola 2 T5).
        var respSinAtender = await InvocarRpcAsync(
            grpc,
            "ExportarDatosPortabilidad",
            CrearContrato(
                "ControlAcceso.ExportarDatosPortabilidadSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("solicitud_derecho_id", solicitudId),
                ("formato", 2),
                ("titular_acreditado", true),
                ("tratamiento_automatizado", true),
                ("existe_excepcion_legal", false)),
            callContext);
        Assert.False((bool)respSinAtender.Descriptor.FindFieldByName("exito").Accessor.GetValue(respSinAtender)!);
        Assert.Equal("E-AUD-PORTABILIDAD-NO-ATENDIDA", LeerTexto(LeerSubmensaje(respSinAtender, "error"), "codigo"));

        // Resolver solicitud como ATENDIDA para habilitar la exportación de portabilidad.
        var respAtendida = await InvocarRpcAsync(
            grpc,
            "ResponderSolicitudDerecho",
            CrearContrato(
                "ControlAcceso.ResponderSolicitudDerechoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("solicitud_derecho_id", solicitudId),
                ("resultado", 1), // ATENDIDA
                ("motivo", "Identidad del titular verificada; se autoriza portabilidad.")),
            callContext);
        AssertExitoGrpc(respAtendida);

        // Exportación JSON por gRPC
        var respJson = await InvocarRpcAsync(
            grpc,
            "ExportarDatosPortabilidad",
            CrearContrato(
                "ControlAcceso.ExportarDatosPortabilidadSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("solicitud_derecho_id", solicitudId),
                ("formato", 2), // JSON
                ("titular_acreditado", true),
                ("tratamiento_automatizado", true),
                ("existe_excepcion_legal", false)),
            callContext);

        AssertExitoGrpc(respJson);
        var bytesJson = ((ByteString)respJson.Descriptor.FindFieldByName("contenido").Accessor.GetValue(respJson)!).ToByteArray();
        var textoJson = Encoding.UTF8.GetString(bytesJson);
        using (var doc = JsonDocument.Parse(textoJson))
        {
            Assert.Equal("1710011010", doc.RootElement.GetProperty("titular").GetProperty("identificacion").GetString());
        }

        Assert.DoesNotContain("1710011011", textoJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Confidencial", textoJson, StringComparison.Ordinal);

        // Exportación CSV por servicio
        var servicio = CrearServicio(cn);
        var respCsv = await servicio.ExportarDatosPortabilidad(
            new ExportarDatosPortabilidadComando(
                Guid.CreateVersion7(),
                Guid.Parse(solicitudId),
                "CSV",
                TitularAcreditado: true,
                TratamientoAutomatizado: true,
                ExisteExcepcionLegal: false),
            ct);

        Assert.True(respCsv.Exito);
        var textoCsv = Encoding.UTF8.GetString(respCsv.Datos!.Contenido);
        Assert.Contains("TITULAR,SOC-001105,identificacion,1710011010", textoCsv, StringComparison.Ordinal);
        Assert.DoesNotContain("1710011011", textoCsv, StringComparison.Ordinal);

        // Verificar trazas en aud_log_acceso_dato, bitácora EXPORTACION y conservación intacta (0030-R Art. 22).
        Assert.Equal(2L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_log_acceso_dato WHERE socio_id = @id AND dato LIKE 'PORTABILIDAD_%';",
            new { id = titular.SocioId.ToString("D") }));
        Assert.Equal(2L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'aud_solicitud_derecho_datos' AND registro_id = @id AND accion = 'EXPORTACION';",
            new { id = solicitudId }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aho_cuenta_ahorro WHERE socio_id = @id;",
            new { id = titular.SocioId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM per_socio WHERE socio_id = @id;",
            new { id = tercero.SocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-5")]
    public async Task DisparadoresYPermisos_ProtegenInmutabilidadSinBorradoYSeguridad()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var adminSinRolVigente = SembrarUsuario(cn, RolAdminId, "admin.sinperm", "1710011012", concederPermiso: false, rolHasta: "2026-01-02");
        var auditor = SembrarUsuario(cn, RolAuditorId, "auditor.lopdp", "1710011013", concederPermiso: true);
        var socio = SembrarSocioCompleto(cn, "1710011015", "Juan", "Pérez", "SOC-001107");

        var servicio = CrearServicio(cn);

        using (SesionActual.SinSesion())
        {
            var sinSesion = await servicio.RegistrarSolicitud(
                new RegistrarSolicitudDerechoComando(Guid.CreateVersion7(), socio.SocioId, "ACCESO"),
                ct);
            Assert.True(sinSesion.EsFallo);
            Assert.Equal("E-SEG-SESION", sinSesion.Error!.Codigo);
        }

        using (EstablecerSesion(adminSinRolVigente, "ADMINISTRADOR_SISTEMA"))
        {
            var denegado = await servicio.RegistrarSolicitud(
                new RegistrarSolicitudDerechoComando(Guid.CreateVersion7(), socio.SocioId, "ACCESO"),
                ct);
            Assert.True(denegado.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegado.Error!.Codigo);
        }

        using (EstablecerSesion(auditor, "AUDITOR"))
        {
            var denegadoAuditor = await servicio.RegistrarSolicitud(
                new RegistrarSolicitudDerechoComando(Guid.CreateVersion7(), socio.SocioId, "ACCESO"),
                ct);
            Assert.True(denegadoAuditor.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegadoAuditor.Error!.Codigo);
        }

        var admin = SembrarUsuario(cn, RolAdminId, "admin.trig", "1710011014", concederPermiso: true);
        Guid solicitudId;
        using (EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA"))
        {
            var ok = await servicio.RegistrarSolicitud(
                new RegistrarSolicitudDerechoComando(Guid.CreateVersion7(), socio.SocioId, "ACCESO"),
                ct);
            Assert.True(ok.Exito);
            solicitudId = ok.Datos!.SolicitudDerechoId;
        }

        // Provocar disparadores E-DAT-001 (no_delete) y E-DAT-002 (solo_insercion) directamente en SQLite.
        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM aud_solicitud_derecho_datos WHERE solicitud_derecho_id = @id;", new { id = solicitudId.ToString("D") }));
        Assert.Contains("E-DAT-001", exDelete.Message, StringComparison.Ordinal);

        var exUpdate = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE aud_solicitud_derecho_datos SET fecha_limite = '2099-01-01' WHERE solicitud_derecho_id = @id;", new { id = solicitudId.ToString("D") }));
        Assert.Contains("E-DAT-002", exUpdate.Message, StringComparison.Ordinal);
    }

    private ServicioAtenderDerechosDelTitular CrearServicio(SqliteConnection _, TimeProvider? reloj = null)
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var consultas = new ConsultaSql(fabrica);
        var traductor = new TraductorErrores();
        var time = reloj ?? TimeProvider.System;
        var uow = new UnidadDeTrabajo(fabrica, traductor, time);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioAtenderDerechosDelTitular(
            ejecutor,
            uow,
            new SolicitudDerechoDatosRepositorio(),
            new AccesoDatoPersonalRepositorio(),
            new ParametrosVigentes(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            time);
    }

    private SeguridadYAdministracionGrpc CrearGrpc(TimeProvider? reloj = null)
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var consultas = new ConsultaSql(fabrica);
        var traductor = new TraductorErrores();
        var time = reloj ?? TimeProvider.System;
        var uow = new UnidadDeTrabajo(fabrica, traductor, time);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var sesion = new SesionActual();
        var usuarioRepo = new UsuarioRepositorio(consultas);
        var sesionRepo = new SesionUsuarioRepositorio();
        var institucionRepo = new InstitucionRepositorio();
        var oficinaRepo = new OficinaRepositorio();
        var vinculoRepo = new VinculoComunRepositorio();
        var derivador = new DerivadorClaves();

        var servicioDerechos = new ServicioAtenderDerechosDelTitular(
            ejecutor,
            uow,
            new SolicitudDerechoDatosRepositorio(),
            new AccesoDatoPersonalRepositorio(),
            new ParametrosVigentes(consultas),
            sesionRepo,
            sesion,
            traductor,
            time);

        return new SeguridadYAdministracionGrpc(
            new ServicioIniciarSesion(uow, usuarioRepo, sesionRepo, derivador, sesion, time, 5),
            new ServicioAdministrarUsuariosYRoles(
                uow,
                usuarioRepo,
                new RolRepositorio(),
                new SuplenciaRolRepositorio(),
                sesionRepo,
                new ParametrosVigentes(consultas),
                derivador,
                sesion,
                time,
                traductor),
            new ServicioDesbloquearODarDeBajaAUnUsuario(uow, usuarioRepo, sesion, traductor, time),
            new ServicioConfigurarInstitucionYOficinas(uow, institucionRepo, oficinaRepo, vinculoRepo, sesionRepo, sesion, traductor),
            new ServicioMantenerCatalogosExternos(uow, new EnteReguladorRepositorio(), new CatalogoExternoRepositorio(), new JerarquiaNormativaRepositorio(), new PoliticaRetencionRepositorio(), sesionRepo, sesion, traductor),
            new ServicioConfigurarCajasYTiposDeTransaccion(uow, new CajaRepositorio(), new TipoTransaccionRepositorio(), institucionRepo, oficinaRepo, sesionRepo, sesion, traductor),
            new ValidadorSesion(
                new RepositorioValidacionSesion(fabrica),
                Options.Create(new OpcionesSeguridad()),
                NullLogger<ValidadorSesion>.Instance,
                time),
            NullLogger<SeguridadYAdministracionGrpc>.Instance,
            consultas,
            servicioDivisionTerritorialYTipos: null,
            servicioDerechosTitular: servicioDerechos);
    }

    private static UsuarioSembrado SembrarUsuario(
        SqliteConnection cn,
        string rolId,
        string nombreUsuario,
        string cedula,
        bool concederPermiso,
        string? rolHasta = null)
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
                @personaId, 'N', 'C', @cedula, 'Admin', 'LOPDP',
                '1988-03-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, @instante
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @rolHasta, @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @instante, '127.0.0.1', 'QA LOPDP', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                rolHasta,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                instante = Instante,
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            });

        if (concederPermiso)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId, permiso = ServicioAtenderDerechosDelTitular.PermisoAtenderDerechosDelTitular });
        }

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private static SocioSembrado SembrarSocioCompleto(
        SqliteConnection cn,
        string cedula,
        string nombres,
        string apellidos,
        string numeroSocio,
        bool incluirAhorro = false)
    {
        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var contactoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, @nombres, @apellidos,
                '1992-05-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 120000, 0, @instante
            );
            INSERT INTO per_persona_contacto (contacto_id, persona_id, tipo, valor, principal)
            VALUES (@contactoId, @personaId, 'EMAIL', @correo, 1);
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, @numeroSocio, '2026-01-15', 'ACTIVO', 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                nombres,
                apellidos,
                instante = Instante,
                contactoId = contactoId.ToString("D"),
                correo = $"{numeroSocio.ToLowerInvariant()}@caja.local",
                socioId = socioId.ToString("D"),
                numeroSocio,
            });

        if (incluirAhorro)
        {
            cn.Execute(
                """
                INSERT INTO aho_cuenta_ahorro (
                    cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito,
                    fecha_apertura, saldo_contable, estado
                ) VALUES (
                    @cuentaId, @socioId, @numeroCuenta, 'V', 'DA',
                    '2026-01-20', 50000, 'ACTIVA'
                );
                """,
                new
                {
                    cuentaId = Guid.CreateVersion7().ToString("D"),
                    socioId = socioId.ToString("D"),
                    numeroCuenta = $"AHO-{numeroSocio}",
                });
        }

        return new SocioSembrado(socioId, personaId);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, string rol) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, [rol]);

    private static async Task<IMessage> InvocarRpcAsync(
        SeguridadYAdministracionGrpc grpc,
        string metodo,
        IMessage solicitud,
        ServerCallContext context)
    {
        var methodInfo = typeof(SeguridadYAdministracionGrpc).GetMethod(metodo)
            ?? throw new InvalidOperationException($"No se encontró el método gRPC {metodo}.");
        var tarea = (Task)methodInfo.Invoke(grpc, [solicitud, context])!;
        await tarea.ConfigureAwait(false);
        return (IMessage)tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;
    }

    private static IMessage CrearContrato(string tipoRelativo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var tipo = contratos.GetType($"SICAFIN.Contratos.{tipoRelativo}", throwOnError: true)!;
        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in valores)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static void AssertExitoGrpc(IMessage respuesta)
    {
        var exito = (bool)respuesta.Descriptor.FindFieldByName("exito").Accessor.GetValue(respuesta)!;
        if (!exito)
        {
            var error = respuesta.Descriptor.FindFieldByName("error").Accessor.GetValue(respuesta) as IMessage;
            var codigo = error?.Descriptor.FindFieldByName("codigo").Accessor.GetValue(error)?.ToString();
            var mensaje = error?.Descriptor.FindFieldByName("mensaje").Accessor.GetValue(error)?.ToString();
            Assert.Fail($"Se esperaba éxito gRPC pero devolvió {codigo}: {mensaje}");
        }
    }

    private static IMessage LeerSubmensaje(IMessage mensaje, string campo) =>
        (IMessage)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static string LeerTexto(IMessage mensaje, string campo) =>
        (string)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static int LeerInt(IMessage mensaje, string campo) =>
        (int)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static IMessage[] LeerLista(IMessage mensaje, string campo)
    {
        var lista = (System.Collections.IList)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;
        return lista.Cast<IMessage>().ToArray();
    }

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record SocioSembrado(Guid SocioId, Guid PersonaId);

    private sealed class ContextoGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/Prueba";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new("prueba", []);

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
