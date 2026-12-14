using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Pruebas.Aplicacion;

[Trait("Categoria", "Aplicacion")]
public sealed class ContextoActorYEvaluadoresPruebas
{
    [Fact]
    public void EvaluadorDobleFirma_SinRequerimiento_NoCreaSolicitud()
    {
        var tipo = TipoTransaccion.Reconstruir(
            Guid.CreateVersion7(),
            "DEP",
            ModuloTransaccion.Aho,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: true,
            permitidaNorma: true,
            requiereDobleFirma: false,
            Dinero.Cero);
        var decision = EvaluadorDobleFirma.Evaluar(tipo, Dinero.DeCentavos(50_000), Guid.CreateVersion7(), null, null);

        Assert.True(decision.EsExito);
        Assert.False(decision.Valor!.RequiereCrearSolicitud);
        Assert.Null(decision.Valor.AprobadorEfectivo);
    }

    [Fact]
    public void EvaluadorDobleFirma_SuperaUmbralSinSolicitud_IndicaCrearSolicitud()
    {
        var tipo = TipoTransaccion.Reconstruir(
            Guid.CreateVersion7(),
            "RET",
            ModuloTransaccion.Aho,
            NaturalezaTransaccion.Egreso,
            afectaEfectivo: true,
            permitidaNorma: true,
            requiereDobleFirma: true,
            Dinero.DeCentavos(100_000));
        var decision = EvaluadorDobleFirma.Evaluar(tipo, Dinero.DeCentavos(100_000), Guid.CreateVersion7(), null, null);

        Assert.True(decision.EsExito);
        Assert.True(decision.Valor!.RequiereCrearSolicitud);
    }

    [Fact]
    public void EvaluadorDobleFirma_MismoUsuarioSolicitanteYAprobador_Rechaza()
    {
        var tipo = TipoTransaccion.Reconstruir(
            Guid.CreateVersion7(),
            "RET",
            ModuloTransaccion.Aho,
            NaturalezaTransaccion.Egreso,
            afectaEfectivo: true,
            permitidaNorma: true,
            requiereDobleFirma: true,
            Dinero.DeCentavos(100_000));
        var actor = Guid.CreateVersion7();
        var decision = EvaluadorDobleFirma.Evaluar(
            tipo,
            Dinero.DeCentavos(200_000),
            actor,
            Guid.CreateVersion7(),
            actor);

        Assert.True(decision.EsFallo);
        Assert.Equal("E-SEG-DOBLE-FIRMA-MISMO-USUARIO", decision.Error.Codigo);
    }

    [Fact]
    public async Task ContextoActor_PoliticaAlgunoDe_ExcluyeSoloAuditorYPermiteAdmin()
    {
        var sesionAuditor = new SesionFalsa(Guid.CreateVersion7(), true);
        var repo = new SesionRepoFalso(new RolesYPermisosUsuario(["AUDITOR"], ["d13.suplencias"]));
        var contexto = new ContextoActor(sesionAuditor, repo);

        var politica = PoliticaAutorizacion.AlgunoDe(
            "Sin permiso",
            ["ADMINISTRADOR_SISTEMA"],
            ["d13.suplencias"],
            excluirSoloAuditor: true);

        var resAuditor = await contexto.AutorizarAsync(politica, TestContext.Current.CancellationToken);
        Assert.True(resAuditor.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", resAuditor.Error.Codigo);

        var repoAdmin = new SesionRepoFalso(new RolesYPermisosUsuario(["ADMINISTRADOR_SISTEMA", "AUDITOR"], []));
        var contextoAdmin = new ContextoActor(sesionAuditor, repoAdmin);
        var resAdmin = await contextoAdmin.AutorizarAsync(politica, TestContext.Current.CancellationToken);
        Assert.True(resAdmin.EsExito);
        Assert.Equal(sesionAuditor.UsuarioId, resAdmin.Valor);
    }

    [Fact]
    public async Task ContextoActor_PoliticaPermisoEfectivo_PermiteRolPersonalizadoBloqueaAuditorYRespetaMontoLimite()
    {
        var sesion = new SesionFalsa(Guid.CreateVersion7(), true);
        var politica = PoliticaAutorizacion.PermisoEfectivo(
            "d15.gestionar_aportaciones",
            "Sin permiso",
            excluirAuditor: true,
            montoCentavos: 5_000);

        // Rol personalizado (sin nombre fijo CAJERO/CONTADOR) con permiso y tope suficiente -> permitido
        var repoCustom = new SesionRepoFalso(new RolesYPermisosUsuario(
            ["ASISTENTE_VENTANILLA_CAJA"],
            ["d15.gestionar_aportaciones"],
            new Dictionary<string, long> { ["d15.gestionar_aportaciones"] = 10_000 }));
        var resCustom = await new ContextoActor(sesion, repoCustom).AutorizarAsync(politica, TestContext.Current.CancellationToken);
        Assert.True(resCustom.EsExito);

        // Tope superado -> E-SEG-MONTO-LIMITE
        var repoTope = new SesionRepoFalso(new RolesYPermisosUsuario(
            ["ASISTENTE_VENTANILLA_CAJA"],
            ["d15.gestionar_aportaciones"],
            new Dictionary<string, long> { ["d15.gestionar_aportaciones"] = 4_999 }));
        var resTope = await new ContextoActor(sesion, repoTope).AutorizarAsync(politica, TestContext.Current.CancellationToken);
        Assert.True(resTope.EsFallo);
        Assert.Equal("E-SEG-MONTO-LIMITE", resTope.Error.Codigo);

        // Rol AUDITOR incluso si tuviera el permiso -> E-SEG-AUDITOR-SOLO-LECTURA
        var repoAuditor = new SesionRepoFalso(new RolesYPermisosUsuario(
            ["AUDITOR"],
            ["d15.gestionar_aportaciones"]));
        var resAuditor = await new ContextoActor(sesion, repoAuditor).AutorizarAsync(politica, TestContext.Current.CancellationToken);
        Assert.True(resAuditor.EsFallo);
        Assert.Equal("E-SEG-AUDITOR-SOLO-LECTURA", resAuditor.Error.Codigo);
    }

    private sealed class SesionFalsa(Guid usuarioId, bool esHumano) : ISesion
    {
        public Guid? UsuarioId => usuarioId;
        public string? NombreUsuario => "actor";
        public Guid? SesionId => Guid.CreateVersion7();
        public IReadOnlyList<string> Roles => [];
        public bool Autenticada => esHumano;
        public bool EsSistema => !esHumano;
        public IDisposable AmbitoSistema() => throw new NotSupportedException();
    }

    private sealed class SesionRepoFalso(RolesYPermisosUsuario rolesYPermisos) : ISesionUsuarioRepositorio
    {
        public Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(Guid usuarioId, CancellationToken ct = default) =>
            Task.FromResult(rolesYPermisos);

        public Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(ITransaccionUnidadDeTrabajo transaccion, Guid usuarioId, CancellationToken ct = default) =>
            Task.FromResult(rolesYPermisos);

        public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, SesionUsuario sesion, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<int> ContarIntentosFallidosRecientes(ITransaccionUnidadDeTrabajo transaccion, Guid usuarioId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
