using System.Reflection;
using Dapper;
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
[Trait("Historia", "SCRUM-111")]
public sealed class ServicioGestionarIncidenteDeSeguridadPruebas : BaseDePrueba
{
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private const string Instante = "2026-12-04T15:00:00.000Z";

    public ServicioGestionarIncidenteDeSeguridadPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-1")]
    [Trait("Criterio", "SCRUM-111/CA-5")]
    public async Task FlujoPrincipalPorGrpc_RegistrarContenerNotificarSeparadoYCerrar_CumplePlazosYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.incidentes", "1710021001", concederPermiso: true);
        var eventosIniciales = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var grpc = CrearGrpc(reloj);
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");
        var callContext = new ContextoGrpcPrueba(ct);

        var respReg = await InvocarRpcAsync(
            grpc,
            "RegistrarIncidenteSeguridad",
            CrearContrato(
                "ControlAcceso.RegistrarIncidenteSeguridadSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("detectado_utc", "2026-12-04T10:00:00.000Z"),
                ("fecha_conocimiento_utc", "2026-12-04T12:00:00.000Z"),
                ("tipo", 2), // FUGA
                ("afecta_datos_personales", true),
                ("titulares_afectados", 12L),
                ("medidas", "Aislamiento inmediato de sesión y revocación de tokens.")),
            callContext);

        AssertExitoGrpc(respReg);
        var incReg = LeerSubmensaje(respReg, "incidente");
        var incidenteId = LeerTexto(incReg, "incidente_id");
        Assert.Equal("2026-12-11", LeerTexto(incReg, "fecha_limite_autoridades"));
        Assert.Equal("2026-12-09", LeerTexto(incReg, "fecha_limite_titulares"));
        Assert.Equal("2026-12-08", LeerTexto(incReg, "fecha_limite_encargado"));

        var respCont = await InvocarRpcAsync(
            grpc,
            "RegistrarContencionIncidente",
            CrearContrato(
                "ControlAcceso.RegistrarContencionIncidenteSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("incidente_id", incidenteId),
                ("medidas", "Bloqueo de puerto y análisis forense de bitácora.")),
            callContext);
        AssertExitoGrpc(respCont);

        foreach (var (destinatario, fechaUtc) in new[]
        {
            (5, "2026-12-04T14:00:00.000Z"), // ENCARGADO
            (1, "2026-12-05T10:00:00.000Z"), // AUTORIDAD (SPDP)
            (2, "2026-12-05T11:00:00.000Z"), // SEPS
            (3, "2026-12-05T12:00:00.000Z"), // CSIRT
            (4, "2026-12-06T09:00:00.000Z"), // TITULARES
        })
        {
            var respNotif = await InvocarRpcAsync(
                grpc,
                "NotificarIncidenteSeguridad",
                CrearContrato(
                    "ControlAcceso.NotificarIncidenteSeguridadSolicitud",
                    ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("incidente_id", incidenteId),
                    ("destinatario", destinatario),
                    ("fecha_notificacion_utc", fechaUtc)),
                callContext);
            AssertExitoGrpc(respNotif);
        }

        var respCierre = await InvocarRpcAsync(
            grpc,
            "CerrarIncidenteSeguridad",
            CrearContrato(
                "ControlAcceso.CerrarIncidenteSeguridadSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("incidente_id", incidenteId),
                ("medidas_correctivas", "Endurecimiento TLS, rotación de secretos y capacitación.")),
            callContext);
        AssertExitoGrpc(respCierre);

        var incCerrado = LeerSubmensaje(respCierre, "incidente");
        Assert.Equal("2026-12-05T10:00:00.000Z", LeerTexto(incCerrado, "notificado_autoridad_utc"));
        Assert.Equal("2026-12-05T11:00:00.000Z", LeerTexto(incCerrado, "notificado_seps_utc"));
        Assert.Equal("2026-12-05T12:00:00.000Z", LeerTexto(incCerrado, "notificado_csirt_utc"));
        Assert.Equal("2026-12-06T09:00:00.000Z", LeerTexto(incCerrado, "notificado_titulares_utc"));
        Assert.Equal("2026-12-04T14:00:00.000Z", LeerTexto(incCerrado, "notificado_desde_encargado_utc"));

        var respLista = await InvocarRpcAsync(
            grpc,
            "ListarIncidentesSeguridad",
            CrearContrato("ControlAcceso.ListarIncidentesSeguridadSolicitud", ("solo_datos_personales", true)),
            callContext);
        AssertExitoGrpc(respLista);
        var lista = LeerLista(respLista, "incidentes");
        Assert.Single(lista);
        Assert.Equal(incidenteId, LeerTexto(lista[0], "incidente_id"));

        // bitácora encadenada y sin roturas.
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;") > eventosIniciales);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-2")]
    public async Task VencimientosNormativos_LeenParametrosVigentesYFeriados_YReflejanActualizacionSinCambiarCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.plazos.inc", "1710021002", concederPermiso: true);

        // Feriado el lunes 2026-12-07: desde viernes 2026-12-04 + 5/3/2 días término -> 14, 10, 9.
        cn.Execute(
            """
            INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde, vigente_hasta, norma_id)
            VALUES (@id, '2026-12-07', 'Feriado prueba incidentes', 'NACIONAL', '2026-01-01', NULL, NULL);
            """,
            new { id = Guid.CreateVersion7().ToString("D") });

        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        var inicial = await servicio.RegistrarIncidente(
            new RegistrarIncidenteSeguridadComando(
                Guid.CreateVersion7(),
                new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero),
                "ACCESO_INDEBIDO",
                true,
                4,
                "Bloqueo de cuenta comprometida."),
            ct);

        Assert.True(inicial.Exito);
        Assert.Equal(new DateOnly(2026, 12, 14), inicial.Datos!.FechaLimiteAutoridades);
        Assert.Equal(new DateOnly(2026, 12, 10), inicial.Datos.FechaLimiteTitulares);
        Assert.Equal(new DateOnly(2026, 12, 9), inicial.Datos.FechaLimiteEncargado);

        ActualizarParametroVigente(cn, "PLAZO_NOTIFICACION_VULNERACION", 7);
        ActualizarParametroVigente(cn, "PLAZO_NOTIFICACION_TITULAR", 4);
        ActualizarParametroVigente(cn, "PLAZO_NOTIFICACION_ENCARGADO", 1);

        var actualizado = await servicio.ObtenerIncidente(inicial.Datos.IncidenteId, ct);
        Assert.True(actualizado.Exito);
        Assert.Equal(new DateOnly(2026, 12, 16), actualizado.Datos!.FechaLimiteAutoridades);
        Assert.Equal(new DateOnly(2026, 12, 11), actualizado.Datos.FechaLimiteTitulares);
        Assert.Equal(new DateOnly(2026, 12, 8), actualizado.Datos.FechaLimiteEncargado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-3")]
    [Trait("Criterio", "SCRUM-111/CA-5")]
    public async Task MarcarRiesgoImprobable_ExigeJustificacionDocumentadaYPermiteCierreSinNotificaciones()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.riesgo", "1710021003", concederPermiso: true);

        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        var reg = await servicio.RegistrarIncidente(
            new RegistrarIncidenteSeguridadComando(
                Guid.CreateVersion7(),
                new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero),
                "PERDIDA",
                true,
                3,
                "Equipo portátil cifrado bloqueado remotamente."),
            ct);
        Assert.True(reg.Exito);
        var incidenteId = reg.Datos!.IncidenteId;

        var sinJustificacion = await servicio.MarcarRiesgoImprobable(
            new MarcarRiesgoImprobableComando(Guid.CreateVersion7(), incidenteId, "   "),
            ct);
        Assert.True(sinJustificacion.EsFallo);
        Assert.Equal("E-AUD-JUSTIFICACION-RIESGO-REQUERIDA", sinJustificacion.Error!.Codigo);

        var justificacion = "Dispositivo con cifrado completo AES-256 y borrado remoto confirmado antes de acceso.";
        var marcado = await servicio.MarcarRiesgoImprobable(
            new MarcarRiesgoImprobableComando(Guid.CreateVersion7(), incidenteId, justificacion),
            ct);
        Assert.True(marcado.Exito);
        Assert.True(marcado.Datos!.RiesgoImprobable);
        Assert.Equal(justificacion, marcado.Datos.JustificacionRiesgo);

        var cierre = await servicio.CerrarIncidente(
            new CerrarIncidenteSeguridadComando(
                Guid.CreateVersion7(),
                incidenteId,
                "Inventario actualizado y política de cifrado verificada."),
            ct);
        Assert.True(cierre.Exito);

        var valorNuevoBitacora = cn.ExecuteScalar<string>(
            """
            SELECT valor_nuevo
            FROM aud_bitacora_auditoria
            WHERE tabla = 'aud_incidente_seguridad'
              AND registro_id = @id
              AND accion = 'UPDATE'
            ORDER BY evento_id DESC
            LIMIT 1;
            """,
            new { id = incidenteId.ToString("D") });
        Assert.Contains("\"riesgo_improbable\":1", valorNuevoBitacora, StringComparison.Ordinal);
        Assert.Contains(justificacion, valorNuevoBitacora, StringComparison.Ordinal);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-4")]
    public async Task ComandoRepetido_ConMismoIdentificador_EsIdempotenteYRechazaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.idemp", "1710021004", concederPermiso: true);

        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        var comandoId = Guid.CreateVersion7();
        var comando = new RegistrarIncidenteSeguridadComando(
            comandoId,
            new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 4, 8, 30, 0, TimeSpan.Zero),
            "ALTERACION",
            true,
            2,
            "Restauración de tabla desde respaldo verificado.");

        var primero = await servicio.RegistrarIncidente(comando, ct);
        var repetido = await servicio.RegistrarIncidente(comando, ct);

        Assert.True(primero.Exito);
        Assert.True(repetido.Exito);
        Assert.Equal(primero.Datos!.IncidenteId, repetido.Datos!.IncidenteId);
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_incidente_seguridad;"));

        var conflicto = await servicio.RegistrarIncidente(
            comando with { Medidas = "Otra medida distinta." },
            ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error!.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-1")]
    public async Task DisparadoresBaseYAutorizacion_ProtegenInmutabilidadYSoloAdministrador()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.candados", "1710021005", concederPermiso: true);
        var auditor = SembrarUsuario(cn, RolAuditorId, "auditor.candados", "1710021006", concederPermiso: true);

        var servicio = CrearServicio();
        using (EstablecerSesion(auditor, "AUDITOR"))
        {
            var denegado = await servicio.RegistrarIncidente(
                new RegistrarIncidenteSeguridadComando(
                    Guid.CreateVersion7(),
                    new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero),
                    null,
                    "FUGA",
                    false,
                    0,
                    "Intento no autorizado."),
                ct);
            Assert.True(denegado.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegado.Error!.Codigo);
        }

        using var contextoAdmin = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");
        var creado = await servicio.RegistrarIncidente(
            new RegistrarIncidenteSeguridadComando(
                Guid.CreateVersion7(),
                new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero),
                null,
                "FUGA",
                false,
                0,
                "Contención inicial."),
            ct);
        Assert.True(creado.Exito);

        var traductor = new TraductorErrores();
        var exUpdate = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE aud_incidente_seguridad SET tipo = 'PERDIDA' WHERE incidente_id = @id;",
            new { id = creado.Datos!.IncidenteId.ToString("D") }));
        Assert.Equal("E-DAT-002", traductor.Traducir(exUpdate).Codigo);

        var exDelete = Assert.Throws<SqliteException>(() => cn.Execute(
            "DELETE FROM aud_incidente_seguridad WHERE incidente_id = @id;",
            new { id = creado.Datos!.IncidenteId.ToString("D") }));
        Assert.Equal("E-DAT-001", traductor.Traducir(exDelete).Codigo);
    }

    private static void ActualizarParametroVigente(SqliteConnection cn, string codigo, long nuevoValor)
    {
        var articuloId = cn.ExecuteScalar<string>(
            "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = @codigo AND vigente_hasta IS NULL LIMIT 1;",
            new { codigo });
        cn.Execute(
            "UPDATE reg_parametro_normativo SET vigente_hasta = '2026-12-03' WHERE codigo = @codigo AND vigente_hasta IS NULL;",
            new { codigo });
        cn.Execute(
            """
            INSERT INTO reg_parametro_normativo (
                parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta, registrado_en
            ) VALUES (
                @id, @articuloId, @codigo, @nuevoValor, 'DIAS_TERMINO', '2026-12-04', NULL, @instante
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), articuloId, codigo, nuevoValor, instante = Instante });
    }

    private ServicioGestionarIncidenteDeSeguridad CrearServicio(TimeProvider? reloj = null)
    {
        var fabrica = CrearFabrica();
        var time = reloj ?? new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, time);
        var consultas = new ConsultaSql(fabrica);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioGestionarIncidenteDeSeguridad(
            ejecutor,
            uow,
            new IncidenteSeguridadRepositorio(),
            new ParametrosVigentes(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            time);
    }

    private SeguridadYAdministracionGrpc CrearGrpc(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var sesion = new SesionActual();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var usuarioRepo = new UsuarioRepositorio(consultas);
        var sesionRepo = new SesionUsuarioRepositorio();
        var institucionRepo = new InstitucionRepositorio();
        var oficinaRepo = new OficinaRepositorio();
        var vinculoRepo = new VinculoComunRepositorio();
        var derivador = new DerivadorClaves();

        var servicioIncidentes = new ServicioGestionarIncidenteDeSeguridad(
            ejecutor,
            uow,
            new IncidenteSeguridadRepositorio(),
            new ParametrosVigentes(consultas),
            sesionRepo,
            sesion,
            traductor,
            reloj);

        return new SeguridadYAdministracionGrpc(
            new ServicioIniciarSesion(uow, usuarioRepo, sesionRepo, derivador, sesion, reloj, 5),
            new ServicioAdministrarUsuariosYRoles(
                uow,
                usuarioRepo,
                new RolRepositorio(),
                new SuplenciaRolRepositorio(),
                sesionRepo,
                new ParametrosVigentes(consultas),
                derivador,
                sesion,
                reloj,
                traductor),
            new ServicioDesbloquearODarDeBajaAUnUsuario(uow, usuarioRepo, sesion, traductor, reloj),
            new ServicioConfigurarInstitucionYOficinas(uow, institucionRepo, oficinaRepo, vinculoRepo, sesionRepo, sesion, traductor),
            new ServicioMantenerCatalogosExternos(uow, new EnteReguladorRepositorio(), new CatalogoExternoRepositorio(), new JerarquiaNormativaRepositorio(), new PoliticaRetencionRepositorio(), sesionRepo, sesion, traductor),
            new ServicioConfigurarCajasYTiposDeTransaccion(uow, new CajaRepositorio(), new TipoTransaccionRepositorio(), institucionRepo, oficinaRepo, sesionRepo, sesion, traductor),
            new ValidadorSesion(
                new RepositorioValidacionSesion(fabrica),
                Options.Create(new OpcionesSeguridad()),
                NullLogger<ValidadorSesion>.Instance,
                reloj),
            NullLogger<SeguridadYAdministracionGrpc>.Instance,
            consultas,
            servicioIncidenteSeguridad: servicioIncidentes);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private static UsuarioSembrado SembrarUsuario(
        SqliteConnection cn,
        string rolId,
        string nombreUsuario,
        string cedula,
        bool concederPermiso)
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
                @personaId, 'N', 'C', @cedula, 'Admin', 'Incidentes',
                '1988-03-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, @instante
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @instante, '127.0.0.1', 'QA Incidentes', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                instante = Instante,
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            });

        if (concederPermiso)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId, permiso = ServicioGestionarIncidenteDeSeguridad.PermisoGestionarIncidenteDeSeguridad });
        }

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, string rol) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, [rol]);

    private static async Task<Google.Protobuf.IMessage> InvocarRpcAsync(
        SeguridadYAdministracionGrpc grpc,
        string metodo,
        Google.Protobuf.IMessage solicitud,
        Grpc.Core.ServerCallContext context)
    {
        var methodInfo = typeof(SeguridadYAdministracionGrpc).GetMethod(metodo)
            ?? throw new InvalidOperationException($"No se encontró el método gRPC {metodo}.");
        var tarea = (Task)methodInfo.Invoke(grpc, [solicitud, context])!;
        await tarea.ConfigureAwait(false);
        return (Google.Protobuf.IMessage)tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;
    }

    private static Google.Protobuf.IMessage CrearContrato(string tipoRelativo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var tipo = contratos.GetType($"SICAFIN.Contratos.{tipoRelativo}", throwOnError: true)!;
        var instancia = (Google.Protobuf.IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in valores)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static void AssertExitoGrpc(Google.Protobuf.IMessage respuesta)
    {
        var exito = (bool)respuesta.Descriptor.FindFieldByName("exito").Accessor.GetValue(respuesta)!;
        if (!exito)
        {
            var error = respuesta.Descriptor.FindFieldByName("error").Accessor.GetValue(respuesta) as Google.Protobuf.IMessage;
            var codigo = error?.Descriptor.FindFieldByName("codigo").Accessor.GetValue(error)?.ToString();
            var mensaje = error?.Descriptor.FindFieldByName("mensaje").Accessor.GetValue(error)?.ToString();
            Assert.Fail($"Se esperaba éxito gRPC pero devolvió {codigo}: {mensaje}");
        }
    }

    private static Google.Protobuf.IMessage LeerSubmensaje(Google.Protobuf.IMessage mensaje, string campo) =>
        (Google.Protobuf.IMessage)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static string LeerTexto(Google.Protobuf.IMessage mensaje, string campo) =>
        (string)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static Google.Protobuf.IMessage[] LeerLista(Google.Protobuf.IMessage mensaje, string campo)
    {
        var lista = (System.Collections.IList)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;
        return lista.Cast<Google.Protobuf.IMessage>().ToArray();
    }

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed class ContextoGrpcPrueba(CancellationToken ct) : Grpc.Core.ServerCallContext
    {
        protected override string MethodCore => "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/Prueba";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Grpc.Core.Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Grpc.Core.Metadata ResponseTrailersCore { get; } = [];
        protected override Grpc.Core.Status StatusCore { get; set; }
        protected override Grpc.Core.WriteOptions? WriteOptionsCore { get; set; }
        protected override Grpc.Core.AuthContext AuthContextCore { get; } = new("prueba", []);

        protected override Grpc.Core.ContextPropagationToken CreatePropagationTokenCore(Grpc.Core.ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Grpc.Core.Metadata responseHeaders) => Task.CompletedTask;
    }
}
