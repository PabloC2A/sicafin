using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Pruebas.Servicio;

[Trait("Categoria", "Aplicacion")]
public sealed class ServicioComunYSegundoPlanoPruebas
{
    [Fact]
    public async Task VerificarSalud_DevuelveEstadoOperativoYFechaEcuador()
    {
        // 2026-04-15 02:30 UTC = 2026-04-14 21:30 Ecuador (UTC-5)
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 2, 30, 0, TimeSpan.Zero));
        var grpc = new ServicioComunGrpc(new UnidadDeTrabajoNula(), new SesionPrueba(null, false), reloj: reloj);
        var ctx = CrearContexto();

        var res = await grpc.VerificarSalud(new VerificarSaludSolicitud(), ctx);

        Assert.True(res.Saludable);
        Assert.Equal("OPERATIVO", res.Estado);
        Assert.Equal("2026-04-14", res.FechaOperativa);
        Assert.Equal("2026-04-15T02:30:00.000Z", res.HoraServidorUtc);
    }

    [Fact]
    public async Task ObtenerContextoSesion_ConUsuarioAutenticado_DevuelveRolesPermisosYFechaOperativa()
    {
        var usuarioId = Guid.CreateVersion7();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 15, 0, 0, TimeSpan.Zero));
        var repo = new SesionRepoStub(new RolesYPermisosUsuario(["CAJERO"], ["d1.depositar", "d1.retirar"]));
        var grpc = new ServicioComunGrpc(new UnidadDeTrabajoNula(), new SesionPrueba(usuarioId, true), repo, reloj);

        var res = await grpc.ObtenerContextoSesion(new ObtenerContextoSesionSolicitud(), CrearContexto());

        Assert.True(res.Exito);
        Assert.Equal(usuarioId.ToString("D"), res.UsuarioId);
        Assert.Equal("cajero.demo", res.NombreUsuario);
        Assert.Equal(["CAJERO"], res.Roles);
        Assert.Equal(["d1.depositar", "d1.retirar"], res.Permisos);
        Assert.Equal("2026-04-15", res.FechaOperativa);
    }

    [Fact]
    public async Task ServicioSegundoPlanoProcesos_EjecutaBajoAmbitoSistemaYAislaExcepciones()
    {
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 15, 0, 0, TimeSpan.Zero));
        var sesion = new SesionPrueba(null, false);
        var orquestador = new OrquestadorPrueba(lanzarError: true);

        var servicios = new ServiceCollection();
        servicios.AddSingleton<ISesion>(sesion);
        servicios.AddSingleton<IOrquestadorCicloProcesosProgramados>(orquestador);
        await using var sp = servicios.BuildServiceProvider();

        var bg = new ServicioSegundoPlanoProcesos(
            sp.GetRequiredService<IServiceScopeFactory>(),
            reloj,
            NullLogger<ServicioSegundoPlanoProcesos>.Instance);

        await bg.EjecutarCicloSeguroAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, orquestador.Invocaciones);
        Assert.Equal(new DateOnly(2026, 4, 15), orquestador.UltimaFecha);
        Assert.True(sesion.AmbitoSistemaInvocado);
    }

    private static ContextoLlamadaGrpcFake CrearContexto() =>
        new(ct: TestContext.Current.CancellationToken);

    private sealed class OrquestadorPrueba(bool lanzarError) : IOrquestadorCicloProcesosProgramados
    {
        public int Invocaciones { get; private set; }
        public DateOnly UltimaFecha { get; private set; }

        public Task EjecutarCicloAsync(DateOnly fechaOperativa, CancellationToken ct = default)
        {
            Invocaciones++;
            UltimaFecha = fechaOperativa;
            if (lanzarError)
            {
                throw new InvalidOperationException("Fallo simulado");
            }

            return Task.CompletedTask;
        }
    }

    private sealed class SesionPrueba(Guid? usuarioId, bool autenticada) : ISesion
    {
        public bool AmbitoSistemaInvocado { get; private set; }
        public Guid? UsuarioId => usuarioId;
        public string? NombreUsuario => "cajero.demo";
        public Guid? SesionId => Guid.CreateVersion7();
        public IReadOnlyList<string> Roles => [];
        public bool Autenticada => autenticada;
        public bool EsSistema => false;

        public IDisposable AmbitoSistema()
        {
            AmbitoSistemaInvocado = true;
            return new DesechableNulo();
        }

        private sealed class DesechableNulo : IDisposable
        {
            public void Dispose() { }
        }
    }

    private sealed class SesionRepoStub(RolesYPermisosUsuario rolesYPermisos) : ISesionUsuarioRepositorio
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

    private sealed class UnidadDeTrabajoNula : IUnidadDeTrabajo
    {
        public Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default) => Task.FromResult<ComandoProcesado?>(null);
        public Task<Resultado<ComandoProcesado?>> YaProcesado(Guid comandoId, string operacion, CancellationToken ct = default) =>
            Task.FromResult(Resultado<ComandoProcesado?>.Exito(null));
        public Task<Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
            ITransaccionUnidadDeTrabajo transaccionRechazada,
            Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<T>>> accionSecuencial,
            CancellationToken ct = default) => throw new NotSupportedException();
    }
}
