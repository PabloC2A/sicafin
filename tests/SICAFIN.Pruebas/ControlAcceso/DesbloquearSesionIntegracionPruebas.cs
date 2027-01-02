using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Infraestructura.Datos;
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
public sealed class DesbloquearSesionIntegracionPruebas : BaseDePrueba
{
    private const string Nombre = "usuario.desbloqueo";
    private const string Clave = "ClaveSintetica#2026";
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero));

    private (Guid UsuarioId, ServicioIniciarSesion Inicio, ServicioDesbloquearSesion Desbloqueo, ValidadorSesion Validador) Preparar()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var usuarioId = Guid.CreateVersion7();
        var personaId = Guid.CreateVersion7();
        var derivador = new DerivadorClaves();
        using (var cn = AbrirConexion())
        {
            cn.Execute("""
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', '0102030411', 'Usuario', 'Prueba',
                    '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
                );
                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (@usuarioId, @personaId, @nombre, @hash, 0, 'ACTIVO', '2026-01-01');
                """, new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                nombre = Nombre,
                hash = derivador.Derivar(Clave)
            });
        }

        var fabrica = CrearFabricaOperativaConSesionActual();
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), _reloj);
        var usuarios = new UsuarioRepositorio(new ConsultaSql(fabrica));
        var sesiones = new SesionUsuarioRepositorio();
        var sesion = new SesionActual();
        var validador = new ValidadorSesion(fabrica, Options.Create(new OpcionesSeguridad()),
            NullLogger<ValidadorSesion>.Instance, _reloj);
        return (usuarioId, new ServicioIniciarSesion(uow, usuarios, sesiones, derivador, sesion, _reloj, 2, null, sesiones, validador),
            new ServicioDesbloquearSesion(uow, usuarios, sesiones, sesiones, validador, derivador, sesion, _reloj, 2, 480),
            validador);
    }

    [Fact]
    public async Task ClaveCorrecta_RotaTokenYRenuevaActividadSinCrearOCerrarSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, inicio, desbloqueo, validador) = Preparar();
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        var sesion = abierta.Valor;
        validador.RegistrarActividad(sesion.SesionUsuarioId);
        _reloj.Advance(TimeSpan.FromMinutes(20));
        string? nuevoToken;
        using (SesionActual.Establecer(usuarioId, Nombre, sesion.SesionUsuarioId, []))
        {
            Assert.True(desbloqueo.Bloquear().Exito);
            var resultado = await desbloqueo.Desbloquear(Clave, ct);
            Assert.True(resultado.Exito);
            nuevoToken = resultado.NuevoToken;
        }

        Assert.False(string.IsNullOrWhiteSpace(nuevoToken));
        Assert.NotEqual(sesion.TokenSesion, nuevoToken);
        Assert.False((await validador.ValidarToken(sesion.TokenSesion, ct)).EsValida);
        _reloj.Advance(TimeSpan.FromMinutes(20));
        Assert.True((await validador.ValidarToken(nuevoToken, ct)).EsValida);
        using var cn = AbrirConexion();
        var filas = (await cn.QueryAsync<(string Id, string Inicio, string? Fin)>(
            "SELECT sesion_usuario_id, inicio, fin FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'EXITO' ORDER BY inicio, fin IS NULL;",
            new { id = usuarioId.ToString("D") })).ToList();
        Assert.Equal(2, filas.Count);
        Assert.Equal(sesion.SesionUsuarioId.ToString("D"), filas[0].Id);
        Assert.NotNull(filas[0].Fin);
        Assert.NotEqual(sesion.SesionUsuarioId.ToString("D"), filas[1].Id);
        Assert.Equal(sesion.InicioUtc, DateTimeOffset.Parse(filas[1].Inicio, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Null(filas[1].Fin);
    }

    [Fact]
    public async Task ClaveIncorrecta_ContabilizaBloqueaYCierraSesionesAbiertas()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, inicio, desbloqueo, validador) = Preparar();
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        var sesion = abierta.Valor;
        validador.RegistrarActividad(sesion.SesionUsuarioId);
        _reloj.Advance(TimeSpan.FromMinutes(20));
        using (SesionActual.Establecer(usuarioId, Nombre, sesion.SesionUsuarioId, []))
        {
            var primero = await desbloqueo.Desbloquear("Incorrecta", ct);
            Assert.False(primero.Exito);
            var segundo = await desbloqueo.Desbloquear("Incorrecta", ct);
            Assert.False(segundo.Exito);
            Assert.Equal("E-SEG-SESION", segundo.Error?.Codigo);
            var tercero = await desbloqueo.Desbloquear(Clave, ct);
            Assert.False(tercero.Exito);
            Assert.Equal("E-SEG-SESION", tercero.Error?.Codigo);
        }

        Assert.False(validador.EsActividadVigente(sesion.SesionUsuarioId));
        Assert.False((await validador.ValidarToken(sesion.TokenSesion, ct)).EsValida);
        using var cn = AbrirConexion();
        Assert.Equal("BLOQUEADO", await cn.ExecuteScalarAsync<string>(
            "SELECT estado FROM aud_usuario WHERE usuario_id = @id;", new { id = usuarioId.ToString("D") }));
        Assert.NotNull(await cn.ExecuteScalarAsync<string?>(
            "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;", new { id = sesion.SesionUsuarioId.ToString("D") }));
        Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'FALLO';", new { id = usuarioId.ToString("D") }));
        Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'BLOQUEO';", new { id = usuarioId.ToString("D") }));
    }

    [Fact]
    public async Task SesionBloqueada_ValidarTokenNoRenuevaActividad()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, inicio, desbloqueo, validador) = Preparar();
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        var sesion = abierta.Valor;
        validador.RegistrarActividad(sesion.SesionUsuarioId);
        using (SesionActual.Establecer(sesion.UsuarioId, Nombre, sesion.SesionUsuarioId, []))
        {
            Assert.True(desbloqueo.Bloquear().Exito);
        }

        _reloj.Advance(TimeSpan.FromMinutes(20));
        Assert.True((await validador.ValidarToken(sesion.TokenSesion, ct)).EsValida);
        _reloj.Advance(TimeSpan.FromMinutes(15));
        Assert.False(validador.EsActividadVigente(sesion.SesionUsuarioId));
    }

    [Fact]
    public async Task LockoutEnLogin_CierraYRevocaSesionesActivas()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, inicio, _, validador) = Preparar();
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        var sesion = abierta.Valor;
        validador.RegistrarActividad(sesion.SesionUsuarioId);

        Assert.True((await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, "Mala1", "127.0.0.1", "Caja"), ct)).EsFallo);
        Assert.True((await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, "Mala2", "127.0.0.1", "Caja"), ct)).EsFallo);

        Assert.False(validador.EsActividadVigente(sesion.SesionUsuarioId));
        using var cn = AbrirConexion();
        Assert.NotNull(await cn.ExecuteScalarAsync<string?>(
            "SELECT fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;", new { id = sesion.SesionUsuarioId.ToString("D") }));
    }

    [Fact]
    public async Task ClaveCorrecta_NoFiltraIntentosRestantesYRotaToken()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, inicio, desbloqueo, validador) = Preparar();
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        validador.RegistrarActividad(abierta.Valor.SesionUsuarioId);
        using (SesionActual.Establecer(usuarioId, Nombre, abierta.Valor.SesionUsuarioId, []))
        {
            Assert.False((await desbloqueo.Desbloquear("Incorrecta", ct)).Exito);
            var resultado = await desbloqueo.Desbloquear(Clave, ct);
            Assert.True(resultado.Exito);
            Assert.False(string.IsNullOrWhiteSpace(resultado.NuevoToken));
            Assert.NotEqual(abierta.Valor.TokenSesion, resultado.NuevoToken);
        }
    }

    [Fact]
    public async Task RechazaAnonimoYSesionConTopeAbsoluto()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, inicio, desbloqueo, validador) = Preparar();
        Assert.False((await desbloqueo.Desbloquear(Clave, ct)).Exito);
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        var sesion = abierta.Valor;
        validador.RegistrarActividad(sesion.SesionUsuarioId);
        for (var i = 0; i < 23; i++)
        {
            _reloj.Advance(TimeSpan.FromMinutes(20));
            Assert.True((await validador.ValidarToken(sesion.TokenSesion, ct)).EsValida);
        }

        _reloj.Advance(TimeSpan.FromMinutes(21));
        Assert.True(validador.EsActividadVigente(sesion.SesionUsuarioId));
        using (SesionActual.Establecer(usuarioId, Nombre, sesion.SesionUsuarioId, []))
        {
            var resultado = await desbloqueo.Desbloquear(Clave, ct);
            Assert.False(resultado.Exito);
            Assert.Equal("E-SEG-SESION-VENCIDA", resultado.Error?.Codigo);
        }

        using var cn = AbrirConexion();
        var fila = await cn.QuerySingleAsync<(string Inicio, string? Fin)>(
            "SELECT inicio, fin FROM aud_sesion_usuario WHERE sesion_usuario_id = @id;",
            new { id = sesion.SesionUsuarioId.ToString("D") });
        Assert.Equal(sesion.InicioUtc,
            DateTimeOffset.Parse(fila.Inicio, System.Globalization.CultureInfo.InvariantCulture));
        Assert.NotNull(fila.Fin);
    }

    [Theory]
    [InlineData("BLOQUEADO")]
    [InlineData("BAJA")]
    public async Task UsuarioNoActivo_RechazaDesbloqueo(string estado)
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, inicio, desbloqueo, validador) = Preparar();
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        var sesion = abierta.Valor;
        validador.RegistrarActividad(sesion.SesionUsuarioId);
        using (var cn = AbrirConexion())
        {
            await cn.ExecuteAsync("UPDATE aud_usuario SET estado = @estado, fecha_baja = @baja WHERE usuario_id = @id;",
                new { estado, baja = estado == "BAJA" ? "2026-11-27" : null, id = usuarioId.ToString("D") });
        }

        using (SesionActual.Establecer(usuarioId, Nombre, sesion.SesionUsuarioId, []))
        {
            Assert.False((await desbloqueo.Desbloquear(Clave, ct)).Exito);
        }
    }

    [Fact]
    public async Task Adaptador_RechazaNulosYDevuelveErrorEstructurado()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, inicio, desbloqueo, validador) = Preparar();
        var fabrica = CrearFabricaOperativaConSesionActual();
        var consultas = new ConsultaSql(fabrica);
        var traductor = new TraductorErroresRespaldo();
        var uow = new UnidadDeTrabajo(fabrica, traductor, _reloj);
        var usuarios = new UsuarioRepositorio(consultas);
        var sesiones = new SesionUsuarioRepositorio();
        var sesion = new SesionActual();
        var institucion = new InstitucionRepositorio();
        var oficina = new OficinaRepositorio();
        var sinServicio = new SeguridadYAdministracionGrpc(inicio,
            new ServicioAdministrarUsuariosYRoles(uow, usuarios, new RolRepositorio(), new SuplenciaRolRepositorio(),
                sesiones, new ParametrosVigentes(consultas), new DerivadorClaves(), sesion, _reloj, traductor),
            new ServicioDesbloquearODarDeBajaAUnUsuario(uow, usuarios, sesion, traductor, _reloj),
            new ServicioConfigurarInstitucionYOficinas(uow, institucion, oficina, new VinculoComunRepositorio(), sesiones, sesion, traductor),
            new ServicioMantenerCatalogosExternos(uow, new EnteReguladorRepositorio(), new CatalogoExternoRepositorio(),
                new JerarquiaNormativaRepositorio(), new PoliticaRetencionRepositorio(), sesiones, sesion, traductor),
            new ServicioConfigurarCajasYTiposDeTransaccion(uow, new CajaRepositorio(), new TipoTransaccionRepositorio(),
                institucion, oficina, sesiones, sesion, traductor),
            validador, NullLogger<SeguridadYAdministracionGrpc>.Instance, consultas,
            servicioDesbloquearSesion: null);
        var grpc = new SeguridadYAdministracionGrpc(inicio,
            new ServicioAdministrarUsuariosYRoles(uow, usuarios, new RolRepositorio(), new SuplenciaRolRepositorio(),
                sesiones, new ParametrosVigentes(consultas), new DerivadorClaves(), sesion, _reloj, traductor),
            new ServicioDesbloquearODarDeBajaAUnUsuario(uow, usuarios, sesion, traductor, _reloj),
            new ServicioConfigurarInstitucionYOficinas(uow, institucion, oficina, new VinculoComunRepositorio(), sesiones, sesion, traductor),
            new ServicioMantenerCatalogosExternos(uow, new EnteReguladorRepositorio(), new CatalogoExternoRepositorio(),
                new JerarquiaNormativaRepositorio(), new PoliticaRetencionRepositorio(), sesiones, sesion, traductor),
            new ServicioConfigurarCajasYTiposDeTransaccion(uow, new CajaRepositorio(), new TipoTransaccionRepositorio(),
                institucion, oficina, sesiones, sesion, traductor),
            validador, NullLogger<SeguridadYAdministracionGrpc>.Instance, consultas,
            servicioDesbloquearSesion: desbloqueo);
        var contexto = new ContextoLlamadaGrpcFake(ct: ct);
        var noDisponible = await sinServicio.DesbloquearSesion(new DesbloquearSesionSolicitud { Clave = Clave }, contexto);
        Assert.False(noDisponible.Exito);
        Assert.Equal("E-SEG-DESBLOQUEO-SERVICIO", noDisponible.Error?.Codigo);
        var respuesta = await grpc.DesbloquearSesion(new DesbloquearSesionSolicitud { Clave = Clave }, contexto);
        Assert.False(respuesta.Exito);
        Assert.Equal("E-SEG-SESION-VENCIDA", respuesta.Error?.Codigo);
    }

    [Fact]
    public async Task SiRotarActividadFallaTrasConfirmar_CierraSesionNuevaEnCompensacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, inicio, _, _) = Preparar();
        var abierta = await inicio.IniciarSesion(new IniciarSesionComando(Guid.CreateVersion7(), Nombre, Clave,
            "127.0.0.1", "Caja"), ct);
        Assert.True(abierta.EsExito);
        var sesionAbierta = abierta.Valor;

        var fabrica = CrearFabricaOperativaConSesionActual();
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), _reloj);
        var usuarios = new UsuarioRepositorio(new ConsultaSql(fabrica));
        var sesiones = new SesionUsuarioRepositorio();
        var actividadFalla = new ActividadQueFallaAlRotar();
        var desbloqueo = new ServicioDesbloquearSesion(
            uow, usuarios, sesiones, sesiones, actividadFalla, new DerivadorClaves(), new SesionActual(), _reloj, 2, 480);

        using (SesionActual.Establecer(usuarioId, Nombre, sesionAbierta.SesionUsuarioId, []))
        {
            var resultado = await desbloqueo.Desbloquear(Clave, ct);
            Assert.False(resultado.Exito);
            Assert.Equal("E-SEG-SESION-VENCIDA", resultado.Error?.Codigo);
        }

        using var cn = AbrirConexion();
        var abiertas = await cn.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'EXITO' AND fin IS NULL;",
            new { id = usuarioId.ToString("D") });
        var totales = await cn.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM aud_sesion_usuario WHERE usuario_id = @id AND resultado = 'EXITO';",
            new { id = usuarioId.ToString("D") });
        Assert.Equal(2L, totales);
        Assert.Equal(0L, abiertas);
    }

    [Fact]
    public void ValidadorSesion_MarcarBloqueadaNoResucitaRevocadaYRotarVencidaElimina()
    {
        var (_, _, _, validador) = Preparar();
        var sesionId = Guid.CreateVersion7();
        var nuevaId = Guid.CreateVersion7();

        Assert.False(validador.MarcarBloqueada(sesionId));

        validador.RegistrarActividad(sesionId);
        validador.RevocarSesiones([sesionId]);
        Assert.False(validador.MarcarBloqueada(sesionId));
        Assert.Equal(0, validador.CantidadSesionesRastreadas);

        validador.RegistrarActividad(sesionId);
        _reloj.Advance(TimeSpan.FromMinutes(validador.Opciones.MinutosInactividad + 1));
        Assert.False(validador.RotarActividad(sesionId, nuevaId));
        Assert.Equal(0, validador.CantidadSesionesRastreadas);
        Assert.False(validador.EsActividadVigente(nuevaId));
    }

    private sealed class ActividadQueFallaAlRotar : SICAFIN.Aplicacion.Puertos.ControlAcceso.IActividadDesbloqueoSesion
    {
        public bool EsActividadVigente(Guid sesionId) => true;
        public bool MarcarBloqueada(Guid sesionId) => true;
        public bool RotarActividad(Guid sesionAnteriorId, Guid nuevaSesionId) => false;
        public void RevocarSesiones(IEnumerable<Guid> sesionesIds) { }
    }
}
