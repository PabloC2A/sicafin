using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-31")]
public sealed class UsuarioPruebas
{
    private const string HashEjemplo = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public void IniciarSesion_UsuarioActivoNaturalYClaveValida_RetornaExito()
    {
        var usuario = CrearUsuario();

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public void IniciarSesion_ClaveInvalida_RechazaConESegCredenciales()
    {
        var usuario = CrearUsuario();

        var resultado = usuario.IniciarSesion(claveValida: false);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-CREDENCIALES", resultado.Error.Codigo);
    }

    [Theory]
    [InlineData("sistema", true)]
    [InlineData("empresa.coop", false)]
    [Trait("Criterio", "SCRUM-31/CA-7")]
    public void IniciarSesion_CuentaTecnicaOJuridica_RechazaConESegCuentaTecnica(string nombre, bool esNatural)
    {
        var id = nombre == "sistema" ? Usuario.UsuarioSistemaId : Guid.CreateVersion7();
        var usuario = CrearUsuario(usuarioId: id, nombreUsuario: nombre, esPersonaNatural: esNatural);

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-CUENTA-TECNICA", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public void IniciarSesion_UsuarioBloqueado_RechazaConESegUsuarioBloqueado()
    {
        var usuario = CrearUsuario(estado: EstadoUsuario.Bloqueado);

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-USUARIO-BLOQUEADO", resultado.Error.Codigo);
    }

    [Theory]
    [InlineData(EstadoUsuario.Baja, false)]
    [InlineData(EstadoUsuario.Activo, true)]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public void IniciarSesion_UsuarioDadoDeBaja_RechazaConESegUsuarioInactivo(EstadoUsuario estado, bool conFechaBaja)
    {
        var usuario = CrearUsuario(
            estado: estado,
            fechaBaja: conFechaBaja ? new DateOnly(2026, 11, 20) : null);

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-USUARIO-INACTIVO", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public void Bloquear_TransicionesEstadoES10_CumpleInvariantes()
    {
        var activo = CrearUsuario();
        var ok = activo.Bloquear();
        Assert.True(ok.EsExito);
        Assert.Equal(EstadoUsuario.Bloqueado, activo.Estado);
        Assert.Equal("BLOQUEADO", activo.EstadoComoTexto());

        var repetido = activo.Bloquear();
        Assert.True(repetido.EsFallo);
        Assert.Equal("E-SEG-ESTADO-INVALIDO", repetido.Error.Codigo);

        var sistema = CrearUsuario(usuarioId: Usuario.UsuarioSistemaId, nombreUsuario: "sistema");
        Assert.Equal("E-SEG-CUENTA-TECNICA", sistema.Bloquear().Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-4")]
    public void Desbloquear_SoloPermisoAdministrativo_HabilitaUsuarioBloqueado()
    {
        var bloqueado = CrearUsuario(estado: EstadoUsuario.Bloqueado);

        var sinPermiso = bloqueado.Desbloquear(["d1.abrir_turno", "d13.iniciar_sesion"]);
        Assert.True(sinPermiso.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", sinPermiso.Error.Codigo);
        Assert.Equal(EstadoUsuario.Bloqueado, bloqueado.Estado);

        var conPermiso = bloqueado.Desbloquear(["d13.desbloquear_usuario"]);
        Assert.True(conPermiso.EsExito);
        Assert.Equal(EstadoUsuario.Activo, bloqueado.Estado);
    }

    private static Usuario CrearUsuario(
        Guid? usuarioId = null,
        string nombreUsuario = "juan.perez",
        EstadoUsuario estado = EstadoUsuario.Activo,
        DateOnly? fechaBaja = null,
        bool esPersonaNatural = true) =>
        new(
            usuarioId ?? Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            nombreUsuario,
            HashEjemplo,
            segundoFactorActivo: false,
            estado,
            new DateOnly(2026, 1, 10),
            fechaBaja,
            esPersonaNatural);

    [Fact]
    [Trait("Historia", "SCRUM-32")]
    [Trait("Criterio", "SCRUM-32/CA-1")]
    public void Crear_UsuarioValidoYAutorizacionCuentaSistema_CumpleReglas()
    {
        var creado = Usuario.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "maria.lopez",
            HashEjemplo,
            new DateOnly(2026, 3, 1));

        Assert.True(creado.EsExito);
        Assert.Equal("maria.lopez", creado.Valor.NombreUsuario);
        Assert.Equal(EstadoUsuario.Activo, creado.Valor.Estado);

        var cuentaSistema = Usuario.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "sistema",
            HashEjemplo,
            new DateOnly(2026, 3, 1));
        Assert.True(cuentaSistema.EsFallo);
        Assert.Equal("E-SEG-CUENTA-TECNICA", cuentaSistema.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-32")]
    [Trait("Criterio", "SCRUM-32/CA-4")]
    public void AsignarRol_IncompatibleSinSuplenciaYExcepcionOcTemporal_CumpleSegregacion()
    {
        var adminId = Guid.CreateVersion7();
        var usuario = CrearUsuario();
        var rolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");

        var primera = usuario.AsignarRol(
            Rol.RepresentanteLegalId,
            new DateOnly(2026, 1, 1),
            hasta: null,
            adminId,
            new HashSet<Guid> { Rol.AuditorId, Rol.OficialCumplimientoId });
        Assert.True(primera.EsExito);

        // Rol incompatible sin suplencia debe rechazarse con E-AUD-012.
        var incompatible = usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 10),
            adminId,
            new HashSet<Guid> { Rol.RepresentanteLegalId });
        Assert.True(incompatible.EsFallo);
        Assert.Equal("E-AUD-012", incompatible.Error.Codigo);

        // Con suplencia vigente: rechaza si hasta es nulo o sale del rango; acepta dentro de [sr.Desde, sr.Hasta].
        var suplencia = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            usuario.UsuarioId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 13),
            "Suplencia autorizada",
            usuario.UsuarioId,
            usuario.AsignacionesRol,
            [],
            30).Valor;

        var sinFin = usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 2),
            hasta: null,
            usuario.UsuarioId,
            new HashSet<Guid> { Rol.RepresentanteLegalId },
            [suplencia]);
        Assert.True(sinFin.EsFallo);
        Assert.Equal("E-AUD-012", sinFin.Error.Codigo);

        var fueraRango = usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 14),
            usuario.UsuarioId,
            new HashSet<Guid> { Rol.RepresentanteLegalId },
            [suplencia]);
        Assert.True(fueraRango.EsFallo);
        Assert.Equal("E-AUD-012", fueraRango.Error.Codigo);

        var temporalValido = usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 13),
            usuario.UsuarioId,
            new HashSet<Guid> { Rol.RepresentanteLegalId },
            [suplencia]);
        Assert.True(temporalValido.EsExito);

        // Rol compatible (Secretario) funciona normalmente y solape de mismo rol rechaza E-DAT-006.
        var secretario = usuario.AsignarRol(
            rolSecretarioId,
            new DateOnly(2026, 1, 1),
            null,
            adminId,
            new HashSet<Guid> { Rol.AuditorId });
        Assert.True(secretario.EsExito);

        var solapado = usuario.AsignarRol(
            rolSecretarioId,
            new DateOnly(2026, 2, 1),
            null,
            adminId,
            new HashSet<Guid>());
        Assert.True(solapado.EsFallo);
        Assert.Equal("E-DAT-006", solapado.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-32")]
    [Trait("Criterio", "SCRUM-32/CA-2")]
    public void RetirarRol_RegistraFechaCierreEImpideReExtenderSuplenciaCerrada()
    {
        var usuario = CrearUsuario();
        usuario.AsignarRol(
            Rol.RepresentanteLegalId,
            new DateOnly(2026, 1, 1),
            null,
            Guid.CreateVersion7(),
            new HashSet<Guid>());

        var suplencia = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            usuario.UsuarioId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 13),
            "Suplencia temporal",
            usuario.UsuarioId,
            usuario.AsignacionesRol,
            [],
            30).Valor;

        usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 13),
            usuario.UsuarioId,
            new HashSet<Guid> { Rol.RepresentanteLegalId },
            [suplencia]);

        Assert.True(suplencia.Finalizar(usuario.UsuarioId, new DateOnly(2026, 3, 10)).EsExito);
        var retiroValido = usuario.RetirarRol(Rol.OficialCumplimientoId, new DateOnly(2026, 3, 10), [suplencia]);
        Assert.True(retiroValido.EsExito);
        Assert.Equal(new DateOnly(2026, 3, 10), retiroValido.Valor.Hasta);

        var reExtension = usuario.RetirarRol(Rol.OficialCumplimientoId, new DateOnly(2026, 3, 12), [suplencia]);
        Assert.True(reExtension.EsFallo);
        Assert.Equal("E-AUD-013", reExtension.Error.Codigo);

        var retiroAnterior = usuario.RetirarRol(Rol.RepresentanteLegalId, new DateOnly(2025, 12, 31));
        Assert.True(retiroAnterior.EsFallo);
        Assert.Equal("E-AUD-014", retiroAnterior.Error.Codigo);

        // Una suplencia posterior vigente permite retirar/acortar el rol actual aunque exista una suplencia anterior cerrada.
        var suplenciaPosterior = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            usuario.UsuarioId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 4, 1),
            new DateOnly(2026, 4, 15),
            "Segunda suplencia",
            usuario.UsuarioId,
            usuario.AsignacionesRol,
            [suplencia],
            30).Valor;

        Assert.True(usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 4, 1),
            new DateOnly(2026, 4, 15),
            usuario.UsuarioId,
            new HashSet<Guid> { Rol.RepresentanteLegalId },
            [suplenciaPosterior]).EsExito);

        var retiroEnSegundaSuplencia = usuario.RetirarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 4, 5),
            [suplencia, suplenciaPosterior]);
        Assert.True(retiroEnSegundaSuplencia.EsExito);
        Assert.Equal(new DateOnly(2026, 4, 5), retiroEnSegundaSuplencia.Valor.Hasta);
    }

    [Fact]
    [Trait("Historia", "SCRUM-32")]
    [Trait("Criterio", "SCRUM-32/CA-9")]
    public void CerrarRolPorSuplencia_ColapsaAsignacionFuturaYAcortaAsignacionActiva()
    {
        var usuario = CrearUsuario();
        var adminId = Guid.CreateVersion7();
        usuario.AsignarRol(Rol.RepresentanteLegalId, new DateOnly(2026, 1, 1), null, adminId, new HashSet<Guid>());

        // Caso 1: asignación futura dentro de la suplencia colapsa a [FechaCierre, FechaCierre] (Issue #20).
        var suplenciaFutura = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            usuario.UsuarioId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 20),
            "Suplencia con asignacion futura",
            usuario.UsuarioId,
            usuario.AsignacionesRol,
            [],
            30).Valor;

        var asignacionFutura = usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 10),
            new DateOnly(2026, 3, 20),
            adminId,
            new HashSet<Guid> { Rol.RepresentanteLegalId },
            [suplenciaFutura]);
        Assert.True(asignacionFutura.EsExito);

        Assert.True(suplenciaFutura.Revocar(usuario.UsuarioId, new DateOnly(2026, 3, 5)).EsExito);
        var cierreFutura = usuario.CerrarRolPorSuplencia(Rol.OficialCumplimientoId, suplenciaFutura);
        Assert.True(cierreFutura.EsExito);
        Assert.Equal(new DateOnly(2026, 3, 5), cierreFutura.Valor.Desde);
        Assert.Equal(new DateOnly(2026, 3, 5), cierreFutura.Valor.Hasta);

        // Caso 2: asignación ya iniciada en una suplencia posterior se acorta manteniendo Desde intacto.
        var suplenciaActiva = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            usuario.UsuarioId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 4, 1),
            new DateOnly(2026, 4, 15),
            "Suplencia activa",
            usuario.UsuarioId,
            usuario.AsignacionesRol,
            [suplenciaFutura],
            30).Valor;

        Assert.True(usuario.AsignarRol(
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 4, 1),
            new DateOnly(2026, 4, 15),
            usuario.UsuarioId,
            new HashSet<Guid> { Rol.RepresentanteLegalId },
            [suplenciaActiva]).EsExito);

        Assert.True(suplenciaActiva.Finalizar(usuario.UsuarioId, new DateOnly(2026, 4, 6)).EsExito);
        var cierreActiva = usuario.CerrarRolPorSuplencia(Rol.OficialCumplimientoId, suplenciaActiva);
        Assert.True(cierreActiva.EsExito);
        Assert.Equal(new DateOnly(2026, 4, 1), cierreActiva.Valor.Desde);
        Assert.Equal(new DateOnly(2026, 4, 6), cierreActiva.Valor.Hasta);
    }

    [Fact]
    [Trait("Historia", "SCRUM-142")]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    public void Desbloquear_ConPermisoGranularScrum142_CambiaEstadoAActivo()
    {
        var usuario = CrearUsuario(estado: EstadoUsuario.Bloqueado);

        var resultado = usuario.Desbloquear([Usuario.PermisoDesbloquearODarDeBaja]);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoUsuario.Activo, usuario.Estado);
    }

    [Fact]
    [Trait("Historia", "SCRUM-142")]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    public void DarDeBaja_DesdeActivoYBloqueado_CierraRolesSinAlterarDesdeYMarcaBaja()
    {
        var adminId = Guid.CreateVersion7();
        var fechaOperativa = new DateOnly(2026, 11, 26);
        var fechaCierre = fechaOperativa.AddDays(-1);
        var fechaFutura = fechaOperativa.AddDays(5);

        var activo = CrearUsuario(estado: EstadoUsuario.Activo);
        var rolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
        var rolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
        var rolContadorId = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
        Assert.True(activo.AsignarRol(rolCajeroId, new DateOnly(2026, 1, 1), null, adminId, new HashSet<Guid>()).EsExito);
        Assert.True(activo.AsignarRol(rolSecretarioId, fechaOperativa, null, adminId, new HashSet<Guid>()).EsExito);
        Assert.True(activo.AsignarRol(rolContadorId, fechaFutura, null, adminId, new HashSet<Guid>()).EsExito);

        var bajaActivo = activo.DarDeBaja(fechaOperativa, fechaOperativa, esUnicoAdministradorActivo: false);
        Assert.True(bajaActivo.EsExito);
        Assert.Equal(EstadoUsuario.Baja, activo.Estado);
        Assert.Equal(fechaOperativa, activo.FechaBaja);
        Assert.Equal(3, bajaActivo.Valor.Count);
        Assert.Equal(new DateOnly(2026, 1, 1), bajaActivo.Valor[0].Desde);
        Assert.Equal(fechaCierre, bajaActivo.Valor[0].Hasta);
        Assert.Equal(fechaOperativa, bajaActivo.Valor[1].Desde);
        Assert.Equal(fechaOperativa, bajaActivo.Valor[1].Hasta);
        Assert.Equal(fechaFutura, bajaActivo.Valor[2].Desde);
        Assert.Equal(fechaFutura, bajaActivo.Valor[2].Hasta);

        var bloqueado = CrearUsuario(estado: EstadoUsuario.Bloqueado);
        Assert.True(bloqueado.AsignarRol(rolCajeroId, new DateOnly(2026, 2, 1), null, adminId, new HashSet<Guid>()).EsExito);

        var bajaBloqueado = bloqueado.DarDeBaja(fechaOperativa, fechaOperativa, esUnicoAdministradorActivo: false);
        Assert.True(bajaBloqueado.EsExito);
        Assert.Equal(EstadoUsuario.Baja, bloqueado.Estado);
        Assert.Equal(fechaOperativa, bloqueado.FechaBaja);
        Assert.Single(bajaBloqueado.Valor);
        Assert.Equal(new DateOnly(2026, 2, 1), bajaBloqueado.Valor[0].Desde);
        Assert.Equal(fechaCierre, bajaBloqueado.Valor[0].Hasta);
    }

    [Fact]
    [Trait("Historia", "SCRUM-142")]
    [Trait("Criterio", "SCRUM-142/CA-2")]
    public void DarDeBaja_UnicoAdministradorCuentaTecnicaFechaInvalidaOEstadoBaja_Rechaza()
    {
        var fechaOperativa = new DateOnly(2026, 11, 26);

        var unicoAdmin = CrearUsuario(estado: EstadoUsuario.Activo);
        var rechazoUnico = unicoAdmin.DarDeBaja(fechaOperativa, fechaOperativa, esUnicoAdministradorActivo: true);
        Assert.True(rechazoUnico.EsFallo);
        Assert.Equal("E-SEG-ULTIMO-ADMINISTRADOR", rechazoUnico.Error.Codigo);
        Assert.Equal(EstadoUsuario.Activo, unicoAdmin.Estado);

        var sistema = new Usuario(
            Usuario.UsuarioSistemaId,
            Guid.CreateVersion7(),
            "sistema",
            HashEjemplo,
            false,
            EstadoUsuario.Activo,
            new DateOnly(2026, 1, 1),
            null,
            esPersonaNatural: false);
        var rechazoSistema = sistema.DarDeBaja(fechaOperativa, fechaOperativa, esUnicoAdministradorActivo: false);
        Assert.True(rechazoSistema.EsFallo);
        Assert.Equal("E-SEG-CUENTA-TECNICA", rechazoSistema.Error.Codigo);

        var retroactiva = unicoAdmin.DarDeBaja(new DateOnly(2026, 11, 25), fechaOperativa, esUnicoAdministradorActivo: false);
        Assert.True(retroactiva.EsFallo);
        Assert.Equal("E-SEG-FECHA-BAJA-INVALIDA", retroactiva.Error.Codigo);

        Assert.True(unicoAdmin.DarDeBaja(fechaOperativa, fechaOperativa, esUnicoAdministradorActivo: false).EsExito);
        var segundaBaja = unicoAdmin.DarDeBaja(fechaOperativa, fechaOperativa, esUnicoAdministradorActivo: false);
        Assert.True(segundaBaja.EsFallo);
        Assert.Equal("E-SEG-ESTADO-INVALIDO", segundaBaja.Error.Codigo);
    }
}
