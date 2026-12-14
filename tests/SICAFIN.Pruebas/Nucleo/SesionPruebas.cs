using System.Globalization;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class SesionPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;

    private (Guid UsuarioId, Guid SesionId, string Token) SembrarUsuarioYSesion(
        string estadoUsuario = "ACTIVO",
        string? finUtc = null,
        string? fechaBaja = null,
        string? inicioUtc = null)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var token = SesionActual.GenerarTokenOpaco();
        var huella = SesionActual.CalcularHuellaToken(token);
        var cedula = "0102" + Random.Shared.Next(100000, 999999).ToString(CultureInfo.InvariantCulture);
        var inicio = inicioUtc ?? DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

        SesionDePrueba = SesionSistema;
        using var conexion = AbrirConexion();
        using var tx = conexion.BeginTransaction(deferred: false);

        conexion.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Ana', 'Perez',
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-11-25T10:00:00.000Z'
            );
            """,
            new { personaId, cedula },
            tx);

        conexion.Execute(
            """
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta, fecha_baja
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, @estado, '2026-01-01', @fechaBaja
            );
            """,
            new { usuarioId, personaId, nombre = "u_" + usuarioId.ToString("N"), estado = estadoUsuario, fechaBaja },
            tx);

        conexion.Execute(
            """
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, @inicio, @finUtc, '192.168.1.20', 'Caja-1', 'EXITO', @huella
            );
            """,
            new { sesionId, usuarioId, inicio, finUtc, huella },
            tx);

        tx.Commit();
        return (usuarioId, sesionId, token);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task TokenOpaco_Valido_ResuelveSesionYUsuarioYNoSeGuardaEnClaro()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var (usuarioId, sesionId, token) = SembrarUsuarioYSesion();
        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()), NullLogger<ValidadorSesion>.Instance);
        validador.RegistrarActividad(sesionId);

        var resultado = await validador.ValidarToken(token, ct);

        Assert.Equal(43, token.Length);
        Assert.DoesNotContain('=', token);
        Assert.DoesNotContain('+', token);
        Assert.DoesNotContain('/', token);
        Assert.True(resultado.EsValida);
        Assert.Equal(sesionId, resultado.Sesion!.SesionId);
        Assert.Equal(usuarioId, resultado.Sesion.UsuarioId);

        using var conexion = AbrirConexion();
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_sesion_usuario WHERE huella_token = @token;", new { token }));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_bitacora_auditoria WHERE instr(coalesce(valor_nuevo, ''), @token) > 0;", new { token }));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ReutilizarSesionUsuarioIdDeBitacoraComoToken_FallaConESegSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var (_, sesionId, _) = SembrarUsuarioYSesion();
        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()), NullLogger<ValidadorSesion>.Instance);

        // El operador malicioso lee sesion_usuario_id de aud_bitacora_auditoria e intenta usarlo como sicafin-sesion
        var sesionBitacora = await AbrirConexion().ExecuteScalarAsync<string>(
            "SELECT sesion_usuario_id FROM aud_bitacora_auditoria WHERE registro_id = @id LIMIT 1;",
            new { id = sesionId.ToString("D") });

        var resultado = await validador.ValidarToken(sesionBitacora, ct);

        Assert.False(resultado.EsValida);
        Assert.Equal("E-SEG-SESION", resultado.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task SesionTecnicaDeSistema_RechazadaPorRedConESegSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()), NullLogger<ValidadorSesion>.Instance);

        var porSesion = await validador.ValidarToken(SesionActual.SesionTecnicaSistemaId.ToString("D"), ct);
        var porUsuario = await validador.ValidarToken(SesionActual.UsuarioSistemaId.ToString("D"), ct);

        Assert.False(porSesion.EsValida);
        Assert.Equal("E-SEG-SESION", porSesion.CodigoError);
        Assert.False(porUsuario.EsValida);
        Assert.Equal("E-SEG-SESION", porUsuario.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task SesionCerradaOUsuarioNoActivo_FallaConESegSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()), NullLogger<ValidadorSesion>.Instance);

        var finUtc = DateTimeOffset.UtcNow.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var (_, _, tokenCerrada) = SembrarUsuarioYSesion(finUtc: finUtc);
        var (usuarioBloqueadoId, _, tokenBloqueado) = SembrarUsuarioYSesion();
        using (var conexion = AbrirConexion())
        {
            await conexion.ExecuteAsync(
                "UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE usuario_id = @id;",
                new { id = usuarioBloqueadoId.ToString("D") });
        }

        Assert.Equal("E-SEG-SESION", (await validador.ValidarToken(tokenCerrada, ct)).CodigoError);
        Assert.Equal("E-SEG-SESION", (await validador.ValidarToken(tokenBloqueado, ct)).CodigoError);
        Assert.Equal("E-SEG-SESION", (await validador.ValidarToken(null, ct)).CodigoError);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ValidarToken_CuandoSuperaMinutosInactividad_ExpiraYGrabaFinEnBase()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var inicio = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var reloj = new FakeTimeProvider(inicio);
        var (_, sesionId, token) = SembrarUsuarioYSesion(inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        var validador = new ValidadorSesion(
            fabrica,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 30 }),
            NullLogger<ValidadorSesion>.Instance,
            reloj);
        validador.RegistrarActividad(sesionId);

        var inicial = await validador.ValidarToken(token, ct);
        Assert.True(inicial.EsValida);

        reloj.Advance(TimeSpan.FromMinutes(30).Add(TimeSpan.FromSeconds(1)));

        var expirada = await validador.ValidarToken(token, ct);
        Assert.False(expirada.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", expirada.CodigoError);
        Assert.Contains("inactividad", expirada.MensajeError, StringComparison.Ordinal);

        using var conexion = AbrirConexion();
        var fin = await conexion.ExecuteScalarAsync<string?>(
            "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
            new { id = sesionId.ToString("D") });
        Assert.False(string.IsNullOrWhiteSpace(fin));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ValidarToken_ConActividadAntesDelLimite_RenuevaVentanaDeslizante()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var inicio = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var reloj = new FakeTimeProvider(inicio);
        var (_, sesionId, token) = SembrarUsuarioYSesion(inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        var validador = new ValidadorSesion(
            fabrica,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 30 }),
            NullLogger<ValidadorSesion>.Instance,
            reloj);
        validador.RegistrarActividad(sesionId);

        Assert.True((await validador.ValidarToken(token, ct)).EsValida);

        reloj.Advance(TimeSpan.FromMinutes(20));
        Assert.True((await validador.ValidarToken(token, ct)).EsValida);

        // Ya pasaron 40 minutos desde inicio, pero solo 20 desde la última actividad.
        reloj.Advance(TimeSpan.FromMinutes(20));
        Assert.True((await validador.ValidarToken(token, ct)).EsValida);

        reloj.Advance(TimeSpan.FromMinutes(31));
        var expirada = await validador.ValidarToken(token, ct);
        Assert.False(expirada.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", expirada.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task RegistrarActividad_TrasAvanzarInactividad_PodaSesionesAbandonadasYMantieneActivas()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var inicio = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var reloj = new FakeTimeProvider(inicio);

        var (_, abandonada1, tokenAbandonado1) = SembrarUsuarioYSesion(inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        var (_, abandonada2, _) = SembrarUsuarioYSesion(inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        var (_, reciente, tokenReciente) = SembrarUsuarioYSesion(inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        var (_, nueva, tokenNuevo) = SembrarUsuarioYSesion(inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));

        var validador = new ValidadorSesion(
            fabrica,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 30 }),
            NullLogger<ValidadorSesion>.Instance,
            reloj);

        validador.RegistrarActividad(abandonada1);
        validador.RegistrarActividad(abandonada2);
        Assert.Equal(2, validador.CantidadSesionesRastreadas);

        reloj.Advance(TimeSpan.FromMinutes(20));
        validador.RegistrarActividad(reciente);
        Assert.Equal(3, validador.CantidadSesionesRastreadas);

        // A los 35 min ambas sesiones abandonadas llevan >30 min sin uso y se podan al registrar actividad.
        reloj.Advance(TimeSpan.FromMinutes(15));
        validador.RegistrarActividad(nueva);
        Assert.Equal(2, validador.CantidadSesionesRastreadas);

        Assert.True((await validador.ValidarToken(tokenReciente, ct)).EsValida);
        Assert.True((await validador.ValidarToken(tokenNuevo, ct)).EsValida);

        var vencida = await validador.ValidarToken(tokenAbandonado1, ct);
        Assert.False(vencida.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", vencida.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ValidarToken_TrasReinicioDeValidador_TrataSesionSinActividadEnMemoriaComoVencida()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var inicio = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var reloj = new FakeTimeProvider(inicio);
        var (_, sesionId, token) = SembrarUsuarioYSesion(inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));

        var opciones = Options.Create(new OpcionesSeguridad { MinutosInactividad = 30 });
        var primerValidador = new ValidadorSesion(fabrica, opciones, NullLogger<ValidadorSesion>.Instance, reloj);
        primerValidador.RegistrarActividad(sesionId);
        Assert.True((await primerValidador.ValidarToken(token, ct)).EsValida);

        // Reinicio del servicio: la nueva instancia sin actividad en memoria vence la sesión y graba fin.
        reloj.Advance(TimeSpan.FromMinutes(5));
        var validadorReiniciado = new ValidadorSesion(fabrica, opciones, NullLogger<ValidadorSesion>.Instance, reloj);

        var expirada = await validadorReiniciado.ValidarToken(token, ct);
        Assert.False(expirada.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", expirada.CodigoError);

        using var conexion = AbrirConexion();
        var fin = await conexion.ExecuteScalarAsync<string?>(
            "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
            new { id = sesionId.ToString("D") });
        Assert.False(string.IsNullOrWhiteSpace(fin));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ValidarToken_CargaRolesRealesDesdeAudUsuarioRolYAudRol()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var (usuarioId, sesionId, token) = SembrarUsuarioYSesion();

        using (var conexion = AbrirConexion())
        {
            await conexion.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                    VALUES
                        (@usuarioId, '3a261ac5-b646-55ae-b064-d7fed20997c5', '2026-01-01', NULL, @asignadoPor),
                        (@usuarioId, '9ebd01bb-dc09-51e1-a43c-21ce36f442ea', '2026-01-01', NULL, @asignadoPor);
                    """,
                    new
                    {
                        usuarioId = usuarioId.ToString("D"),
                        asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                    },
                    cancellationToken: ct));
        }

        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()), NullLogger<ValidadorSesion>.Instance);
        validador.RegistrarActividad(sesionId);
        var resultado = await validador.ValidarToken(token, ct);

        Assert.True(resultado.EsValida);
        Assert.Contains("CAJERO", resultado.Sesion!.Roles);
        Assert.Contains("SECRETARIO", resultado.Sesion.Roles);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ValidarToken_UsuarioActivoConFechaBajaNoNula_FallaConESegSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var (usuarioId, sesionId, tokenConBaja) = SembrarUsuarioYSesion(estadoUsuario: "ACTIVO");
        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()), NullLogger<ValidadorSesion>.Instance);
        validador.RegistrarActividad(sesionId);

        Assert.True((await validador.ValidarToken(tokenConBaja, ct)).EsValida);

        using (var conexion = AbrirConexion())
        {
            await conexion.ExecuteAsync(
                new CommandDefinition(
                    "UPDATE aud_usuario SET fecha_baja = '2026-11-26' WHERE usuario_id = @usuarioId;",
                    new { usuarioId = usuarioId.ToString("D") },
                    cancellationToken: ct));
        }

        var resultado = await validador.ValidarToken(tokenConBaja, ct);

        Assert.False(resultado.EsValida);
        Assert.Equal("E-SEG-SESION", resultado.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public void AmbitoSistema_ConmutaCtxSesionYRestableceSesionHumanaInclusoAnteExcepcion()
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var (usuarioId, sesionHumana, _) = SembrarUsuarioYSesion();
        var sesionActual = new SesionActual();

        Assert.Null(SesionActual.ObtenerSesionSql());

        using (SesionActual.Establecer(usuarioId, "cajero", sesionHumana, ["CAJERO"]))
        {
            using var conexion = fabrica.Abrir();
            Assert.Equal(sesionHumana.ToString("D"), conexion.ExecuteScalar<string>("SELECT ctx_sesion();"));

            Assert.Throws<InvalidOperationException>((Action)(() =>
            {
                using (sesionActual.AmbitoSistema())
                {
                    Assert.True(sesionActual.EsSistema);
                    Assert.Equal(SesionActual.SesionTecnicaSistemaId.ToString("D"), conexion.ExecuteScalar<string>("SELECT ctx_sesion();"));
                    throw new InvalidOperationException("Fallo simulado dentro del ámbito sistema.");
                }
            }));

            // Restablecida incondicionalmente al salir de AmbitoSistema() incluso con excepción.
            Assert.False(sesionActual.EsSistema);
            Assert.Equal(sesionHumana.ToString("D"), conexion.ExecuteScalar<string>("SELECT ctx_sesion();"));
        }

        // Al cerrar el ámbito de llamada gRPC, AsyncLocal vuelve a null.
        Assert.Null(SesionActual.ObtenerSesionSql());
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ValidarToken_MediantePuertoDeInfraestructuraDatos_ValidaRolesYAlVencerCierraEnBaseDePrueba()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var inicio = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var reloj = new FakeTimeProvider(inicio);
        var (usuarioId, sesionId, token) = SembrarUsuarioYSesion(
            inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));

        using (var conexion = AbrirConexion())
        {
            await conexion.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                    VALUES (@usuarioId, '3a261ac5-b646-55ae-b064-d7fed20997c5', '2026-01-01', NULL, @asignadoPor);
                    """,
                    new
                    {
                        usuarioId = usuarioId.ToString("D"),
                        asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                    },
                    cancellationToken: ct));
        }

        IRepositorioValidacionSesion repositorio = new RepositorioValidacionSesion(fabrica);
        var validador = new ValidadorSesion(
            repositorio,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 15 }),
            NullLogger<ValidadorSesion>.Instance,
            reloj);
        validador.RegistrarActividad(sesionId);

        using var ambitoPrevio = SesionActual.SinSesion();
        var valida = await validador.ValidarToken(token, ct);
        Assert.True(valida.EsValida);
        Assert.Equal(sesionId, valida.Sesion!.SesionId);
        Assert.Equal(usuarioId, valida.Sesion.UsuarioId);
        Assert.Contains("CAJERO", valida.Sesion.Roles);
        Assert.Null(SesionActual.ObtenerSesionSql());

        reloj.Advance(TimeSpan.FromMinutes(15).Add(TimeSpan.FromSeconds(1)));
        var vencida = await validador.ValidarToken(token, ct);
        Assert.False(vencida.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", vencida.CodigoError);
        Assert.Null(SesionActual.ObtenerSesionSql());

        using var conexionVerificacion = AbrirConexion();
        var fin = await conexionVerificacion.ExecuteScalarAsync<string?>(
            "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
            new { id = sesionId.ToString("D") });
        Assert.False(string.IsNullOrWhiteSpace(fin));
        Assert.Equal(0L, await conexionVerificacion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "ASVS-7.3.2")]
    public async Task ValidarToken_ExpiracionAbsolutaAsvs732_RechazaYCierraSesionAunqueHayaActividadConstante()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var inicio = new DateTimeOffset(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
        var reloj = new FakeTimeProvider(inicio);
        var (usuarioId, sesionId, token) = SembrarUsuarioYSesion(
            inicioUtc: inicio.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));

        IRepositorioValidacionSesion repositorio = new RepositorioValidacionSesion(fabrica);
        var validador = new ValidadorSesion(
            repositorio,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 30, MinutosExpiracionAbsoluta = 60 }),
            NullLogger<ValidadorSesion>.Instance,
            reloj);
        validador.RegistrarActividad(sesionId);

        // Actividad constante cada 20 minutos (siempre dentro de MinutosInactividad = 30).
        reloj.Advance(TimeSpan.FromMinutes(20));
        Assert.True((await validador.ValidarToken(token, ct)).EsValida);

        reloj.Advance(TimeSpan.FromMinutes(20));
        Assert.True((await validador.ValidarToken(token, ct)).EsValida);

        reloj.Advance(TimeSpan.FromMinutes(20));
        Assert.True((await validador.ValidarToken(token, ct)).EsValida);

        // Supera la duración absoluta de 60 minutos (61 min desde inicio), pese a tener actividad hace 1 min.
        reloj.Advance(TimeSpan.FromMinutes(1));
        var expirada = await validador.ValidarToken(token, ct);
        Assert.False(expirada.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", expirada.CodigoError);

        using var conexionVerificacion = AbrirConexion();
        var fin = await conexionVerificacion.ExecuteScalarAsync<string?>(
            "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
            new { id = sesionId.ToString("D") });
        Assert.False(string.IsNullOrWhiteSpace(fin));
        Assert.Equal(0L, await conexionVerificacion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ValidarToken_ConDobleDePuerto_MantieneGarantiasDeHuellaSistemaCtxSesionYAsyncLocal()
    {
        var ct = TestContext.Current.CancellationToken;
        var inicio = new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);
        var reloj = new FakeTimeProvider(inicio);
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        const string token = "token-opaco-doble-0123456789abcdef";
        var huellaEsperada = SesionActual.CalcularHuellaToken(token);

        var doble = new RepositorioValidacionSesionDoble
        {
            SesionDevuelta = new SesionActivaParaValidacion(
                sesionId,
                usuarioId,
                "cajero.doble",
                new string('0', 64),
                ["CAJERO"]),
        };
        var logger = new LoggerCaptura();
        var validador = new ValidadorSesion(
            doble,
            Options.Create(new OpcionesSeguridad { MinutosInactividad = 10 }),
            logger,
            reloj);
        validador.RegistrarActividad(sesionId);

        using var ambitoPrevio = SesionActual.SinSesion();

        // 1. Huella distinta a la esperada debe rechazarse con comparación en tiempo constante y pasar solo la huella al puerto.
        var huellaDistinta = await validador.ValidarToken(token, ct);
        Assert.False(huellaDistinta.EsValida);
        Assert.Equal("E-SEG-SESION", huellaDistinta.CodigoError);
        Assert.Equal(huellaEsperada, doble.UltimaHuellaConsultada);
        Assert.DoesNotContain(token, doble.UltimaHuellaConsultada ?? string.Empty, StringComparison.Ordinal);

        // 2. Si el puerto devolviera la sesión o usuario técnico de sistema, ValidadorSesion igual la rechaza.
        doble.SesionDevuelta = new SesionActivaParaValidacion(
            SesionActual.SesionTecnicaSistemaId,
            SesionActual.UsuarioSistemaId,
            "sistema",
            huellaEsperada,
            ["SISTEMA"]);
        var sistema = await validador.ValidarToken(token, ct);
        Assert.False(sistema.EsValida);
        Assert.Equal("E-SEG-SESION", sistema.CodigoError);

        // 3. Al vencer, el cierre recibe el contexto AsyncLocal de la sesión, restablece AsyncLocal y registra fallo de motor sin propagar excepción.
        doble.SesionDevuelta = new SesionActivaParaValidacion(
            sesionId,
            usuarioId,
            "cajero.doble",
            huellaEsperada,
            ["CAJERO"]);
        doble.ResultadoCierre = new ResultadoCierreSesion(Exito: false, CodigoMotor: 5);

        Assert.True((await validador.ValidarToken(token, ct)).EsValida);
        reloj.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));

        var vencida = await validador.ValidarToken(token, ct);
        Assert.False(vencida.EsValida);
        Assert.Equal("E-SEG-SESION-VENCIDA", vencida.CodigoError);
        Assert.Equal(sesionId, doble.UltimoCierreSesionId);
        Assert.Equal(sesionId, doble.CtxSesionDuranteCierre);
        Assert.Null(SesionActual.ObtenerSesionSql());
        Assert.Contains(logger.Eventos, e => e.EventId.Id == 1003 && e.Mensaje.Contains("SQLite 5", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task ModuloComun_ComponeValidadorSesionConElPuertoDeValidacionRegistrado()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        new ModuloComun().RegistrarServicios(servicios, new ConfigurationManager());

        var registro = Assert.Single(servicios, d => d.ServiceType == typeof(IRepositorioValidacionSesion));
        Assert.Equal(typeof(RepositorioValidacionSesion), registro.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, registro.Lifetime);

        var doble = new RepositorioValidacionSesionDoble();
        servicios.AddSingleton<IRepositorioValidacionSesion>(doble);
        using var proveedor = servicios.BuildServiceProvider();

        var validador = proveedor.GetRequiredService<ValidadorSesion>();
        _ = await validador.ValidarToken("token-sintetico", TestContext.Current.CancellationToken);

        Assert.NotNull(doble.UltimaHuellaConsultada);
    }

    private sealed class RepositorioValidacionSesionDoble : IRepositorioValidacionSesion
    {
        public SesionActivaParaValidacion? SesionDevuelta { get; set; }

        public ResultadoCierreSesion ResultadoCierre { get; set; } = new(Exito: true);

        public string? UltimaHuellaConsultada { get; private set; }

        public Guid? UltimoCierreSesionId { get; private set; }

        public Guid? CtxSesionDuranteCierre { get; private set; }

        public Task<SesionActivaParaValidacion?> ObtenerSesionActivaPorHuella(
            string huellaToken,
            CancellationToken ct = default)
        {
            UltimaHuellaConsultada = huellaToken;
            return Task.FromResult(SesionDevuelta);
        }

        public Task<ResultadoCierreSesion> CerrarSesionPorVencimiento(
            Guid sesionId,
            DateTimeOffset finUtc,
            CancellationToken ct = default)
        {
            UltimoCierreSesionId = sesionId;
            CtxSesionDuranteCierre = SesionActual.ObtenerSesionSql();
            return Task.FromResult(ResultadoCierre);
        }
    }

    private sealed class LoggerCaptura : ILogger<ValidadorSesion>
    {
        public List<(EventId EventId, string Mensaje)> Eventos { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Eventos.Add((eventId, formatter(state, exception)));
    }
}
