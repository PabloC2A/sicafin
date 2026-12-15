using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Avalonia.Threading;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

[CollectionDefinition("Administracion de usuarios y roles", DisableParallelization = true)]
public sealed class ColeccionAdministracionUsuariosYRoles { }

[Collection("Administracion de usuarios y roles")]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-32")]
public sealed class ServicioAdministrarUsuariosYRolesPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-3")]
    public Task CrearRol_AdministradorAutenticadoPorTls_PersistePermisoTopeEIncompatibilidad() =>
        ConAdministradorPorGrpcAsync(async (canal, _, cn, _, _) =>
        {
            const string nombreRol = "ROL_ACEPTACION_SCRUM_32";
            const string permiso = "d1.depositar";
            const long tope = 123456;
            string idTexto = string.Empty;
            await SesionAvalonia.EjecutarAsync(async () =>
            {
                using var pantalla = new PantallaCrearRolViewModel(canal)
                {
                    Nombre = nombreRol,
                    PermisosTexto = $"{permiso};{tope}",
                    IncompatiblesTexto = RolCajeroId,
                };
                await pantalla.CrearCommand.ExecuteAsync(null);
                Assert.StartsWith("Rol creado. Identificador: ", pantalla.Mensaje);
                idTexto = pantalla.Mensaje!["Rol creado. Identificador: ".Length..];
                Assert.True(Guid.TryParseExact(idTexto, "D", out var rolId));
                Assert.NotEqual(Guid.Empty, rolId);
                var fila = Assert.Single(pantalla.RolesVisibles);
                Assert.Equal(idTexto, fila.RolId);
                Assert.Equal(nombreRol, fila.Nombre);
                Assert.Equal($"{permiso} ({tope} ct)", Assert.Single(fila.Permisos));
            });

            Assert.Equal(nombreRol, await cn.ExecuteScalarAsync<string>(
                "SELECT nombre FROM aud_rol WHERE rol_id = @id;", new { id = idTexto }));
            var permisos = (await cn.QueryAsync<(string Permiso, long Monto)>(
                "SELECT permiso, monto_limite AS Monto FROM aud_rol_permiso WHERE rol_id = @id;", new { id = idTexto })).ToArray();
            var permisoGuardado = Assert.Single(permisos);
            Assert.Equal(permiso, permisoGuardado.Permiso);
            Assert.Equal(tope, permisoGuardado.Monto);
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_incompatibilidad_rol WHERE rol_id = @id AND rol_incompatible_id = @incompatible;",
                new { id = idTexto, incompatible = RolCajeroId }));
        });

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-5")]
    public Task CrearRol_ServicioPublico_ReenvioEquivalenteYRechazoDeCambios() =>
        ConAdministradorPorGrpcAsync(async (_, servicio, cn, _, ct) =>
        {
            var secretaria = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
            var cajero = Guid.Parse(RolCajeroId);
            var comando = ComandoCrearRol("ROL_REENVIO_SCRUM_32") with
            {
                Permisos =
                [
                    new PermisoRolSolicitado("d1.depositar", 123456),
                    new PermisoRolSolicitado("d1.retirar", 456789),
                ],
                RolesIncompatiblesId = [cajero, secretaria],
            };
            var inicial = await servicio.CrearRolParaServicio(comando, ct);
            Assert.True(inicial.Exito, inicial.Error?.Mensaje);
            var datos = Assert.IsType<RolCreadoDto>(inicial.Datos);
            Assert.NotEqual(Guid.Empty, datos.RolId);

            var repeticion = await servicio.CrearRolParaServicio(comando, ct);
            Assert.Equivalent(inicial, repeticion, strict: true);

            var equivalente = comando with
            {
                Nombre = $" {comando.Nombre} ",
                Permisos = [comando.Permisos[1], comando.Permisos[0] with { Permiso = " d1.depositar " }],
                RolesIncompatiblesId = [secretaria, cajero, secretaria],
            };
            Assert.Equivalent(inicial, await servicio.CrearRolParaServicio(equivalente, ct), strict: true);

            const string nombreDistinto = "ROL_DISTINTO_SCRUM_32";
            CrearRolComando[] variantes =
            [
                comando with { Nombre = nombreDistinto },
                comando with { Permisos = [comando.Permisos[0]] },
                comando with { Permisos = [comando.Permisos[0] with { MontoLimiteCentavos = 123457 }, comando.Permisos[1]] },
                comando with { RolesIncompatiblesId = [cajero] },
            ];
            foreach (var variante in variantes)
            {
                var conflicto = await servicio.CrearRolParaServicio(variante, ct);
                Assert.False(conflicto.Exito);
                Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error?.Codigo);
            }

            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_rol WHERE nombre IN (@original, @otro);",
                new { original = comando.Nombre, otro = nombreDistinto }));
            Assert.Equal(2L, await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_rol_permiso WHERE rol_id = @id;", new { id = datos.RolId.ToString("D") }));
            Assert.Equal(123456L, await cn.QuerySingleAsync<long>("""
                SELECT monto_limite FROM aud_rol_permiso WHERE rol_id = @id AND permiso = 'd1.depositar';
                """, new { id = datos.RolId.ToString("D") }));
            Assert.Equal(2L, await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_incompatibilidad_rol WHERE rol_id = @id;", new { id = datos.RolId.ToString("D") }));
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>("""
                SELECT count(*) FROM aud_bitacora_auditoria
                WHERE tabla = 'aud_rol' AND accion = 'INSERT' AND registro_id = @id;
                """, new { id = datos.RolId.ToString("D") }));
        });

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-6")]
    public Task CrearRol_ServicioPublico_CadenaDeAuditoriaDetectaEventoAlterado() =>
        ConAdministradorPorGrpcAsync(async (_, servicio, cn, sesion, ct) =>
        {
            var resultado = await servicio.CrearRolParaServicio(ComandoCrearRol("ROL_AUDITORIA_SCRUM_32"), ct);
            Assert.True(resultado.Exito, resultado.Error?.Mensaje);
            var datos = Assert.IsType<RolCreadoDto>(resultado.Datos);
            var evento = await cn.QuerySingleAsync<long>("""
                SELECT evento_id FROM aud_bitacora_auditoria
                WHERE tabla = 'aud_rol' AND accion = 'INSERT' AND registro_id = @id AND sesion_usuario_id = @sesion;
                """, new { id = datos.RolId.ToString("D"), sesion = sesion.SesionUsuarioId.ToString("D") });
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));

            // La alteración usa la copia temporal y se revierte junto con el disparador.
            using var alteracion = cn.BeginTransaction();
            await cn.ExecuteAsync("DROP TRIGGER trg_aud_bitacora_auditoria__solo_insercion;", transaction: alteracion);
            Assert.Equal(1, await cn.ExecuteAsync("""
                UPDATE aud_bitacora_auditoria SET valor_nuevo = '{"nombre":"ALTERACION_DE_PRUEBA"}'
                WHERE evento_id = @evento;
                """, new { evento }, alteracion));
            Assert.Equal(evento, await cn.QuerySingleAsync<long>("SELECT evento_id FROM v_aud_cadena_rota;", transaction: alteracion));
            alteracion.Rollback();
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
        });

    // No operation edits an existing role: the seeded officer role receives the D11 permission
    // through a complementary role, and the service evaluates the union of the user's permissions.
    [Fact]
    [Trait("Historia", "SCRUM-89")]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public Task PermisoDeListas_ConcedidoConRolComplementario_HabilitaSoloAlOficialDeCumplimiento() =>
        ConAdministradorPorGrpcAsync(async (canal, _, cn, admin, ct) =>
        {
            const string clave = "OficialPrueba#2026";
            const string desde = "2026-01-01";
            const string permiso = ServicioMantenerListasFactoresYSenalesDeAlerta.PermisoMantener;
            var rolOficialId = Rol.OficialCumplimientoId.ToString("D");

            Task<IMessage> SeguridadAsync(string metodo, IMessage solicitud) =>
                InvocarRpcAsync(canal, "ControlAcceso.ServicioSeguridadYAdministracion", metodo, solicitud, ct);

            Task<IMessage> CrearRolConPermisoAsync(string nombre)
            {
                var solicitud = Solicitud("ControlAcceso.CrearRolSolicitud", ("nombre", nombre));
                LeerCampo<IList>(solicitud, "permisos").Add(
                    Contrato("ControlAcceso.PermisoRolContrato", ("permiso", permiso)));
                return SeguridadAsync("CrearRol", solicitud);
            }

            // The seeded role Oficial de Cumplimiento includes the permission and cannot be redefined through CrearRol.
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_rol_permiso WHERE permiso = @permiso AND rol_id = @rolOficialId;",
                new { permiso, rolOficialId }));
            ExigirRechazo(await CrearRolConPermisoAsync(Rol.NombreOficialCumplimiento), "E-AUD-019");

            var complementoId = LeerCampo<string>(
                ExigirExito(await CrearRolConPermisoAsync("COMPLEMENTO_OFICIAL_CUMPLIMIENTO")), "rol_id");

            async Task<string> CrearUsuarioAsync(string nombre, string cedula, string rolId)
            {
                // Bootstrap: person registration belongs to D3 and grants no access by itself.
                var solicitud = Solicitud(
                    "ControlAcceso.CrearUsuarioSolicitud",
                    ("persona_id", SembrarPersonaEnConexion(cn, cedula).ToString("D")),
                    ("nombre_usuario", nombre),
                    ("contrasenia_inicial", clave));
                LeerCampo<IList>(solicitud, "roles").Add(
                    Contrato("ControlAcceso.AsignacionRolSolicitudItem", ("rol_id", rolId), ("desde", desde)));
                return LeerCampo<string>(ExigirExito(await SeguridadAsync("CrearUsuario", solicitud)), "usuario_id");
            }

            async Task<IMessage> MantenerComoAsync(string nombre)
            {
                var sesion = ExigirExito(await SeguridadAsync("IniciarSesion", Solicitud(
                    "ControlAcceso.IniciarSesionSolicitud",
                    ("nombre_usuario", nombre),
                    ("contrasenia", clave),
                    ("ip", "127.0.0.1"),
                    ("dispositivo", "QA"))));
                canal.EstablecerSesion(LeerCampo<string>(sesion, "token_sesion"));
                var lista = Contrato(
                    "PrevencionLavado.DatosListaControl", ("fuente", "Lista consolidada ONU"), ("fecha_version", "2026-11-25"));
                return await InvocarRpcAsync(
                    canal,
                    "PrevencionLavado.ServicioPrevencionDeLavado",
                    "MantenerElementoDeLavado",
                    Solicitud("PrevencionLavado.MantenerElementoDeLavadoSolicitud", ("lista_control", lista)),
                    ct);
            }

            var oficialId = await CrearUsuarioAsync("oficial.cumplimiento", "1701000089", rolOficialId);
            await CrearUsuarioAsync("solo.complemento", "1710034065", complementoId);

            // Seeded Oficial de Cumplimiento already includes the permission and can maintain lists directly.
            var autorizado = ExigirExito(await MantenerComoAsync("oficial.cumplimiento"));
            var elementoId = LeerCampo<string>(autorizado, "elemento_id");
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM pla_lista_control WHERE lista_id = @id;",
                new { id = elementoId }));

            canal.EstablecerSesion(admin.TokenSesion);
            ExigirExito(await SeguridadAsync("AsignarRol", Solicitud(
                "ControlAcceso.AsignarRolSolicitud",
                ("usuario_id", oficialId),
                ("rol_id", complementoId),
                ("desde", desde))));

            // Effective permission granted via custom/complementary role authorizes execution (Ola 2 RBAC).
            ExigirExito(await MantenerComoAsync("solo.complemento"));

            Assert.Equal(6L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_lista_control;"));
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_rol_permiso WHERE rol_id = @rol AND permiso = @permiso;",
                new { rol = complementoId, permiso }));
            Assert.True(await cn.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_rol_permiso WHERE permiso = @permiso;", new { permiso }) >= 2L);
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                """
                SELECT count(*) FROM aud_bitacora_auditoria
                WHERE tabla = 'aud_rol_permiso' AND accion = 'INSERT' AND sesion_usuario_id = @sesion;
                """,
                new { sesion = admin.SesionUsuarioId.ToString("D") }));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
        });

    // The test project cannot reference SICAFIN.Contratos: messages and clients are loaded by reflection.
    private static IMessage Contrato(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato(nombre, valores);

    private static IMessage Solicitud(string nombre, params (string Campo, object Valor)[] valores) =>
        Contrato(
            nombre,
            [("comando_id", Contrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))), .. valores]);

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        ServicioDefinirProductoDeAhorroPruebas.LeerCampo<T>(mensaje, campo);

    private static async Task<IMessage> InvocarRpcAsync(
        CanalServicio canal,
        string servicio,
        string metodo,
        IMessage solicitud,
        CancellationToken ct)
    {
        var nombreServicio = servicio[(servicio.IndexOf('.', StringComparison.Ordinal) + 1)..];
        var tipoCliente = Assembly.Load("SICAFIN.Contratos")
            .GetType($"SICAFIN.Contratos.{servicio}+{nombreServicio}Client", throwOnError: true)!;
        var cliente = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!
            .MakeGenericMethod(tipoCliente)
            .Invoke(canal, null);
        var operacion = tipoCliente.GetMethod(
            $"{metodo}Async",
            [solicitud.GetType(), typeof(Metadata), typeof(DateTime?), typeof(CancellationToken)])!;
        dynamic llamada = operacion.Invoke(cliente, [solicitud, null, null, ct])!;
        return (IMessage)await llamada.ResponseAsync;
    }

    private static IMessage ExigirExito(IMessage respuesta)
    {
        Assert.True(
            LeerCampo<bool>(respuesta, "exito"),
            ServicioDefinirProductoDeAhorroPruebas.LeerCampoOpcional<IMessage>(respuesta, "error")?.ToString());
        return respuesta;
    }

    private static void ExigirRechazo(IMessage respuesta, string codigo)
    {
        Assert.False(LeerCampo<bool>(respuesta, "exito"));
        Assert.Equal(codigo, LeerCampo<string>(LeerCampo<IMessage>(respuesta, "error"), "codigo"));
    }

    private static CrearRolComando ComandoCrearRol(string nombre) =>
        new(Guid.CreateVersion7(), nombre, [new PermisoRolSolicitado("d1.depositar", 123456)], []);

    private async Task ConAdministradorPorGrpcAsync(
        Func<CanalServicio, ServicioAdministrarUsuariosYRoles, SqliteConnection, ResultadoInicioSesionCliente, CancellationToken, Task> comprobar)
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "AdminPrueba#2026";
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaBase, usuarioId) = CrearBaseCifradaConUsuario(
            "administracion-roles.db", claveBase, "admin.rol", new DerivadorClaves().Derivar(clave),
            "0102030417", rolId: RolAdminId);

        using var rsaCa = RSA.Create(2048);
        using var ca = CrearCaInterna(rsaCa);
        using var rsaServidor = RSA.Create(2048);
        using var certificado = CrearCertificadoFirmadoPorCa("CN=localhost", rsaServidor, ca);
        var rutaPfx = Path.Combine(CarpetaTemporal, "administracion-roles.pfx");
        const string clavePfx = "pfx-administracion-roles";
        File.WriteAllBytes(rutaPfx, certificado.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaBase}",
                $"--Datos:ClaveBase={claveBase}",
                "--Datos:Proteccion=Ninguna",
            ]);
        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = ca,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(ca),
            });
            var login = new PantallaAdministracionViewModel(canal);
            ResultadoInicioSesionCliente? sesion = null;
            login.SesionIniciada += valor => sesion = valor;
            login.NombreUsuario = "admin.rol";
            login.Contrasenia = clave;
            await login.IniciarSesionCommand.ExecuteAsync(null);
            Assert.Null(login.MensajeError);
            Assert.NotNull(sesion);
            Assert.Equal(usuarioId, sesion.UsuarioId);
            Assert.Contains("ADMINISTRADOR_SISTEMA", sesion.Roles);
            canal.EstablecerSesion(sesion.TokenSesion);

            var fabrica = new FabricaConexiones(
                new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
                () => SesionActual.SesionTecnicaSistemaId);
            Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
            using var cn = fabrica.Abrir();
            await using var ambito = aplicacion.Services.CreateAsyncScope();
            var servicio = ambito.ServiceProvider.GetRequiredService<ServicioAdministrarUsuariosYRoles>();
            using var contexto = SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles);
            await comprobar(canal, servicio, cn, sesion, ct);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-1")]
    [Trait("Criterio", "SCRUM-32/CA-2")]
    [Trait("Criterio", "SCRUM-32/CA-4")]
    public async Task AdministrarUsuario_GrpcTls_ConservaVigenciasYRechazaRolIncompatible()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "AdminPrueba#2026";
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaBase, adminId) = CrearBaseCifradaConUsuario(
            "administrar-usuario-ca1.db", claveBase, "admin.usuarios", new DerivadorClaves().Derivar(clave),
            "0102030418", rolId: RolAdminId);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var personaId = Guid.CreateVersion7().ToString("D");
        string auditorId;
        string secretarioId;
        using (var cn = fabrica.Abrir())
        {
            const string consultarRol = "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;";
            auditorId = await cn.QuerySingleAsync<string>(new CommandDefinition(
                consultarRol, new { nombre = "AUDITOR" }, cancellationToken: ct));
            secretarioId = await cn.QuerySingleAsync<string>(new CommandDefinition(
                consultarRol, new { nombre = "SECRETARIO" }, cancellationToken: ct));
            await cn.ExecuteAsync("""
                INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
                VALUES (@id, 'N', 'C', '0102030419', 'Persona', 'Prueba', '1990-01-15', 'M', 'SOLTERO',
                    'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z');
                """, new { id = personaId });
        }

        using var rsaCa = RSA.Create(2048);
        using var ca = CrearCaInterna(rsaCa);
        using var rsaServidor = RSA.Create(2048);
        using var certificado = CrearCertificadoFirmadoPorCa("CN=localhost", rsaServidor, ca);
        var rutaPfx = Path.Combine(CarpetaTemporal, "administrar-usuario-ca1.pfx");
        const string clavePfx = "pfx-administrar-usuario";
        File.WriteAllBytes(rutaPfx, certificado.Export(X509ContentType.Pfx, clavePfx));
        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
            [
                "--environment=Development", "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2", $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}", $"--Datos:RutaBase={rutaBase}",
                $"--Datos:ClaveBase={claveBase}", "--Datos:Proteccion=Ninguna",
            ]);
        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>().Features
                .GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = ca,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(ca),
            });
            var login = new PantallaAdministracionViewModel(canal);
            ResultadoInicioSesionCliente? sesion = null;
            login.SesionIniciada += valor => sesion = valor;
            login.NombreUsuario = "admin.usuarios";
            login.Contrasenia = clave;
            await login.IniciarSesionCommand.ExecuteAsync(null);
            Assert.Null(login.MensajeError);
            Assert.NotNull(sesion);
            Assert.Equal(adminId, sesion.UsuarioId);
            canal.EstablecerSesion(sesion.TokenSesion);

            using var pantalla = await SesionAvalonia.Ejecutar(() => new PantallaUsuariosViewModel(canal)
            {
                PersonaId = personaId,
                NombreUsuario = "usuario.aceptacion",
                ContraseniaInicial = "ClaveInicial#2026",
                FechaAlta = "2026-11-26",
                RolesInicialesTexto = $"{RolCajeroId};2026-11-26;",
            });
            await SesionAvalonia.EjecutarAsync(() => pantalla.CrearUsuarioCommand.ExecuteAsync(null));
            var idAlta = pantalla.UsuarioId;
            Assert.True(Guid.TryParseExact(idAlta, "D", out var usuarioId), pantalla.Mensaje);
            Assert.NotEqual(Guid.Empty, usuarioId);
            Assert.Equal($"Usuario creado. Identificador: {idAlta}", pantalla.Mensaje);
            Assert.Empty(pantalla.ContraseniaInicial);
            var fila = Assert.Single(pantalla.PaginadorUsuarios.Elementos);
            Assert.Equal(idAlta, fila.UsuarioId);
            Assert.Equal("usuario.aceptacion", fila.Codigo);
            Assert.Null(fila.Nombres);
            Assert.Null(fila.UltimoAcceso);
            Assert.Equal(RolCajeroId, fila.Rol);
            Assert.Equal("Activo", fila.Estado);

            await SesionAvalonia.EjecutarAsync(() =>
            {
                pantalla.RolId = secretarioId;
                pantalla.Desde = "2026-11-26";
                return pantalla.AsignarRolCommand.ExecuteAsync(null);
            });
            Assert.Equal("Rol asignado al usuario.", pantalla.Mensaje);

            await SesionAvalonia.EjecutarAsync(() =>
            {
                pantalla.RolId = auditorId;
                pantalla.Desde = "2026-11-27";
                return pantalla.AsignarRolCommand.ExecuteAsync(null);
            });
            Assert.Equal("El usuario ya posee un rol incompatible vigente en el mismo período.", pantalla.Mensaje);

            using var verificacion = fabrica.Abrir();
            Assert.Equal(1L, await verificacion.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @id AND rol_id = @rol AND desde = '2026-11-26' AND hasta IS NULL;",
                new { id = idAlta, rol = RolCajeroId }));
            Assert.Equal(2L, await verificacion.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @id;", new { id = idAlta }));
            Assert.Equal(0L, await verificacion.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @id AND rol_id = @rol;",
                new { id = idAlta, rol = auditorId }));

            await SesionAvalonia.Ejecutar(() =>
            {
                pantalla.RolId = secretarioId;
                pantalla.FechaRetiro = "2026-11-28";
                return true;
            });
            await SesionAvalonia.EjecutarAsync(() => pantalla.RetirarRolCommand.ExecuteAsync(null));
            Assert.Equal("Retiro de rol registrado.", pantalla.Mensaje);
            Assert.Equal(1L, await verificacion.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_usuario WHERE usuario_id = @id AND persona_id = @persona AND nombre_usuario = 'usuario.aceptacion' AND fecha_alta = '2026-11-26' AND estado = 'ACTIVO';",
                new { id = idAlta, persona = personaId }));
            Assert.Equal(1L, await verificacion.ExecuteScalarAsync<long>(
                "SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @id AND rol_id = @rol AND desde = '2026-11-26' AND hasta = '2026-11-28' AND asignado_por = @admin;",
                new { id = idAlta, rol = secretarioId, admin = adminId.ToString("D") }));
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-1")]
    [Trait("Criterio", "SCRUM-32/CA-3")]
    public Task Administracion_PermisoLegadoSolo_NoHabilitaMenuNiOperaciones() =>
        ConAdministradorPorGrpcAsync(async (canal, servicio, cn, _, ct) =>
        {
            const string usuario = "secretario.legado";
            const string clave = "LegadoPruebas#2026";
            const string alias = "d13.administrar_usuarios";
            const string nombreRol = "ROL_LEGADO_RECHAZADO";
            var secretarioId = SembrarUsuarioEnConexion(cn, usuario, new DerivadorClaves().Derivar(clave),
                "0102030452", "N", "ACTIVO", "9ebd01bb-dc09-51e1-a43c-21ce36f442ea", [alias]);
            await SesionAvalonia.EjecutarAsync(async () =>
            {
                using var principal = new MainWindowViewModel(new CatalogoPantallas(canal), canal);
                var sesion = await EntrarDesdeMenuAsync(principal, usuario, clave);
                Assert.Equal(secretarioId, sesion.UsuarioId);
                Assert.Contains(alias, sesion.Permisos);
                Assert.DoesNotContain("d13.administrar_usuarios_y_roles", sesion.Permisos);
                Assert.DoesNotContain(principal.Pantallas, pantalla => pantalla is PantallaUsuariosViewModel or PantallaCrearRolViewModel);

                using var contexto = SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles);
                var rol = await servicio.CrearRolParaServicio(ComandoCrearRol(nombreRol), ct);
                Assert.False(rol.Exito);
                Assert.Equal("E-SEG-PERMISO-DENEGADO", rol.Error?.Codigo);

                var alta = await servicio.CrearUsuarioParaServicio(
                    new CrearUsuarioComando(
                        Guid.CreateVersion7(), Guid.CreateVersion7(), "alta.legado", clave, false, null,
                        [new AsignacionRolSolicitada(Guid.Parse(RolCajeroId), new DateOnly(2026, 1, 1), null)]), ct);
                Assert.False(alta.Exito);
                Assert.Equal("E-SEG-PERMISO-DENEGADO", alta.Error?.Codigo);
            });
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_rol WHERE nombre = @nombreRol;", new { nombreRol }));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_usuario WHERE nombre_usuario = 'alta.legado';"));
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-32/CA-7")]
    [Trait("Criterio", "SCRUM-32/CA-9")]
    public async Task Suplencia_RepresentanteRegistraYElRepresentanteOAdministradorCierra(bool cierrePorAdministrador)
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "SuplenciaPrueba#2026";
        const string representanteId = "4c87f77b-deed-55a2-ac01-f70f80e03581";
        const string oficialId = "3907235b-8e5f-5c1a-9303-cf24aa7c4dbd";
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var hashClave = new DerivadorClaves().Derivar(clave);
        var (rutaBase, usuarioId) = CrearBaseCifradaConUsuario(
            "suplencia-pantalla.db", claveBase, "representante.prueba", hashClave,
            "0102030420", rolId: representanteId);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using (var cn = fabrica.Abrir())
        {
            SembrarUsuarioEnConexion(cn, "admin.suplencia", hashClave, "0102030453", "N", "ACTIVO", RolAdminId, null);
            using var tx = cn.BeginTransaction(deferred: false);
            await cn.ExecuteAsync("""
                UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE estado = 'ABIERTA';
                UPDATE reg_fecha_operativa SET estado = 'CERRADA', cerrada_en = '2026-12-03T08:00:00.000Z'
                    WHERE estado = 'EN_CIERRE';
                INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
                VALUES (@id, '2026-12-03', 'ABIERTA', '2026-12-03T08:00:00.000Z', @actor);
                """, new { id = Guid.CreateVersion7().ToString("D"), actor = SesionActual.UsuarioSistemaId.ToString("D") }, tx);
            tx.Commit();
        }

        using var rsaCa = RSA.Create(2048);
        using var ca = CrearCaInterna(rsaCa);
        using var rsaServidor = RSA.Create(2048);
        using var certificado = CrearCertificadoFirmadoPorCa("CN=localhost", rsaServidor, ca);
        var rutaPfx = Path.Combine(CarpetaTemporal, "suplencia-pantalla.pfx");
        const string clavePfx = "pfx-suplencia";
        File.WriteAllBytes(rutaPfx, certificado.Export(X509ContentType.Pfx, clavePfx));
        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
            [
                "--environment=Development", "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2", $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}", $"--Datos:RutaBase={rutaBase}",
                $"--Datos:ClaveBase={claveBase}", "--Datos:Proteccion=Ninguna",
            ]);
        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>().Features
                .GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = ca,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(ca),
            });
            await SesionAvalonia.EjecutarAsync(async () =>
            {
                using var principal = new MainWindowViewModel(new CatalogoPantallas(canal), canal);
                var sesion = await EntrarDesdeMenuAsync(principal, "representante.prueba", clave);
                Assert.Equal(usuarioId, sesion.UsuarioId);
                Assert.Contains("REPRESENTANTE_LEGAL", sesion.Roles);
                var pantalla = Assert.Single(principal.Pantallas.OfType<PantallaSuplenciaViewModel>());
                Assert.True(pantalla.PuedeRegistrar);
                Assert.True(pantalla.PuedeCerrar);
                pantalla.Desde = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
                pantalla.Hasta = new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);
                pantalla.Motivo = "Suplencia para prueba aislada";
                await pantalla.RegistrarCommand.ExecuteAsync(null);
                Assert.StartsWith("Suplencia registrada por ", pantalla.Mensaje);
                var suplenciaId = pantalla.SuplenciaId;
                var fila = Assert.Single(pantalla.PaginadorSuplencias.Elementos);
                Assert.Equal(suplenciaId, fila.SuplenciaId);
                Assert.Equal("2026-11-30 al 2026-12-18", fila.Periodo);
                Assert.Equal("Vigente", fila.Estado);
                Assert.True(Guid.TryParseExact(suplenciaId, "D", out var id));
                Assert.NotEqual(Guid.Empty, id);
                using var verificacion = fabrica.Abrir();
                Assert.Equal(1L, await verificacion.ExecuteScalarAsync<long>("""
                    SELECT count(*) FROM aud_suplencia_rol
                    WHERE suplencia_rol_id = @id AND usuario_suplente_id = @usuario AND rol_titular_id = @titular
                        AND rol_suplido_id = @suplido AND desde = '2026-11-30' AND hasta = '2026-12-18'
                        AND estado = 'VIGENTE' AND registrado_por = @usuario AND fecha_cierre IS NULL;
                    """, new { id = suplenciaId, usuario = usuarioId.ToString("D"), titular = representanteId, suplido = oficialId }));
                Assert.Equal(1L, await verificacion.ExecuteScalarAsync<long>("""
                    SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @usuario AND rol_id = @rol
                        AND desde = '2026-11-30' AND hasta = '2026-12-18';
                    """, new { usuario = usuarioId.ToString("D"), rol = oficialId }));

                var actorCierre = usuarioId;
                if (cierrePorAdministrador)
                {
                    principal.ManejarErrorSesion("E-SEG-SESION");
                    Assert.False(pantalla.PuedeRegistrar);
                    Assert.False(pantalla.PuedeCerrar);
                    Assert.Empty(pantalla.PaginadorSuplencias.Elementos);
                    var admin = await EntrarDesdeMenuAsync(principal, "admin.suplencia", clave);
                    Assert.Contains("ADMINISTRADOR_SISTEMA", admin.Roles);
                    Assert.Same(pantalla, Assert.Single(principal.Pantallas.OfType<PantallaSuplenciaViewModel>()));
                    Assert.False(pantalla.PuedeRegistrar);
                    Assert.True(pantalla.PuedeCerrar);
                    await pantalla.RegistrarCommand.ExecuteAsync(null);
                    Assert.Equal("Inicie sesión como representante legal para registrar su suplencia.", pantalla.Mensaje);
                    actorCierre = admin.UsuarioId;
                }

                pantalla.SuplenciaId = suplenciaId;
                pantalla.FechaCierre = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
                await pantalla.CerrarCommand.ExecuteAsync(null);
                Assert.Equal("Suplencia finalizada. Fecha de cierre: 03/12/2026", pantalla.Mensaje);
                if (!cierrePorAdministrador)
                {
                    Assert.Equal("Finalizada", Assert.Single(pantalla.PaginadorSuplencias.Elementos).Estado);
                }
                Assert.Equal(1L, await verificacion.ExecuteScalarAsync<long>("""
                    SELECT count(*) FROM aud_suplencia_rol WHERE suplencia_rol_id = @id AND estado = 'FINALIZADA'
                        AND fecha_cierre = '2026-12-03' AND cerrado_por = @actor;
                    """, new { id = suplenciaId, actor = actorCierre.ToString("D") }));
                Assert.Equal(1L, await verificacion.ExecuteScalarAsync<long>("""
                    SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @usuario AND rol_id = @rol
                        AND desde = '2026-11-30' AND hasta = '2026-12-03';
                    """, new { usuario = usuarioId.ToString("D"), rol = oficialId }));
            });
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-32/CA-8")]
    public Task AsignarOficial_SinFinOFueraDelPeriodo_RechazaEnServicioYSqlite(bool sinFechaFin) =>
        ConRepresentantePorGrpcAsync(async (servicio, cn, admin, representante, ct) =>
        {
            var suplencia = PrepararComandoSuplencia(representante.UsuarioId);
            using (SesionActual.Establecer(representante.UsuarioId, representante.NombreUsuario, representante.SesionUsuarioId, representante.Roles))
            {
                var registro = await servicio.RegistrarSuplenciaParaServicio(suplencia, ct);
                Assert.True(registro.Exito, registro.Error?.Mensaje);
            }

            DateOnly? hasta = sinFechaFin ? null : suplencia.Hasta.AddDays(1);
            var rechazo = await servicio.AsignarRolParaServicio(
                new AsignarRolComando(Guid.CreateVersion7(), representante.UsuarioId, Rol.OficialCumplimientoId, suplencia.Desde, hasta), ct);
            Assert.False(rechazo.Exito);
            Assert.Equal("E-AUD-012", rechazo.Error?.Codigo);

            FuncionesSql.Registrar(cn, () => admin.SesionUsuarioId);
            await ComprobarRechazoSqliteAsync(cn, "E-AUD-012", """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-11-30', @hasta, @actor);
                """, new
            {
                usuarioId = representante.UsuarioId.ToString("D"),
                rolId = Rol.OficialCumplimientoId.ToString("D"),
                hasta = sinFechaFin ? null : "2026-12-19",
                actor = admin.UsuarioId.ToString("D"),
            });

            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("""
                SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @usuarioId AND rol_id = @rolId;
                """, new { usuarioId = representante.UsuarioId.ToString("D"), rolId = Rol.OficialCumplimientoId.ToString("D") }));
            var permitida = await servicio.AsignarRolParaServicio(
                new AsignarRolComando(Guid.CreateVersion7(), representante.UsuarioId, Rol.OficialCumplimientoId, suplencia.Desde, suplencia.Hasta), ct);
            Assert.True(permitida.Exito, permitida.Error?.Mensaje);
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>("""
                SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @usuarioId AND rol_id = @rolId
                    AND desde = '2026-11-30' AND hasta = '2026-12-18';
                """, new { usuarioId = representante.UsuarioId.ToString("D"), rolId = Rol.OficialCumplimientoId.ToString("D") }));
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>("""
                SELECT count(*) FROM aud_usuario_rol WHERE usuario_id = @usuarioId AND rol_id = @rolId;
                """, new { usuarioId = representante.UsuarioId.ToString("D"), rolId = Rol.OficialCumplimientoId.ToString("D") }));
        });

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-10")]
    public Task RegistrarSuplencia_ParDistintoDelAprobado_RechazaEnServicioYSqlite() =>
        ConRepresentantePorGrpcAsync(async (servicio, cn, _, representante, ct) =>
        {
            var otroRolId = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
            var comando = PrepararComandoSuplencia(representante.UsuarioId) with { RolSuplidoId = otroRolId };
            using var contexto = SesionActual.Establecer(representante.UsuarioId, representante.NombreUsuario, representante.SesionUsuarioId, representante.Roles);
            var rechazo = await servicio.RegistrarSuplenciaParaServicio(comando, ct);
            Assert.False(rechazo.Exito);
            Assert.Equal("E-AUD-017", rechazo.Error?.Codigo);

            FuncionesSql.Registrar(cn, () => representante.SesionUsuarioId);
            await ComprobarRechazoSqliteAsync(cn, "E-AUD-017", SqlInsertarSuplenciaPrueba, new
            {
                id = Guid.CreateVersion7().ToString("D"),
                suplente = representante.UsuarioId.ToString("D"),
                titular = Rol.RepresentanteLegalId.ToString("D"),
                suplido = otroRolId.ToString("D"),
                actor = representante.UsuarioId.ToString("D"),
            });
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_suplencia_rol;"));
        });

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-12")]
    public Task RegistrarSuplencia_LeeElPlazoVigenteYSqliteImpideSuperarTreinta() =>
        ConRepresentantePorGrpcAsync(async (servicio, cn, _, representante, ct) =>
        {
            const string insertarVersion = """
                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde)
                SELECT @id, articulo_id, codigo, @valor, unidad, @desde FROM reg_parametro_normativo
                WHERE codigo = 'PLAZO_SUPLENCIA_OC' AND valor = 30;
                """;
            Assert.Equal(30L, await cn.QuerySingleAsync<long>(
                "SELECT valor FROM reg_parametro_normativo WHERE codigo = 'PLAZO_SUPLENCIA_OC' AND vigente_hasta IS NULL;"));
            Assert.Equal(1, await cn.ExecuteAsync("""
                UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-29'
                WHERE codigo = 'PLAZO_SUPLENCIA_OC' AND vigente_hasta IS NULL;
                """));
            await ComprobarRechazoSqliteAsync(cn, "E-REG-007", insertarVersion,
                new { id = Guid.CreateVersion7().ToString("D"), valor = 31, desde = "2026-11-30" });
            Assert.Equal(1, await cn.ExecuteAsync(insertarVersion,
                new { id = Guid.CreateVersion7().ToString("D"), valor = 10, desde = "2026-11-30" }));

            var comando = PrepararComandoSuplencia(representante.UsuarioId);
            using var contexto = SesionActual.Establecer(representante.UsuarioId, representante.NombreUsuario, representante.SesionUsuarioId, representante.Roles);
            var rechazo = await servicio.RegistrarSuplenciaParaServicio(comando, ct);
            Assert.False(rechazo.Exito);
            Assert.Equal("E-AUD-018", rechazo.Error?.Codigo);
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_suplencia_rol;"));

            FuncionesSql.Registrar(cn, () => representante.SesionUsuarioId);
            await ComprobarRechazoSqliteAsync(cn, "E-AUD-018", SqlInsertarSuplenciaPrueba, new
            {
                id = Guid.CreateVersion7().ToString("D"),
                suplente = representante.UsuarioId.ToString("D"),
                titular = Rol.RepresentanteLegalId.ToString("D"),
                suplido = Rol.OficialCumplimientoId.ToString("D"),
                actor = representante.UsuarioId.ToString("D"),
            });

            var corta = comando with { ComandoId = Guid.CreateVersion7(), Hasta = new DateOnly(2026, 12, 11) };
            var aceptada = await servicio.RegistrarSuplenciaParaServicio(corta, ct);
            Assert.True(aceptada.Exito, aceptada.Error?.Mensaje);
            var datos = Assert.IsType<SuplenciaRegistradaDto>(aceptada.Datos);
            Assert.InRange(datos.DiasHabiles, 1, 10);
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_suplencia_rol WHERE hasta = '2026-12-11';"));
        });

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-13")]
    public Task RegistrarSuplencia_AdministradorEnLugarDelRepresentante_RechazaEnServicioYSqlite() =>
        ConRepresentantePorGrpcAsync(async (servicio, cn, admin, representante, ct) =>
        {
            var rechazo = await servicio.RegistrarSuplenciaParaServicio(PrepararComandoSuplencia(representante.UsuarioId), ct);
            Assert.False(rechazo.Exito);
            Assert.Equal("E-AUD-017", rechazo.Error?.Codigo);

            FuncionesSql.Registrar(cn, () => admin.SesionUsuarioId);
            await ComprobarRechazoSqliteAsync(cn, "E-AUD-017", SqlInsertarSuplenciaPrueba, new
            {
                id = Guid.CreateVersion7().ToString("D"),
                suplente = representante.UsuarioId.ToString("D"),
                titular = Rol.RepresentanteLegalId.ToString("D"),
                suplido = Rol.OficialCumplimientoId.ToString("D"),
                actor = admin.UsuarioId.ToString("D"),
            });
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_suplencia_rol;"));
        });

    private const string SqlInsertarSuplenciaPrueba = """
        INSERT INTO aud_suplencia_rol
            (suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id, desde, hasta, motivo, estado, registrado_por)
        VALUES (@id, @suplente, @titular, @suplido, '2026-11-30', '2026-12-18', 'Prueba de suplencia', 'VIGENTE', @actor);
        """;

    private static RegistrarSuplenciaComando PrepararComandoSuplencia(Guid representanteId) =>
        new(Guid.CreateVersion7(), representanteId, Rol.RepresentanteLegalId, Rol.OficialCumplimientoId, null,
            new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 18), "Prueba de suplencia", OmitirAsignacionRol: true);

    private Task ConRepresentantePorGrpcAsync(
        Func<ServicioAdministrarUsuariosYRoles, SqliteConnection, ResultadoInicioSesionCliente, ResultadoInicioSesionCliente, CancellationToken, Task> comprobar) =>
        ConAdministradorPorGrpcAsync(async (canal, servicio, cn, admin, ct) =>
        {
            const string nombre = "representante.aceptacion";
            const string clave = "SuplenciaPrueba#2026";
            var usuarioId = SembrarUsuarioEnConexion(cn, nombre, new DerivadorClaves().Derivar(clave),
                "0102030462", "N", "ACTIVO", Rol.RepresentanteLegalId.ToString("D"), null);
            ResultadoInicioSesionCliente? representante = null;
            await SesionAvalonia.EjecutarAsync(async () =>
            {
                using var principal = new MainWindowViewModel(new CatalogoPantallas(canal), canal);
                representante = await EntrarDesdeMenuAsync(principal, nombre, clave);
            });
            Assert.NotNull(representante);
            Assert.Equal(usuarioId, representante.UsuarioId);
            Assert.Contains("REPRESENTANTE_LEGAL", representante.Roles);
            await comprobar(servicio, cn, admin, representante, ct);
        });

    private static async Task ComprobarRechazoSqliteAsync(SqliteConnection cn, string codigo, string sql, object parametros)
    {
        var error = await Assert.ThrowsAsync<SqliteException>(() => cn.ExecuteAsync(sql, parametros));
        Assert.Equal(1811, error.SqliteExtendedErrorCode);
        Assert.Contains(codigo + ":", error.Message, StringComparison.Ordinal);
    }

    private static async Task<ResultadoInicioSesionCliente> EntrarDesdeMenuAsync(
        MainWindowViewModel principal, string usuario, string clave)
    {
        var login = Assert.IsType<PantallaAdministracionViewModel>(principal.PantallaActiva);
        ResultadoInicioSesionCliente? sesion = null;
        void RecibirSesion(ResultadoInicioSesionCliente resultado) => sesion = resultado;
        login.SesionIniciada += RecibirSesion;
        try
        {
            login.NombreUsuario = usuario;
            login.Contrasenia = clave;
            await login.IniciarSesionCommand.ExecuteAsync(null);
        }
        finally
        {
            login.SesionIniciada -= RecibirSesion;
        }

        Assert.Null(login.MensajeError);
        Assert.True(principal.EstaAutenticado);
        return Assert.IsType<ResultadoInicioSesionCliente>(sesion);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    [Trait("Criterio", "SCRUM-31/CA-3")]
    public async Task RecuperacionCaptura_ExigeCuentaOriginal_InclusoSinPantallaAutorizada()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "Recuperacion#2026";
        var derivador = new DerivadorClaves();
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (ruta, originalId) = CrearBaseCifradaConUsuario("recuperacion.db", claveBase,
            "original.recuperacion", derivador.Derivar(clave), "0102030421", rolId: RolAdminId);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = ruta, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using (var cn = fabrica.Abrir())
        {
            SembrarUsuarioEnConexion(cn, "otra.recuperacion", derivador.Derivar(clave), "0102030422", "N", "ACTIVO", RolCajeroId, null);
        }

        using var rsaCa = RSA.Create(2048);
        using var ca = CrearCaInterna(rsaCa);
        using var rsaServidor = RSA.Create(2048);
        using var certificado = CrearCertificadoFirmadoPorCa("CN=localhost", rsaServidor, ca);
        var rutaPfx = Path.Combine(CarpetaTemporal, "recuperacion.pfx");
        const string clavePfx = "recuperacion-pfx";
        File.WriteAllBytes(rutaPfx, certificado.Export(X509ContentType.Pfx, clavePfx));
        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development", "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2", $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}", $"--Datos:RutaBase={ruta}",
            $"--Datos:ClaveBase={claveBase}", "--Datos:Proteccion=Ninguna",
        ]);
        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>().Features
                .GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var transporte = new TransporteRecuperacion(new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert is not null
                    && CanalServicio.CalcularHuellaSpki(cert) == CanalServicio.CalcularHuellaSpki(certificado),
            });
            using var canal = new CanalServicio(transporte, new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                MaximoIntentosEscritura = 1,
            }, calculadorEspera: _ => TimeSpan.Zero);

            await SesionAvalonia.EjecutarAsync(async () =>
            {
                var catalogo = new CatalogoPantallas(canal);
                using var shell = new MainWindowViewModel(catalogo, canal);
                var login = Assert.IsType<PantallaAdministracionViewModel>(shell.PantallaActiva);
                var rol = Assert.Single(catalogo.Pantallas.OfType<PantallaCrearRolViewModel>());
                async Task Entrar(string nombre)
                {
                    login.NombreUsuario = nombre;
                    login.Contrasenia = clave;
                    await login.IniciarSesionCommand.ExecuteAsync(null);
                    Assert.Null(login.MensajeError);
                    Assert.True(shell.EstaAutenticado);
                }

                await Entrar("original.recuperacion");
                Assert.Contains(rol, shell.Pantallas);
                rol.Nombre = "Rol recuperacion";
                rol.PermisosTexto = "d1.depositar;0";
                await rol.CrearCommand.ExecuteAsync(null);
                Assert.True(canal.VerificacionPendiente);
                Assert.False(shell.CapturaHabilitada);
                Assert.True(shell.PuedeVerificarCaptura);
                Assert.Equal(1, transporte.EscriturasInterrumpidas);

                shell.ManejarErrorSesion("E-SEG-SESION-VENCIDA");
                Assert.False(shell.EstaAutenticado);
                await Entrar("otra.recuperacion");
                Assert.False(shell.PuedeVerificarCaptura);
                Assert.True(shell.RequiereCuentaDeCaptura);
                Assert.False(shell.CapturaHabilitada);
                shell.ReautenticarCapturaCommand.Execute(null);
                Assert.False(shell.EstaAutenticado);
                Assert.Same(login, shell.PantallaActiva);

                using (var cn = fabrica.Abrir())
                {
                    cn.Execute(
                        """
                        UPDATE aud_usuario_rol SET hasta = '2026-01-02' WHERE usuario_id = @usuario AND rol_id = @admin;
                        INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                        VALUES (@usuario, @cajero, '2026-01-03', NULL, @asignador);
                        """,
                        new
                        {
                            usuario = originalId.ToString("D"),
                            admin = RolAdminId,
                            cajero = RolCajeroId,
                            asignador = SesionActual.UsuarioSistemaId.ToString("D"),
                        });
                }
                await Entrar("original.recuperacion");
                Assert.DoesNotContain(rol, shell.Pantallas);
                Assert.True(shell.PuedeVerificarCaptura);
                transporte.PermitirConsulta = true;
                await shell.VerificarCapturaCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(canal.VerificacionPendiente);
                Assert.True(shell.CapturaHabilitada);
                Assert.False(shell.PuedeVerificarCaptura);
                Assert.Contains("confirmó", shell.MensajeEstado);
            });
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    private sealed class TransporteRecuperacion(HttpMessageHandler interior) : DelegatingHandler(interior)
    {
        public bool PermitirConsulta { get; set; }
        public int EscriturasInterrumpidas { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.AbsolutePath.Split('/').Last();
            if (metodo == "ConsultarEstadoComando" && !PermitirConsulta)
            {
                return NoDisponible();
            }

            var respuesta = await base.SendAsync(request, cancellationToken);
            if (metodo != "CrearRol")
            {
                return respuesta;
            }

            // La respuesta real se recibió, pero el cliente observa incertidumbre de transporte.
            await respuesta.Content.LoadIntoBufferAsync(cancellationToken);
            Assert.Equal("0", respuesta.TrailingHeaders.GetValues("grpc-status").Single());
            respuesta.Dispose();
            EscriturasInterrumpidas++;
            return NoDisponible();
        }

        private static HttpResponseMessage NoDisponible()
        {
            var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent([]),
            };
            respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            respuesta.Headers.TryAddWithoutValidation("grpc-status", "14");
            return respuesta;
        }
    }

    private (string RutaBase, Guid UsuarioId) CrearBaseCifradaConUsuario(
        string nombreArchivo,
        string claveCifrado,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string? rolId = null,
        IReadOnlyList<string>? permisosRol = null)
    {
        var destino = Path.Combine(CarpetaTemporal, nombreArchivo);
        File.Move(RutaBase, destino);
        using (var copia = new SqliteConnection(FabricaConexiones.CadenaConexion(destino, clave: null, cifrada: false)))
        {
            copia.Open();
            EjecutarSqlDirecto(copia, "PRAGMA journal_mode = DELETE;");
            EjecutarSqlDirecto(copia, "PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4;");
            var claveSql = claveCifrado.Replace("'", "''", StringComparison.Ordinal);
            EjecutarSqlDirecto(copia, $"PRAGMA rekey = '{claveSql}';");
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var cn = fabrica.Abrir();
        var usuarioId = SembrarUsuarioEnConexion(cn, nombreUsuario, hashClave, cedula, "N", "ACTIVO", rolId, permisosRol);
        return (destino, usuarioId);
    }

    private static Guid SembrarUsuarioEnConexion(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string tipoPersona,
        string estado,
        string? rolId,
        IReadOnlyList<string>? permisosRol)
    {
        var usuarioId = Guid.CreateVersion7();

        using var tx = cn.BeginTransaction(deferred: false);

        var personaId = SembrarPersonaEnConexion(cn, cedula, tipoPersona, tx);
        cn.Execute(
            """
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, @estado, '2026-01-01'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                estado,
            },
            tx);

        if (rolId is not null)
        {
            cn.Execute(
                """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
                """,
                new
                {
                    usuarioId = usuarioId.ToString("D"),
                    rolId,
                    asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);

            if (permisosRol is not null)
            {
                foreach (var permiso in permisosRol)
                {
                    cn.Execute(
                        """
                        INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                        VALUES (@rolId, @permiso, 0);
                        """,
                        new { rolId, permiso },
                        tx);
                }
            }
        }

        tx.Commit();
        return usuarioId;
    }

    private static Guid SembrarPersonaEnConexion(
        SqliteConnection cn,
        string cedula,
        string tipoPersona = "N",
        SqliteTransaction? tx = null)
    {
        var personaId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, @tipoPersona, @tipoId, @cedula, 'Usuario', @apellidos, @razonSocial,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                tipoPersona,
                tipoId = tipoPersona == "J" ? "R" : "C",
                cedula,
                apellidos = tipoPersona == "N" ? "Prueba" : null,
                razonSocial = tipoPersona == "J" ? "Entidad Prueba" : null,
            },
            tx);

        return personaId;
    }

    private static void EjecutarSqlDirecto(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static string ProtegerParaPrueba(string contrasenia) =>
        OperatingSystem.IsWindows()
            ? ServidorGrpc.ProtegerContraseniaCertificado(contrasenia)
            : throw new PlatformNotSupportedException("DPAPI solo se prueba en Windows.");

    private static X509Certificate2 CrearCaInterna(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA Prueba", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(60));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());

        using var soloPublico = req.Create(
            certCa,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(30),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }
}
