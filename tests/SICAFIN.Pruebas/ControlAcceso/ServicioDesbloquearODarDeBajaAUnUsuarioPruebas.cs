using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

[CollectionDefinition("Gestion de acceso de usuarios", DisableParallelization = true)]
public sealed class ColeccionGestionAccesoUsuarios { }

[Collection("Gestion de acceso de usuarios")]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-142")]
public sealed class ServicioDesbloquearODarDeBajaAUnUsuarioPruebas : BaseDePrueba
{
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolContadorId = "8478405f-5c9c-57f9-a00f-b3926dd687fd";
    private const string IdRolActas = "9ebd01bb-dc09-51e1-a43c-21ce36f442ea";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public async Task Desbloquear_UsuarioBloqueadoTrasCincoFallos_RestableceActivoReiniciaContadorYPermiteIngreso()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveUsuario = "Clave!Cajero#2026";
        var derivador = new DerivadorClaves();
        var hashUsuario = derivador.Derivar(claveUsuario);
        var hashAdmin = derivador.Derivar("Clave!Admin#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.ca1", hashAdmin, "0102030901", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, cajeroId, _) = SembrarUsuarioConSesion("cajero.ca1", hashUsuario, "0102030902", "ACTIVO", RolCajeroId, ["d1.depositar"]);
        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);

        var servicioLogin = CrearServicioLogin(contextoSesion, reloj);
        for (var i = 0; i < 5; i++)
        {
            var fallo = await servicioLogin.IniciarSesion(
                new IniciarSesionComando(Guid.CreateVersion7(), "cajero.ca1", "ClaveIncorrecta!", "127.0.0.1", "escritorio"),
                ct);
            Assert.True(fallo.EsFallo);
        }

        using (var cnVerif = AbrirConexionDirecta())
        {
            Assert.Equal("BLOQUEADO", await cnVerif.ExecuteScalarAsync<string>(
                "SELECT estado FROM aud_usuario WHERE usuario_id = @id;",
                new { id = cajeroId.ToString("D") }));
        }

        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);
        var comandoId = Guid.CreateVersion7();
        var desbloqueo = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(comandoId, cajeroId, AccionAccesoUsuario.Desbloquear),
            ct);

        Assert.True(desbloqueo.EsExito);
        Assert.Equal("DESBLOQUEAR", desbloqueo.Valor.Accion);
        Assert.Equal("ACTIVO", desbloqueo.Valor.Estado);
        Assert.Null(desbloqueo.Valor.FechaBaja);
        // Decisión PO (Issue #60 diferido a V2: debe_cambiar_clave + RPC CambiarClave): en V1 es false
        // y se exige nueva autenticación revocando las sesiones activas previas.
        Assert.False(desbloqueo.Valor.RequiereCambioClave);
        Assert.Equal(0, desbloqueo.Valor.IntentosFallidosActuales);
        Assert.Equal(1, desbloqueo.Valor.SesionesCerradas);

        var reingreso = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "cajero.ca1", claveUsuario, "127.0.0.1", "escritorio"),
            ct);
        Assert.True(reingreso.EsExito);
        Assert.Equal("cajero.ca1", reingreso.Valor.NombreUsuario);

        using var cnFinal = AbrirConexionDirecta();
        Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public async Task Desbloquear_UsuarioBloqueadoConSesionesActivas_RevocaSesionesRechazaTokenPrevioYExigeNuevoIngreso()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveUsuario = "Clave!CajeroSes#2026";
        var derivador = new DerivadorClaves();
        var hashUsuario = derivador.Derivar(claveUsuario);
        var hashAdmin = derivador.Derivar("Clave!AdminSes#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion(
            "admin.desbloq.ses",
            hashAdmin,
            "0102030930",
            "ACTIVO",
            RolAdminId,
            [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, cajeroId, _) = SembrarUsuarioConSesion(
            "cajero.desbloq.ses",
            hashUsuario,
            "0102030931",
            "ACTIVO",
            RolCajeroId,
            ["d1.depositar"],
            abrirSesion: false);

        // Siembra adicionalmente una sesión histórica ya cerrada para comprobar que no dispara E-AUD-003 ni altera el conteo.
        var sesionHistoricaCerradaId = Guid.CreateVersion7();
        const string finHistorico = "2026-11-26T11:30:00.000Z";
        using (var cnSeed = AbrirConexionDirecta())
        {
            using var txSeed = cnSeed.BeginTransaction(deferred: false);
            cnSeed.Execute(
                """
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token)
                VALUES (@sid, @uid, '2026-11-26T10:00:00.000Z', @fin, '127.0.0.1', 'terminal-previo', 'EXITO', @huella);
                """,
                new
                {
                    sid = sesionHistoricaCerradaId.ToString("D"),
                    uid = cajeroId.ToString("D"),
                    fin = finHistorico,
                    huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                },
                txSeed);
            txSeed.Commit();
        }

        var (uowLogin, fabrica) = CrearUnidadDeTrabajoConFabrica(contextoSesion, reloj);
        var servicioLogin = new ServicioIniciarSesion(
            uowLogin,
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            new DerivadorClaves(),
            contextoSesion,
            reloj,
            maxIntentosFallidos: 5);
        var validadorSesion = new ValidadorSesion(
            fabrica,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 30 }),
            NullLogger<ValidadorSesion>.Instance,
            reloj);

        // 1. El usuario abre dos sesiones activas legítimas antes del bloqueo.
        var login1 = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "cajero.desbloq.ses", claveUsuario, "127.0.0.1", "terminal-1"),
            ct);
        var login2 = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "cajero.desbloq.ses", claveUsuario, "127.0.0.1", "terminal-2"),
            ct);
        Assert.True(login1.EsExito);
        Assert.True(login2.EsExito);
        Assert.False(string.IsNullOrWhiteSpace(login1.Valor.TokenSesion));
        Assert.False(string.IsNullOrWhiteSpace(login2.Valor.TokenSesion));

        validadorSesion.RegistrarActividad(login1.Valor.SesionUsuarioId);
        validadorSesion.RegistrarActividad(login2.Valor.SesionUsuarioId);
        Assert.True((await validadorSesion.ValidarToken(login1.Valor.TokenSesion, ct)).EsValida);
        Assert.True((await validadorSesion.ValidarToken(login2.Valor.TokenSesion, ct)).EsValida);

        // 2. Cinco intentos fallidos bloquean la cuenta manteniendo las dos sesiones previas aún sin fecha de fin.
        reloj.Advance(TimeSpan.FromMinutes(1));
        for (var i = 0; i < 5; i++)
        {
            var fallo = await servicioLogin.IniciarSesion(
                new IniciarSesionComando(Guid.CreateVersion7(), "cajero.desbloq.ses", "ClaveIncorrecta!", "127.0.0.1", "terminal-atacante"),
                ct);
            Assert.True(fallo.EsFallo);
        }

        using (var cnBloq = AbrirConexionDirecta())
        {
            Assert.Equal("BLOQUEADO", await cnBloq.ExecuteScalarAsync<string>(
                "SELECT estado FROM aud_usuario WHERE usuario_id = @id;",
                new { id = cajeroId.ToString("D") }));
            Assert.Equal(2L, await cnBloq.ExecuteScalarAsync<long>(
                """
                SELECT COUNT(*) FROM aud_sesion_usuario
                WHERE usuario_id = @id
                  AND resultado = 'EXITO'
                  AND fin IS NULL;
                """,
                new { id = cajeroId.ToString("D") }));
        }

        // 3. El administrador desbloquea al usuario: en la misma transacción revoca todas sus sesiones activas.
        reloj.Advance(TimeSpan.FromMinutes(1));
        var instanteDesbloqueoEsperado = reloj.GetUtcNow().ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);
        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);

        var desbloqueo = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), cajeroId, AccionAccesoUsuario.Desbloquear),
            ct);

        Assert.True(desbloqueo.EsExito);
        Assert.Equal("DESBLOQUEAR", desbloqueo.Valor.Accion);
        Assert.Equal("ACTIVO", desbloqueo.Valor.Estado);
        Assert.Null(desbloqueo.Valor.FechaBaja);
        // Decisión PO (Issue #60 diferido a V2: columna debe_cambiar_clave + RPC CambiarClave):
        // RequiereCambioClave es false en V1 y el reingreso se exige mediante revocación de sesiones activas.
        Assert.False(desbloqueo.Valor.RequiereCambioClave);
        Assert.Equal(0, desbloqueo.Valor.IntentosFallidosActuales);
        Assert.Equal(0, desbloqueo.Valor.RolesCerrados);
        Assert.Equal(2, desbloqueo.Valor.SesionesCerradas);

        // 4. aud_sesion_usuario refleja el cierre de las dos sesiones abiertas y conserva intacta la histórica.
        using (var cnDesbloq = AbrirConexionDirecta())
        {
            Assert.Equal(0L, await cnDesbloq.ExecuteScalarAsync<long>(
                """
                SELECT COUNT(*) FROM aud_sesion_usuario
                WHERE usuario_id = @id
                  AND resultado = 'EXITO'
                  AND fin IS NULL;
                """,
                new { id = cajeroId.ToString("D") }));
            Assert.Equal(instanteDesbloqueoEsperado, await cnDesbloq.ExecuteScalarAsync<string?>(
                "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @sid;",
                new { sid = login1.Valor.SesionUsuarioId.ToString("D") }));
            Assert.Equal(instanteDesbloqueoEsperado, await cnDesbloq.ExecuteScalarAsync<string?>(
                "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @sid;",
                new { sid = login2.Valor.SesionUsuarioId.ToString("D") }));
            Assert.Equal(finHistorico, await cnDesbloq.ExecuteScalarAsync<string?>(
                "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @sid;",
                new { sid = sesionHistoricaCerradaId.ToString("D") }));
            Assert.Equal(0L, await cnDesbloq.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }

        // 5. ValidadorSesion rechaza ambos tokens previos aunque el usuario ya esté ACTIVO y dentro de la ventana de inactividad.
        var validacionPrevia1 = await validadorSesion.ValidarToken(login1.Valor.TokenSesion, ct);
        var validacionPrevia2 = await validadorSesion.ValidarToken(login2.Valor.TokenSesion, ct);
        Assert.False(validacionPrevia1.EsValida);
        Assert.Equal("E-SEG-SESION", validacionPrevia1.CodigoError);
        Assert.False(validacionPrevia2.EsValida);
        Assert.Equal("E-SEG-SESION", validacionPrevia2.CodigoError);

        // 6. El usuario debe autenticarse nuevamente para obtener una sesión activa válida.
        reloj.Advance(TimeSpan.FromSeconds(10));
        var reingreso = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "cajero.desbloq.ses", claveUsuario, "127.0.0.1", "terminal-nuevo"),
            ct);
        Assert.True(reingreso.EsExito);
        Assert.NotEqual(login1.Valor.SesionUsuarioId, reingreso.Valor.SesionUsuarioId);
        Assert.NotEqual(login2.Valor.SesionUsuarioId, reingreso.Valor.SesionUsuarioId);
        Assert.False(string.IsNullOrWhiteSpace(reingreso.Valor.TokenSesion));

        validadorSesion.RegistrarActividad(reingreso.Valor.SesionUsuarioId);
        var validacionNueva = await validadorSesion.ValidarToken(reingreso.Valor.TokenSesion, ct);
        Assert.True(validacionNueva.EsValida);
        Assert.Equal(reingreso.Valor.SesionUsuarioId, validacionNueva.Sesion!.SesionId);

        using var cnFinal = AbrirConexionDirecta();
        Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public async Task DarDeBaja_UsuarioActivoConRolesYSesionAbierta_MarcaBajaCierraRolesYRevocaSesionesConservandoHistorial()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveUsuario = "Clave!Cajero#2026";
        var derivador = new DerivadorClaves();
        var hashUsuario = derivador.Derivar(claveUsuario);
        var hashAdmin = derivador.Derivar("Clave!Admin#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.baja", hashAdmin, "0102030903", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, cajeroId, sesionCajeroId) = SembrarUsuarioConSesion("cajero.baja", hashUsuario, "0102030904", "ACTIVO", RolCajeroId, ["d1.depositar"]);
        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);

        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);
        var resultado = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), cajeroId, AccionAccesoUsuario.DarDeBaja, FechaOperativaSemilla),
            ct);

        Assert.True(resultado.EsExito);
        Assert.Equal("DAR_DE_BAJA", resultado.Valor.Accion);
        Assert.Equal("BAJA", resultado.Valor.Estado);
        Assert.Equal(FechaOperativaSemilla, resultado.Valor.FechaBaja);
        Assert.False(resultado.Valor.RequiereCambioClave);
        Assert.Equal(1, resultado.Valor.RolesCerrados);
        Assert.Equal(1, resultado.Valor.SesionesCerradas);

        using (var cn = AbrirConexionDirecta())
        {
            var filaUsuario = await cn.QuerySingleAsync<(string Estado, string? FechaBaja)>(
                "SELECT estado AS Estado, fecha_baja AS FechaBaja FROM aud_usuario WHERE usuario_id = @id;",
                new { id = cajeroId.ToString("D") });
            Assert.Equal("BAJA", filaUsuario.Estado);
            Assert.Equal("2026-11-26", filaUsuario.FechaBaja);

            // Conserva historial en aud_usuario_rol pero sin vigencia en 2026-11-26.
            Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM aud_usuario_rol WHERE usuario_id = @id;",
                new { id = cajeroId.ToString("D") }));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>(
                """
                SELECT COUNT(*) FROM aud_usuario_rol
                WHERE usuario_id = @id
                  AND '2026-11-26' BETWEEN desde AND COALESCE(hasta, '9999-12-31');
                """,
                new { id = cajeroId.ToString("D") }));

            // Cierra la sesión abierta de aud_sesion_usuario (ASVS 5.0 V7.4.2).
            Assert.NotNull(await cn.ExecuteScalarAsync<string?>(
                "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @sid;",
                new { sid = sesionCajeroId.ToString("D") }));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }

        // Usuario en BAJA no vuelve a ingresar (Regla CA).
        var servicioLogin = CrearServicioLogin(contextoSesion, reloj);
        var intentoIngreso = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "cajero.baja", claveUsuario, "127.0.0.1", "escritorio"),
            ct);
        Assert.True(intentoIngreso.EsFallo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    public async Task DarDeBaja_UsuarioBloqueado_MarcaBajaYCierraRoles()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!Prueba#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.bloq", hash, "0102030905", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, bloqueadoId, _) = SembrarUsuarioConSesion("cajero.bloq", hash, "0102030906", "BLOQUEADO", RolCajeroId, null, abrirSesion: false);
        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);

        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);
        var resultado = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), bloqueadoId, AccionAccesoUsuario.DarDeBaja),
            ct);

        Assert.True(resultado.EsExito);
        Assert.Equal("BAJA", resultado.Valor.Estado);
        Assert.Equal(FechaOperativaSemilla, resultado.Valor.FechaBaja);
        Assert.Equal(1, resultado.Valor.RolesCerrados);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-2")]
    public async Task DarDeBaja_UnicoAdministradorActivo_RechazaYConSegundoAdminPermite()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!Admin#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 15, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, admin1Id, sesionAdmin1Id) = SembrarUsuarioConSesion("admin.unico", hash, "0102030907", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        EstablecerSesionActor(contextoSesion, admin1Id, sesionAdmin1Id);

        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);
        var rechazo = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), admin1Id, AccionAccesoUsuario.DarDeBaja),
            ct);

        Assert.True(rechazo.EsFallo);
        Assert.Equal("E-SEG-ULTIMO-ADMINISTRADOR", rechazo.Error.Codigo);

        // Con un segundo administrador activo, la baja del primero sí procede.
        var (_, admin2Id, sesionAdmin2Id) = SembrarUsuarioConSesion("admin.segundo", hash, "0102030908", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        EstablecerSesionActor(contextoSesion, admin2Id, sesionAdmin2Id);

        var bajaPermitida = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), admin1Id, AccionAccesoUsuario.DarDeBaja),
            ct);
        Assert.True(bajaPermitida.EsExito);
        Assert.Equal("BAJA", bajaPermitida.Valor.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-3")]
    public async Task GestionarAcceso_ReintentoIdempotenteYConflictoDeParametros_PreservaIdempotencia()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!Idemp#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 17, 0, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.idemp", hash, "0102030909", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, cajero1Id, _) = SembrarUsuarioConSesion("cajero.idemp1", hash, "0102030910", "BLOQUEADO", RolCajeroId, null, abrirSesion: false);
        var (_, cajero2Id, _) = SembrarUsuarioConSesion("cajero.idemp2", hash, "0102030911", "BLOQUEADO", RolCajeroId, null, abrirSesion: false);
        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);

        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);
        var comandoId = Guid.CreateVersion7();

        var primera = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(comandoId, cajero1Id, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(primera.EsExito);
        Assert.Equal(0, primera.Valor.SesionesCerradas);

        long eventosDespuesPrimera;
        using (var cn = AbrirConexionDirecta())
        {
            eventosDespuesPrimera = await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");
        }

        var reintento = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(comandoId, cajero1Id, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(primera.Valor, reintento.Valor);

        using (var cn = AbrirConexionDirecta())
        {
            Assert.Equal(eventosDespuesPrimera, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;"));
        }

        var conflictoObjetivo = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(comandoId, cajero2Id, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(conflictoObjetivo.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoObjetivo.Error.Codigo);

        var conflictoAccion = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(comandoId, cajero1Id, AccionAccesoUsuario.DarDeBaja),
            ct);
        Assert.True(conflictoAccion.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoAccion.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    public async Task GestionarAcceso_SinPermisoRolNoAdminOSesionSistema_RechazaFailClosed()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!Authz#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 17, 15, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, objetivoId, _) = SembrarUsuarioConSesion("objetivo.authz", hash, "0102030912", "BLOQUEADO", RolCajeroId, null, abrirSesion: false);
        var rolSoloAdministrarUsuariosId = Guid.CreateVersion7().ToString("D");
        using (var cnRol = AbrirConexionDirecta())
        {
            cnRol.Execute(
                "INSERT INTO aud_rol (rol_id, nombre) VALUES (@rolId, 'SOPORTE_USUARIOS_SIN_BAJA');",
                new { rolId = rolSoloAdministrarUsuariosId });
        }
        var (_, adminSinPermisoId, sesionAdminSinPermiso) = SembrarUsuarioConSesion("admin.sinpermiso", hash, "0102030913", "ACTIVO", rolSoloAdministrarUsuariosId, ["d13.administrar_usuarios"]);
        var (_, cajeroConPermisoId, sesionCajero) = SembrarUsuarioConSesion("cajero.authz", hash, "0102030914", "ACTIVO", RolCajeroId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, auditorId, sesionAuditor) = SembrarUsuarioConSesion("auditor.authz", hash, "0102030915", "ACTIVO", RolAuditorId, null);

        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);

        var rechazoUsuarioVacio = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), Guid.Empty, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(rechazoUsuarioVacio.EsFallo);
        Assert.Equal("E-SEG-USUARIO-OBLIGATORIO", rechazoUsuarioVacio.Error.Codigo);

        EstablecerSesionActor(contextoSesion, Usuario.UsuarioSistemaId, SesionUsuario.SesionTecnicaSistemaId, esSistema: true);
        var rechazoSistema = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), objetivoId, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(rechazoSistema.EsFallo);
        Assert.Equal("E-SEG-SESION", rechazoSistema.Error.Codigo);

        EstablecerSesionActor(contextoSesion, adminSinPermisoId, sesionAdminSinPermiso);
        var rechazoSinPermiso = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), objetivoId, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(rechazoSinPermiso.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoSinPermiso.Error.Codigo);

        EstablecerSesionActor(contextoSesion, cajeroConPermisoId, sesionCajero);
        var rechazoCajero = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), objetivoId, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(rechazoCajero.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoCajero.Error.Codigo);

        EstablecerSesionActor(contextoSesion, auditorId, sesionAuditor);
        var rechazoAuditor = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), objetivoId, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(rechazoAuditor.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoAuditor.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    public async Task GestionarAcceso_ActorConRolVigentePeroBloqueadoOBaja_RechazaConPermisoDenegado()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!ActorInactivo#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 20, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, objetivoId, _) = SembrarUsuarioConSesion("objetivo.actorinact", hash, "0102030925", "BLOQUEADO", RolCajeroId, null, abrirSesion: false);
        var (_, actorBloqueadoId, sesionBloqId) = SembrarUsuarioConSesion("admin.bloqueado", hash, "0102030926", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, actorBajaId, sesionBajaId) = SembrarUsuarioConSesion("admin.baja", hash, "0102030927", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);

        using (var cn = AbrirConexionDirecta())
        {
            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(
                "UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE usuario_id = @id;",
                new { id = actorBloqueadoId.ToString("D") },
                tx);
            cn.Execute(
                "UPDATE aud_usuario SET estado = 'BAJA', fecha_baja = '2026-11-26' WHERE usuario_id = @id;",
                new { id = actorBajaId.ToString("D") },
                tx);
            tx.Commit();
        }

        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);

        EstablecerSesionActor(contextoSesion, actorBloqueadoId, sesionBloqId);
        var rechazoBloqueado = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), objetivoId, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(rechazoBloqueado.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoBloqueado.Error.Codigo);

        EstablecerSesionActor(contextoSesion, actorBajaId, sesionBajaId);
        var rechazoBaja = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), objetivoId, AccionAccesoUsuario.Desbloquear),
            ct);
        Assert.True(rechazoBaja.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoBaja.Error.Codigo);

        var (uow, fabrica) = CrearUnidadDeTrabajoConFabrica(contextoSesion, reloj);
        var repo = new UsuarioRepositorio(new ConsultaSql(fabrica));
        await using var txVerif = await uow.Iniciar(ct);
        var authBloqueado = await repo.ObtenerAutorizacionActorEnFecha(txVerif, actorBloqueadoId, FechaOperativaSemilla, ct);
        var authBaja = await repo.ObtenerAutorizacionActorEnFecha(txVerif, actorBajaId, FechaOperativaSemilla, ct);
        await txVerif.Deshacer(ct);

        Assert.False(authBloqueado.UsuarioActivo);
        Assert.Empty(authBloqueado.Roles);
        Assert.Empty(authBloqueado.Permisos);

        Assert.False(authBaja.UsuarioActivo);
        Assert.Empty(authBaja.Roles);
        Assert.Empty(authBaja.Permisos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public async Task DarDeBaja_RolesIncompatiblesSecuencialesYFuturo_PreservaDesdeYBloqueaConsultasVigentes()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!RolesFuturos#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 30, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.rolesfut", hash, "0102030921", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, usuarioId, _) = SembrarUsuarioConSesion("usuario.rolesfut", hash, "0102030922", "ACTIVO", null, null, abrirSesion: false);

        using (var cn = AbrirConexionDirecta())
        {
            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(
                """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES
                    (@uid, @rolPrevio, '2026-01-01', '2026-11-25', @sistema),
                    (@uid, @rolMismoDia, '2026-11-26', NULL, @sistema),
                    (@uid, @rolFuturo, '2026-12-01', NULL, @sistema);
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES
                    (@rolMismoDia, 'con.consultar_asiento', 0),
                    (@rolFuturo, 'per.consultar_socios', 0);
                """,
                new
                {
                    uid = usuarioId.ToString("D"),
                    rolPrevio = RolCajeroId,
                    rolMismoDia = RolContadorId,
                    rolFuturo = IdRolActas,
                    sistema = Usuario.UsuarioSistemaId.ToString("D"),
                },
                tx);
            tx.Commit();
        }

        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);
        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);

        var resultado = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), usuarioId, AccionAccesoUsuario.DarDeBaja, FechaOperativaSemilla),
            ct);

        Assert.True(resultado.EsExito);
        Assert.Equal("BAJA", resultado.Valor.Estado);
        Assert.Equal(2, resultado.Valor.RolesCerrados);

        using (var cnVerif = AbrirConexionDirecta())
        {
            Assert.Equal(3L, await cnVerif.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM aud_usuario_rol WHERE usuario_id = @id;",
                new { id = usuarioId.ToString("D") }));

            var filas = (await cnVerif.QueryAsync<(string RolId, string Desde, string? Hasta)>(
                """
                SELECT rol_id AS RolId, desde AS Desde, hasta AS Hasta
                FROM aud_usuario_rol
                WHERE usuario_id = @id;
                """,
                new { id = usuarioId.ToString("D") })).ToDictionary(f => f.RolId, StringComparer.Ordinal);
            Assert.Equal(("2026-01-01", "2026-11-25"), (filas[RolCajeroId].Desde, filas[RolCajeroId].Hasta));
            Assert.Equal(("2026-11-26", "2026-11-26"), (filas[RolContadorId].Desde, filas[RolContadorId].Hasta));
            Assert.Equal(("2026-12-01", "2026-12-01"), (filas[IdRolActas].Desde, filas[IdRolActas].Hasta));
            Assert.Equal(0L, await cnVerif.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }

        var (uow, fabrica) = CrearUnidadDeTrabajoConFabrica(contextoSesion, reloj);
        var repo = new UsuarioRepositorio(new ConsultaSql(fabrica));
        var fechaFutura = new DateOnly(2026, 12, 1);
        await using var txVerif = await uow.Iniciar(ct);
        var tieneContadorEnBaja = await repo.TieneRolVigenteEnFecha(txVerif, usuarioId, "CONTADOR", FechaOperativaSemilla, ct);
        var tieneSecretarioEnFutura = await repo.TieneRolVigenteEnFecha(txVerif, usuarioId, "SECRETARIO", fechaFutura, ct);
        var authEnBaja = await repo.ObtenerAutorizacionActorEnFecha(txVerif, usuarioId, FechaOperativaSemilla, ct);
        var authEnFutura = await repo.ObtenerAutorizacionActorEnFecha(txVerif, usuarioId, fechaFutura, ct);
        await txVerif.Deshacer(ct);

        Assert.False(tieneContadorEnBaja);
        Assert.False(tieneSecretarioEnFutura);
        Assert.False(authEnBaja.UsuarioActivo);
        Assert.Empty(authEnBaja.Roles);
        Assert.Empty(authEnBaja.Permisos);
        Assert.False(authEnFutura.UsuarioActivo);
        Assert.Empty(authEnFutura.Roles);
        Assert.Empty(authEnFutura.Permisos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public async Task DarDeBaja_UsuarioConSuplenciaVigente_RevocaSuplenciaYRespetaDisparadoresSqlite()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!Suplencia#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 45, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.supl", hash, "0102030923", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, repSuplenteId, sesionRepId) = SembrarUsuarioConSesion(
            "rep.suplente",
            hash,
            "0102030924",
            "ACTIVO",
            Rol.RepresentanteLegalId.ToString("D"),
            null,
            abrirSesion: true);

        var suplenciaId = Guid.CreateVersion7();
        SesionDePrueba = sesionRepId;
        using (var cn = AbrirConexion())
        {
            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(
                """
                INSERT INTO aud_suplencia_rol (
                    suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                    resolucion_organo_control_id, desde, hasta, motivo, estado, registrado_por
                ) VALUES (
                    @suplenciaId, @repId, @rolTitular, @rolSuplido,
                    NULL, '2026-11-20', '2026-12-10', 'Suplencia temporal vigente por ausencia del titular', 'VIGENTE', @repId
                );
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@repId, @rolSuplido, '2026-11-20', '2026-12-10', @repId);
                """,
                new
                {
                    suplenciaId = suplenciaId.ToString("D"),
                    repId = repSuplenteId.ToString("D"),
                    rolTitular = Rol.RepresentanteLegalId.ToString("D"),
                    rolSuplido = Rol.OficialCumplimientoId.ToString("D"),
                },
                tx);
            tx.Commit();
        }

        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);
        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);

        var resultado = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), repSuplenteId, AccionAccesoUsuario.DarDeBaja, FechaOperativaSemilla),
            ct);

        Assert.True(resultado.EsExito);
        Assert.Equal("BAJA", resultado.Valor.Estado);
        Assert.Equal(2, resultado.Valor.RolesCerrados);
        Assert.Equal(1, resultado.Valor.SesionesCerradas);

        using var cnVerif = AbrirConexionDirecta();
        var suplencia = await cnVerif.QuerySingleAsync<(string Estado, string? FechaCierre, string? CerradoPor)>(
            """
            SELECT estado AS Estado, fecha_cierre AS FechaCierre, cerrado_por AS CerradoPor
            FROM aud_suplencia_rol
            WHERE suplencia_rol_id = @suplenciaId;
            """,
            new { suplenciaId = suplenciaId.ToString("D") });
        Assert.Equal("REVOCADA", suplencia.Estado);
        Assert.Equal("2026-11-26", suplencia.FechaCierre);
        Assert.Equal(adminId.ToString("D"), suplencia.CerradoPor);

        Assert.Equal(2L, await cnVerif.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM aud_usuario_rol WHERE usuario_id = @id;",
            new { id = repSuplenteId.ToString("D") }));
        Assert.Equal(0L, await cnVerif.ExecuteScalarAsync<long>(
            """
            SELECT COUNT(*) FROM aud_usuario_rol
            WHERE usuario_id = @id
              AND '2026-11-26' BETWEEN desde AND COALESCE(hasta, '9999-12-31');
            """,
            new { id = repSuplenteId.ToString("D") }));
        Assert.Equal(0L, await cnVerif.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public async Task DarDeBaja_SuplenciaVigenteIniciadaMismoDia_RevocaSuplenciaSinEAud013()
    {
        var ct = TestContext.Current.CancellationToken;
        var hash = new DerivadorClaves().Derivar("Clave!SuplenciaMismoDia#2026");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 50, 0, TimeSpan.Zero));
        var contextoSesion = new ContextoSesionPruebas();

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.suplhoy", hash, "0102030928", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
        var (_, repSuplenteId, sesionRepId) = SembrarUsuarioConSesion(
            "rep.suplentehoy",
            hash,
            "0102030929",
            "ACTIVO",
            Rol.RepresentanteLegalId.ToString("D"),
            null,
            abrirSesion: true);

        var suplenciaId = Guid.CreateVersion7();
        SesionDePrueba = sesionRepId;
        using (var cn = AbrirConexion())
        {
            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(
                """
                INSERT INTO aud_suplencia_rol (
                    suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                    resolucion_organo_control_id, desde, hasta, motivo, estado, registrado_por
                ) VALUES (
                    @suplenciaId, @repId, @rolTitular, @rolSuplido,
                    NULL, '2026-11-26', '2026-12-10', 'Suplencia iniciada el mismo día de la baja', 'VIGENTE', @repId
                );
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@repId, @rolSuplido, '2026-11-26', '2026-12-10', @repId);
                """,
                new
                {
                    suplenciaId = suplenciaId.ToString("D"),
                    repId = repSuplenteId.ToString("D"),
                    rolTitular = Rol.RepresentanteLegalId.ToString("D"),
                    rolSuplido = Rol.OficialCumplimientoId.ToString("D"),
                },
                tx);
            tx.Commit();
        }

        EstablecerSesionActor(contextoSesion, adminId, sesionAdminId);
        var servicioAcceso = CrearServicioAcceso(contextoSesion, reloj);

        var resultado = await servicioAcceso.GestionarAcceso(
            new GestionarAccesoUsuarioComando(Guid.CreateVersion7(), repSuplenteId, AccionAccesoUsuario.DarDeBaja, FechaOperativaSemilla),
            ct);

        Assert.True(resultado.EsExito);
        Assert.Equal("BAJA", resultado.Valor.Estado);
        Assert.Equal(2, resultado.Valor.RolesCerrados);
        Assert.Equal(1, resultado.Valor.SesionesCerradas);

        using (var cnVerif = AbrirConexionDirecta())
        {
            var suplencia = await cnVerif.QuerySingleAsync<(string Estado, string? FechaCierre, string? CerradoPor)>(
                """
                SELECT estado AS Estado, fecha_cierre AS FechaCierre, cerrado_por AS CerradoPor
                FROM aud_suplencia_rol
                WHERE suplencia_rol_id = @suplenciaId;
                """,
                new { suplenciaId = suplenciaId.ToString("D") });
            Assert.Equal("REVOCADA", suplencia.Estado);
            Assert.Equal("2026-11-26", suplencia.FechaCierre);
            Assert.Equal(adminId.ToString("D"), suplencia.CerradoPor);

            var roles = (await cnVerif.QueryAsync<(string RolId, string Desde, string? Hasta)>(
                """
                SELECT rol_id AS RolId, desde AS Desde, hasta AS Hasta
                FROM aud_usuario_rol
                WHERE usuario_id = @id;
                """,
                new { id = repSuplenteId.ToString("D") })).ToDictionary(f => f.RolId, StringComparer.Ordinal);
            Assert.Equal(("2026-01-01", "2026-11-25"), (roles[Rol.RepresentanteLegalId.ToString("D")].Desde, roles[Rol.RepresentanteLegalId.ToString("D")].Hasta));
            Assert.Equal(("2026-11-26", "2026-11-26"), (roles[Rol.OficialCumplimientoId.ToString("D")].Desde, roles[Rol.OficialCumplimientoId.ToString("D")].Hasta));
            Assert.Equal(0L, await cnVerif.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }

        var (uow, fabrica) = CrearUnidadDeTrabajoConFabrica(contextoSesion, reloj);
        var repo = new UsuarioRepositorio(new ConsultaSql(fabrica));
        await using var txVerif = await uow.Iniciar(ct);
        var tieneOficial = await repo.TieneRolVigenteEnFecha(txVerif, repSuplenteId, Rol.NombreOficialCumplimiento, FechaOperativaSemilla, ct);
        await txVerif.Deshacer(ct);
        Assert.False(tieneOficial);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public void DisparadoresSqlite_ProtegenCuentaSistemaCierreUnicoYLoginDeUsuarioEnBaja()
    {
        var hash = new DerivadorClaves().Derivar("Clave!Trigger#2026");
        var (_, bajaId, _) = SembrarUsuarioConSesion("usuario.trigger", hash, "0102030916", "BAJA", null, null, abrirSesion: false);

        SesionDePrueba = SesionUsuario.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var exSistema = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE aud_usuario SET estado = 'BAJA', fecha_baja = '2026-11-26' WHERE usuario_id = @id;",
                new { id = Usuario.UsuarioSistemaId.ToString("D") }));
        Assert.Contains("E-AUD-002", exSistema.Message, StringComparison.Ordinal);

        var sesionId = Guid.CreateVersion7();
        var exLoginBaja = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token)
                VALUES (@sid, @uid, '2026-11-26T18:00:00.000Z', NULL, '127.0.0.1', 'pc', 'EXITO', @huella);
                """,
                new
                {
                    sid = sesionId.ToString("D"),
                    uid = bajaId.ToString("D"),
                    huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                }));
        Assert.Contains("E-AUD-004", exLoginBaja.Message, StringComparison.Ordinal);

        var (_, adminId, sesionAdminId) = SembrarUsuarioConSesion("admin.trigger", hash, "0102030917", "ACTIVO", RolAdminId, null);
        cn.Execute(
            "UPDATE aud_sesion_usuario SET fin = '2026-11-26T18:05:00.000Z' WHERE sesion_usuario_id = @sid;",
            new { sid = sesionAdminId.ToString("D") });

        var exDobleCierre = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE aud_sesion_usuario SET fin = '2026-11-26T18:10:00.000Z' WHERE sesion_usuario_id = @sid;",
                new { sid = sesionAdminId.ToString("D") }));
        Assert.Contains("E-AUD-003", exDobleCierre.Message, StringComparison.Ordinal);
        _ = adminId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    [Trait("Criterio", "SCRUM-142/CA-4")]
    public async Task GestionarAccesoUsuario_PorGrpcSobreKestrelTlsConPinningYTokenSesion_EjecutaFlujoCompletoYRechazaSinToken()
    {
        var ct = TestContext.Current.CancellationToken;
        const string claveAdmin = "Clave!AdminGrpc#2026";
        const string claveCajero = "Clave!CajeroGrpc#2026";
        var derivador = new DerivadorClaves();
        var hashAdmin = derivador.Derivar(claveAdmin);
        var hashCajero = derivador.Derivar(claveCajero);

        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = Path.Combine(CarpetaTemporal, "acceso-grpc.db");
        File.Copy(RutaBase, rutaCifrada, overwrite: true);
        using (var cnPlano = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = rutaCifrada, Pooling = false }.ConnectionString))
        {
            cnPlano.Open();
            EjecutarSqlDirecto(cnPlano, "PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4;");
            EjecutarSqlDirecto(cnPlano, $"PRAGMA rekey = '{claveBase.Replace("'", "''", StringComparison.Ordinal)}';");
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaCifrada, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionUsuario.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        Guid cajeroBloqueadoId;
        Guid cajeroActivoId;
        using (var cn = fabrica.Abrir())
        {
            SembrarEnConexion(cn, "admin.grpc", hashAdmin, "0102030918", "ACTIVO", RolAdminId, [Usuario.PermisoDesbloquearODarDeBaja]);
            cajeroBloqueadoId = SembrarEnConexion(cn, "cajero.grpc.bloq", hashCajero, "0102030919", "ACTIVO", RolCajeroId, ["d1.depositar"]);
            cajeroActivoId = SembrarEnConexion(cn, "cajero.grpc.act", hashCajero, "0102030920", "ACTIVO", RolCajeroId, ["d1.depositar"]);
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var huellaSpkiSrv = CalcularHuellaSpki(certSrv);
        var rutaPfx = Path.Combine(CarpetaTemporal, "acceso-grpc.pfx");
        const string clavePfx = "pfx-acceso-142";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
            $"--Datos:RutaBase={rutaCifrada}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
        ]);
        await aplicacion.StartAsync(ct);

        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>().Features
                .GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();

            using var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, cert, _, errores) =>
                    cert is not null
                    && (errores & ~SslPolicyErrors.RemoteCertificateChainErrors) == SslPolicyErrors.None
                    && ValidarCadenaYPinning(cert, certCa, huellaSpkiSrv),
            };
            using var canal = GrpcChannel.ForAddress(direccion, new GrpcChannelOptions { HttpHandler = handler });
            var invocador = canal.CreateCallInvoker();

            // 1. Llamada sin encabezado sicafin-sesion debe ser rechazada por ValidadorSesion.
            var solicitudSinToken = MensajeContrato(
                "ControlAcceso.GestionarAccesoUsuarioSolicitud",
                ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("usuario_id", cajeroBloqueadoId.ToString("D")),
                ("accion", 1));
            var exSinToken = await Assert.ThrowsAsync<RpcException>(() => InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "GestionarAccesoUsuario",
                solicitudSinToken,
                "ControlAcceso.GestionarAccesoUsuarioRespuesta",
                tokenSesion: null,
                ct));
            Assert.Equal(StatusCode.Unauthenticated, exSinToken.StatusCode);

            // 2. Autenticación real del administrador y del cajero activo sobre TLS + SPKI.
            var loginAdmin = await InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "IniciarSesion",
                MensajeContrato(
                    "ControlAcceso.IniciarSesionSolicitud",
                    ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("nombre_usuario", "admin.grpc"),
                    ("contrasenia", claveAdmin),
                    ("ip", "127.0.0.1"),
                    ("dispositivo", "caja-admin")),
                "ControlAcceso.IniciarSesionRespuesta",
                tokenSesion: null,
                ct);
            Assert.True((bool)LeerCampo(loginAdmin, "exito"));
            var tokenAdmin = (string)LeerCampo(loginAdmin, "token_sesion");

            var loginCajero = await InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "IniciarSesion",
                MensajeContrato(
                    "ControlAcceso.IniciarSesionSolicitud",
                    ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("nombre_usuario", "cajero.grpc.act"),
                    ("contrasenia", claveCajero),
                    ("ip", "127.0.0.1"),
                    ("dispositivo", "caja-1")),
                "ControlAcceso.IniciarSesionRespuesta",
                tokenSesion: null,
                ct);
            Assert.True((bool)LeerCampo(loginCajero, "exito"));
            var tokenCajero = (string)LeerCampo(loginCajero, "token_sesion");

            var loginCajeroBloq = await InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "IniciarSesion",
                MensajeContrato(
                    "ControlAcceso.IniciarSesionSolicitud",
                    ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("nombre_usuario", "cajero.grpc.bloq"),
                    ("contrasenia", claveCajero),
                    ("ip", "127.0.0.1"),
                    ("dispositivo", "caja-2")),
                "ControlAcceso.IniciarSesionRespuesta",
                tokenSesion: null,
                ct);
            Assert.True((bool)LeerCampo(loginCajeroBloq, "exito"));
            var tokenCajeroBloqPrevio = (string)LeerCampo(loginCajeroBloq, "token_sesion");

            // Simula el bloqueo de la cuenta mientras conserva una sesión abierta previa.
            using (var cnBloq = fabrica.Abrir())
            {
                using var txBloq = cnBloq.BeginTransaction(deferred: false);
                cnBloq.Execute(
                    "UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE usuario_id = @id;",
                    new { id = cajeroBloqueadoId.ToString("D") },
                    txBloq);
                txBloq.Commit();
            }

            // 3. Desbloqueo real vía gRPC/TLS: revoca la sesión abierta previa y exige nueva autenticación.
            var respDesbloqueo = await InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "GestionarAccesoUsuario",
                MensajeContrato(
                    "ControlAcceso.GestionarAccesoUsuarioSolicitud",
                    ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("usuario_id", cajeroBloqueadoId.ToString("D")),
                    ("accion", 1)),
                "ControlAcceso.GestionarAccesoUsuarioRespuesta",
                tokenAdmin,
                ct);
            var respUsuarioInvalido = await InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "GestionarAccesoUsuario",
                MensajeContrato(
                    "ControlAcceso.GestionarAccesoUsuarioSolicitud",
                    ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("usuario_id", ""),
                    ("accion", 1)),
                "ControlAcceso.GestionarAccesoUsuarioRespuesta",
                tokenAdmin,
                ct);
            Assert.False((bool)LeerCampo(respUsuarioInvalido, "exito"));
            var errorUsuarioInvalido = (IMessage)LeerCampo(respUsuarioInvalido, "error");
            Assert.Equal("E-SEG-USUARIO-OBLIGATORIO", (string)LeerCampo(errorUsuarioInvalido, "codigo"));

            Assert.True((bool)LeerCampo(respDesbloqueo, "exito"));
            Assert.Equal("ACTIVO", (string)LeerCampo(respDesbloqueo, "estado"));
            // Decisión PO (Issue #60 diferido a V2): requiere_cambio_clave es false en V1.
            Assert.False((bool)LeerCampo(respDesbloqueo, "requiere_cambio_clave"));
            Assert.Equal(0, (int)LeerCampo(respDesbloqueo, "intentos_fallidos_actuales"));
            Assert.Equal(1, (int)LeerCampo(respDesbloqueo, "sesiones_cerradas"));

            // El token previo del usuario desbloqueado queda rechazado por ValidadorSesion y debe autenticarse de nuevo.
            var exTokenDesbloqRevocado = await Assert.ThrowsAsync<RpcException>(() => InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "ObtenerConfiguracionInstitucional",
                MensajeContrato("ControlAcceso.ObtenerConfiguracionInstitucionalSolicitud"),
                "ControlAcceso.ObtenerConfiguracionInstitucionalRespuesta",
                tokenCajeroBloqPrevio,
                ct));
            Assert.Equal(StatusCode.Unauthenticated, exTokenDesbloqRevocado.StatusCode);

            var reingresoBloq = await InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "IniciarSesion",
                MensajeContrato(
                    "ControlAcceso.IniciarSesionSolicitud",
                    ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("nombre_usuario", "cajero.grpc.bloq"),
                    ("contrasenia", claveCajero),
                    ("ip", "127.0.0.1"),
                    ("dispositivo", "caja-2-nuevo")),
                "ControlAcceso.IniciarSesionRespuesta",
                tokenSesion: null,
                ct);
            Assert.True((bool)LeerCampo(reingresoBloq, "exito"));
            Assert.NotEqual(tokenCajeroBloqPrevio, (string)LeerCampo(reingresoBloq, "token_sesion"));

            // 4. Baja definitiva vía gRPC/TLS revoca la sesión abierta del cajero de forma inmediata.
            var respBaja = await InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "GestionarAccesoUsuario",
                MensajeContrato(
                    "ControlAcceso.GestionarAccesoUsuarioSolicitud",
                    ("comando_id", MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("usuario_id", cajeroActivoId.ToString("D")),
                    ("accion", 2),
                    ("fecha_baja", "2026-11-26")),
                "ControlAcceso.GestionarAccesoUsuarioRespuesta",
                tokenAdmin,
                ct);
            Assert.True((bool)LeerCampo(respBaja, "exito"));
            Assert.Equal("BAJA", (string)LeerCampo(respBaja, "estado"));
            Assert.Equal("2026-11-26", (string)LeerCampo(respBaja, "fecha_baja"));
            Assert.Equal(1, (int)LeerCampo(respBaja, "roles_cerrados"));
            Assert.Equal(1, (int)LeerCampo(respBaja, "sesiones_cerradas"));

            // 5. El token previo del cajero dado de baja queda rechazado de inmediato en ValidadorSesion (ASVS 5.0 V7.4.2).
            var exTokenRevocado = await Assert.ThrowsAsync<RpcException>(() => InvocarUnaryAsync(
                invocador,
                "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion",
                "ObtenerConfiguracionInstitucional",
                MensajeContrato("ControlAcceso.ObtenerConfiguracionInstitucionalSolicitud"),
                "ControlAcceso.ObtenerConfiguracionInstitucionalRespuesta",
                tokenCajero,
                ct));
            Assert.Equal(StatusCode.Unauthenticated, exTokenRevocado.StatusCode);

            using var cnVerif = fabrica.Abrir();
            Assert.Equal(0L, await cnVerif.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    private ServicioIniciarSesion CrearServicioLogin(ISesion contextoSesion, TimeProvider reloj)
    {
        var (uow, fabrica) = CrearUnidadDeTrabajoConFabrica(contextoSesion, reloj);
        return new ServicioIniciarSesion(
            uow,
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            new DerivadorClaves(),
            contextoSesion,
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioDesbloquearODarDeBajaAUnUsuario CrearServicioAcceso(ISesion contextoSesion, TimeProvider reloj)
    {
        var (uow, fabrica) = CrearUnidadDeTrabajoConFabrica(contextoSesion, reloj);
        return new ServicioDesbloquearODarDeBajaAUnUsuario(
            uow,
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            contextoSesion,
            new TraductorErrores(),
            reloj);
    }

    private (UnidadDeTrabajo Unidad, FabricaConexiones Fabrica) CrearUnidadDeTrabajoConFabrica(ISesion contextoSesion, TimeProvider reloj)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => contextoSesion.SesionId ?? SesionUsuario.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return (new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj), fabrica);
    }

    private SqliteConnection AbrirConexionDirecta()
    {
        SesionDePrueba = SesionUsuario.SesionTecnicaSistemaId;
        return AbrirConexion();
    }

    private (Guid PersonaId, Guid UsuarioId, Guid SesionId) SembrarUsuarioConSesion(
        string nombreUsuario,
        string hashClave,
        string identificacion,
        string estado,
        string? rolId,
        IReadOnlyList<string>? permisos,
        bool abrirSesion = true)
    {
        SesionDePrueba = SesionUsuario.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.Empty;

        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Usuario', 'Prueba',
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, @estado, '2026-01-01'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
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
                VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
                """,
                new
                {
                    usuarioId = usuarioId.ToString("D"),
                    rolId,
                    sistema = Usuario.UsuarioSistemaId.ToString("D"),
                },
                tx);

            if (permisos is not null)
            {
                foreach (var permiso in permisos)
                {
                    cn.Execute(
                        "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                        new { rolId, permiso },
                        tx);
                }
            }
        }

        if (abrirSesion && string.Equals(estado, "ACTIVO", StringComparison.Ordinal))
        {
            sesionId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token)
                VALUES (@sesionId, @usuarioId, '2026-11-26T12:00:00.000Z', NULL, '127.0.0.1', 'pc-prueba', 'EXITO', @huella);
                """,
                new
                {
                    sesionId = sesionId.ToString("D"),
                    usuarioId = usuarioId.ToString("D"),
                    huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                },
                tx);
        }

        tx.Commit();
        return (personaId, usuarioId, sesionId);
    }

    private static Guid SembrarEnConexion(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string identificacion,
        string estado,
        string rolId,
        IReadOnlyList<string> permisos)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Usuario', 'Grpc',
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, @estado, '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                estado,
                rolId,
                sistema = Usuario.UsuarioSistemaId.ToString("D"),
            },
            tx);

        foreach (var permiso in permisos)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId, permiso },
                tx);
        }

        tx.Commit();
        return usuarioId;
    }

    private static void EstablecerSesionActor(
        ContextoSesionPruebas contexto,
        Guid usuarioId,
        Guid sesionId,
        bool esSistema = false)
    {
        contexto.Establecer(sesionId, usuarioId, esSistema);
    }

    private static IMessage MensajeContrato(string tipoRelativo, params (string Campo, object Valor)[] campos)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var tipo = contratos.GetType($"SICAFIN.Contratos.{tipoRelativo}", throwOnError: true)!;
        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in campos)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static object LeerCampo(IMessage mensaje, string campo) =>
        mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static async Task<IMessage> InvocarUnaryAsync(
        CallInvoker invocador,
        string nombreServicio,
        string metodoNombre,
        IMessage solicitud,
        string tipoRespuestaRelativo,
        string? tokenSesion,
        CancellationToken ct)
    {
        var plantillaRespuesta = MensajeContrato(tipoRespuestaRelativo);
        var marshallerReq = Marshallers.Create<IMessage>(m => m.ToByteArray(), _ => throw new NotSupportedException());
        var marshallerResp = Marshallers.Create<IMessage>(_ => throw new NotSupportedException(), bytes => plantillaRespuesta.Descriptor.Parser.ParseFrom(bytes));
        var descriptorMetodo = new Method<IMessage, IMessage>(
            MethodType.Unary,
            nombreServicio,
            metodoNombre,
            marshallerReq,
            marshallerResp);

        var headers = new Metadata();
        if (!string.IsNullOrWhiteSpace(tokenSesion))
        {
            headers.Add("sicafin-sesion", tokenSesion);
        }

        var call = invocador.AsyncUnaryCall(
            descriptorMetodo,
            host: null,
            new CallOptions(headers: headers, deadline: DateTime.UtcNow.AddSeconds(15), cancellationToken: ct),
            solicitud);

        return await call.ResponseAsync.ConfigureAwait(false);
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
        var req = new CertificateRequest("CN=SICAFIN CA Acceso", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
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

    private static string CalcularHuellaSpki(X509Certificate2 cert) =>
        Convert.ToHexStringLower(SHA256.HashData(cert.PublicKey.ExportSubjectPublicKeyInfo()));

    private static bool ValidarCadenaYPinning(X509Certificate2 cert, X509Certificate2 ca, string huellaEsperada)
    {
        using var cadena = new X509Chain();
        cadena.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        cadena.ChainPolicy.CustomTrustStore.Add(ca);
        cadena.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return cadena.Build(cert) && string.Equals(CalcularHuellaSpki(cert), huellaEsperada, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ContextoSesionPruebas : ISesion
    {
        public bool Autenticada { get; private set; }
        public bool EsSistema { get; private set; }
        public Guid? SesionId { get; private set; }
        public Guid? UsuarioId { get; private set; }
        public string? NombreUsuario { get; private set; }
        public IReadOnlyList<string> Roles => [];

        public void Establecer(Guid sesionId, Guid usuarioId, bool esSistema)
        {
            Autenticada = true;
            EsSistema = esSistema;
            SesionId = sesionId;
            UsuarioId = usuarioId;
            NombreUsuario = esSistema ? "sistema" : "admin";
        }

        public IDisposable AmbitoSistema()
        {
            var prevSesion = SesionId;
            var prevUsuario = UsuarioId;
            var prevNombre = NombreUsuario;
            var prevEsSistema = EsSistema;
            var prevAutenticada = Autenticada;
            SesionId = SesionUsuario.SesionTecnicaSistemaId;
            UsuarioId = Usuario.UsuarioSistemaId;
            NombreUsuario = "sistema";
            EsSistema = true;
            Autenticada = true;
            return new Restaurador(() =>
            {
                SesionId = prevSesion;
                UsuarioId = prevUsuario;
                NombreUsuario = prevNombre;
                EsSistema = prevEsSistema;
                Autenticada = prevAutenticada;
            });
        }

        private sealed class Restaurador(Action restaurar) : IDisposable
        {
            public void Dispose() => restaurar();
        }
    }
}
