using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D13;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-32")]
public sealed class SuplenciaRolIntegracionPruebas : BaseDePrueba
{
    private const string PermisoPruebaOc = "d5.registrar_alerta_ros";

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-9")]
    public async Task CerrarSuplencia_AsignacionFuturaRevocada_InvalidaRolYPermisosEnMismaOperacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 3, 14, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Suplencia#2026");

        var (adminId, repLegalId) = PrepararEscenarioBase(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioAdmin = CrearServicioAdministracion(reloj, derivador);
        var validador = CrearValidadorSesion(reloj);

        var sesionAdmin = await IniciarSesionYActivarAsync(servicioLogin, validador, "admin.suplencia", "Clave!Suplencia#2026", ct);
        var sesionRepLegal = await IniciarSesionYActivarAsync(servicioLogin, validador, "replegal.suplencia", "Clave!Suplencia#2026", ct);

        using (SesionActual.Establecer(repLegalId, "replegal.suplencia", sesionRepLegal.SesionUsuarioId, sesionRepLegal.Roles))
        {
            var resSuplencia = await servicioAdmin.RegistrarSuplencia(
                new RegistrarSuplenciaComando(
                    Guid.CreateVersion7(),
                    repLegalId,
                    Rol.RepresentanteLegalId,
                    Rol.OficialCumplimientoId,
                    null,
                    new DateOnly(2026, 11, 30),
                    new DateOnly(2026, 12, 18),
                    "Suplencia con asignación futura para prueba #20",
                    OmitirAsignacionRol: true),
                ct);
            Assert.True(resSuplencia.EsExito, resSuplencia.EsFallo ? resSuplencia.Error.Mensaje : string.Empty);

            using (SesionActual.Establecer(adminId, "admin.suplencia", sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
            {
                var resAsignacionFutura = await servicioAdmin.AsignarRol(
                    new AsignarRolComando(
                        Guid.CreateVersion7(),
                        repLegalId,
                        Rol.OficialCumplimientoId,
                        new DateOnly(2026, 12, 10),
                        new DateOnly(2026, 12, 18)),
                    ct);
                Assert.True(resAsignacionFutura.EsExito, resAsignacionFutura.EsFallo ? resAsignacionFutura.Error.Mensaje : string.Empty);
            }

            AvanzarFechaOperativa(new DateOnly(2026, 12, 3));

            var resCierre = await servicioAdmin.CerrarSuplencia(
                new CerrarSuplenciaComando(
                    Guid.CreateVersion7(),
                    resSuplencia.Valor.SuplenciaRolId,
                    "REVOCADA",
                    new DateOnly(2026, 12, 3)),
                ct);

            Assert.True(resCierre.EsExito, resCierre.EsFallo ? resCierre.Error.Mensaje : string.Empty);
            Assert.Equal("REVOCADA", resCierre.Valor.Estado);
            Assert.Equal(new DateOnly(2026, 12, 3), resCierre.Valor.FechaCierre);
            Assert.Equal(new DateOnly(2026, 12, 3), resCierre.Valor.RolSuplidoHasta);
        }

        VerificarVigenciaEnBase(repLegalId, "2026-12-03", "2026-12-03");
        VerificarCadenaBitacoraIntegra();

        // Ni en la fecha de revocación ni al llegar la fecha futura (2026-12-10) debe otorgar OC ni sus permisos.
        await VerificarSinRolNiPermisoOcAsync(validador, reloj, sesionRepLegal.TokenSesion!, repLegalId, ct);

        AvanzarFechaOperativa(new DateOnly(2026, 12, 10));
        await VerificarSinRolNiPermisoOcAsync(validador, reloj, sesionRepLegal.TokenSesion!, repLegalId, ct);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-9")]
    public async Task CerrarSuplencia_AsignacionActivaFinalizada_AcortaVigenciaYRetiraPermisosInmediatamente()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 3, 14, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Suplencia#2026");

        var (_, repLegalId) = PrepararEscenarioBase(hashClave);
        AvanzarFechaOperativa(new DateOnly(2026, 12, 3));

        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioAdmin = CrearServicioAdministracion(reloj, derivador);
        var validador = CrearValidadorSesion(reloj);

        var sesionRepLegal = await IniciarSesionYActivarAsync(servicioLogin, validador, "replegal.suplencia", "Clave!Suplencia#2026", ct);

        using (SesionActual.Establecer(repLegalId, "replegal.suplencia", sesionRepLegal.SesionUsuarioId, sesionRepLegal.Roles))
        {
            var resSuplencia = await servicioAdmin.RegistrarSuplencia(
                new RegistrarSuplenciaComando(
                    Guid.CreateVersion7(),
                    repLegalId,
                    Rol.RepresentanteLegalId,
                    Rol.OficialCumplimientoId,
                    null,
                    new DateOnly(2026, 11, 30),
                    new DateOnly(2026, 12, 18),
                    "Suplencia activa por retorno anticipado"),
                ct);
            Assert.True(resSuplencia.EsExito, resSuplencia.EsFallo ? resSuplencia.Error.Mensaje : string.Empty);

            // Mientras sigue VIGENTE debe otorgar OFICIAL_CUMPLIMIENTO y su permiso tanto en menú como en gRPC.
            var validacionVigente = await validador.ValidarToken(sesionRepLegal.TokenSesion, ct);
            Assert.True(validacionVigente.EsValida);
            Assert.Contains(Rol.NombreOficialCumplimiento, validacionVigente.Sesion!.Roles);

            var rolesYPermisosVigentes = await ConsultarRolesYPermisosAsync(repLegalId, reloj, ct);
            Assert.Contains(Rol.NombreOficialCumplimiento, rolesYPermisosVigentes.Roles);
            Assert.Contains(PermisoPruebaOc, rolesYPermisosVigentes.Permisos);

            var resCierre = await servicioAdmin.CerrarSuplencia(
                new CerrarSuplenciaComando(
                    Guid.CreateVersion7(),
                    resSuplencia.Valor.SuplenciaRolId,
                    "FINALIZADA",
                    new DateOnly(2026, 12, 3)),
                ct);

            Assert.True(resCierre.EsExito, resCierre.EsFallo ? resCierre.Error.Mensaje : string.Empty);
            Assert.Equal("FINALIZADA", resCierre.Valor.Estado);
            Assert.Equal(new DateOnly(2026, 12, 3), resCierre.Valor.FechaCierre);
            Assert.Equal(new DateOnly(2026, 12, 3), resCierre.Valor.RolSuplidoHasta);
        }

        VerificarVigenciaEnBase(repLegalId, "2026-11-30", "2026-12-03");
        VerificarCadenaBitacoraIntegra();

        await VerificarSinRolNiPermisoOcAsync(validador, reloj, sesionRepLegal.TokenSesion!, repLegalId, ct);

        AvanzarFechaOperativa(new DateOnly(2026, 12, 4));
        await VerificarSinRolNiPermisoOcAsync(validador, reloj, sesionRepLegal.TokenSesion!, repLegalId, ct);
    }

    private (Guid AdminId, Guid RepLegalId) PrepararEscenarioBase(string hashClave)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var adminId = SembrarUsuario(cn, "admin.suplencia", hashClave, "0102030491", Rol.AdministradorSistemaId);
        var repLegalId = SembrarUsuario(cn, "replegal.suplencia", hashClave, "0102030492", Rol.RepresentanteLegalId);

        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolOcId, @permiso, 0);
            """,
            new { rolOcId = Rol.OficialCumplimientoId.ToString("D"), permiso = PermisoPruebaOc },
            tx);
        tx.Commit();

        return (adminId, repLegalId);
    }

    private static Guid SembrarUsuario(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        Guid rolId)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();

        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Prueba', 'Suplencia', NULL,
                '1988-05-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId = rolId.ToString("D"),
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);
        tx.Commit();

        return usuarioId;
    }

    private void AvanzarFechaOperativa(DateOnly fecha)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        var abiertaEn = $"{fecha:yyyy-MM-dd}T08:00:00.000Z";
        cn.Execute(
            """
            UPDATE reg_fecha_operativa
            SET estado = 'EN_CIERRE'
            WHERE estado = 'ABIERTA';
            UPDATE reg_fecha_operativa
            SET estado = 'CERRADA',
                cerrada_en = @abiertaEn
            WHERE estado = 'EN_CIERRE';
            INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
            VALUES (@id, @fecha, 'ABIERTA', @abiertaEn, @abiertaPor);
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                fecha = fecha.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                abiertaEn,
                abiertaPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);
        tx.Commit();
    }

    private void VerificarVigenciaEnBase(Guid usuarioId, string desdeEsperado, string hastaEsperado)
    {
        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(string Desde, string Hasta)>(
            """
            SELECT desde, hasta
            FROM aud_usuario_rol
            WHERE usuario_id = @usuarioId
              AND rol_id = @rolOcId;
            """,
            new
            {
                usuarioId = usuarioId.ToString("D"),
                rolOcId = Rol.OficialCumplimientoId.ToString("D"),
            });

        Assert.Equal(desdeEsperado, fila.Desde);
        Assert.Equal(hastaEsperado, fila.Hasta);
    }

    private void VerificarCadenaBitacoraIntegra()
    {
        using var cn = AbrirConexion();
        var rotos = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;");
        Assert.Equal(0L, rotos);
    }

    private async Task VerificarSinRolNiPermisoOcAsync(
        ValidadorSesion validador,
        TimeProvider reloj,
        string tokenSesion,
        Guid usuarioId,
        CancellationToken ct)
    {
        var validacion = await validador.ValidarToken(tokenSesion, ct);
        Assert.True(validacion.EsValida, validacion.MensajeError);
        Assert.DoesNotContain(Rol.NombreOficialCumplimiento, validacion.Sesion!.Roles);
        Assert.Contains(Rol.NombreRepresentanteLegal, validacion.Sesion.Roles);

        var rolesYPermisos = await ConsultarRolesYPermisosAsync(usuarioId, reloj, ct);
        Assert.DoesNotContain(Rol.NombreOficialCumplimiento, rolesYPermisos.Roles);
        Assert.DoesNotContain(PermisoPruebaOc, rolesYPermisos.Permisos);
        Assert.Contains(Rol.NombreRepresentanteLegal, rolesYPermisos.Roles);
    }

    private async Task<RolesYPermisosUsuario> ConsultarRolesYPermisosAsync(
        Guid usuarioId,
        TimeProvider reloj,
        CancellationToken ct)
    {
        var fabrica = CrearFabrica();
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj);
        var repoSesiones = new SesionUsuarioRepositorio();
        await using var tx = await uow.Iniciar(ct);
        var resultado = await repoSesiones.ObtenerRolesYPermisos(tx, usuarioId, ct);
        await tx.Deshacer(ct);
        return resultado;
    }

    private static async Task<SesionIniciada> IniciarSesionYActivarAsync(
        ServicioIniciarSesion servicioLogin,
        ValidadorSesion validador,
        string nombreUsuario,
        string contrasenia,
        CancellationToken ct)
    {
        var login = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Prueba-Integracion"),
            ct);
        Assert.True(login.EsExito, login.EsFallo ? login.Error.Mensaje : string.Empty);
        validador.RegistrarActividad(login.Valor.SesionUsuarioId);
        return login.Valor;
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioIniciarSesion CrearServicioIniciarSesion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabrica();
        return new ServicioIniciarSesion(
            new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioAdministrarUsuariosYRoles CrearServicioAdministracion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErroresRespaldo();
        var consultas = new ConsultaSql(fabrica);
        return new ServicioAdministrarUsuariosYRoles(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new UsuarioRepositorio(consultas),
            new RolRepositorio(),
            new SuplenciaRolRepositorio(),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultas),
            derivador,
            new SesionActual(),
            reloj,
            traductor);
    }

    private ValidadorSesion CrearValidadorSesion(TimeProvider reloj) =>
        new(
            CrearFabrica(),
            Options.Create(new OpcionesSeguridad()),
            NullLogger<ValidadorSesion>.Instance,
            reloj);
}
