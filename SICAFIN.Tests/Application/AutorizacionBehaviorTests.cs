using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Application;

/// <summary>
/// RBAC en el pipeline: sesión obligatoria, permiso por caso de uso y
/// anti-suplantación del actor declarado en el comando.
/// </summary>
public sealed class AutorizacionBehaviorTests
{
    private const string PermisoPrueba = "pruebas.operar";

    [RequierePermiso(PermisoPrueba)]
    public sealed record ComandoProtegido(string UsuarioId) : IComando<Guid>;

    [PermitirAnonimo]
    public sealed record ComandoAnonimo(string UsuarioId) : IComando<Guid>;

    [AccesoAutenticado]
    public sealed record ComandoAutenticado(string EjecutadoPor) : IComando<Guid>;

    public sealed record ConsultaSinPolitica : IConsulta<string>;

    internal sealed class UsuarioPrueba(string codigo, params string[] permisos) : IUsuarioActual
    {
        public bool Autenticado => true;
        public string Codigo => codigo;
        public bool Tiene(string permiso) => permisos.Contains(permiso);
    }

    private static async Task<(Resultado<T> Resultado, bool LlamoHandler)> EjecutarAsync<TRequest, T>(
        TRequest request, IUsuarioActual usuario, T valor)
        where TRequest : notnull
    {
        var behavior = new AutorizacionBehavior<TRequest, Resultado<T>>(
            usuario, NullLogger<AutorizacionBehavior<TRequest, Resultado<T>>>.Instance);
        bool llamo = false;
        var resultado = await behavior.Handle(request, _ =>
        {
            llamo = true;
            return Task.FromResult(Resultado<T>.Exitoso(valor));
        }, CancellationToken.None);
        return (resultado, llamo);
    }

    [Fact]
    public async Task SinSesion_RechazaConForbiddenYNoEjecutaHandler()
    {
        var (r, llamo) = await EjecutarAsync(new ComandoProtegido("cajero1"), new UsuarioNoAutenticado(), Guid.Empty);

        Assert.False(r.EsExitoso);
        Assert.Equal("FORBIDDEN", r.Errores[0].Codigo);
        Assert.False(llamo);
    }

    [Fact]
    public async Task ConsultaSinSesion_TambienSeRechaza()
    {
        var (r, llamo) = await EjecutarAsync(new ConsultaSinPolitica(), new UsuarioNoAutenticado(), "x");

        Assert.False(r.EsExitoso);
        Assert.False(llamo);
    }

    [Fact]
    public async Task SinPermiso_Rechaza()
    {
        var (r, llamo) = await EjecutarAsync(
            new ComandoProtegido("cajero1"), new UsuarioPrueba("cajero1", "otro.permiso"), Guid.Empty);

        Assert.False(r.EsExitoso);
        Assert.Equal("FORBIDDEN", r.Errores[0].Codigo);
        Assert.Contains(PermisoPrueba, r.Errores[0].Mensaje, StringComparison.Ordinal);
        Assert.False(llamo);
    }

    [Fact]
    public async Task ConPermiso_EjecutaHandler()
    {
        var id = Guid.CreateVersion7();
        var (r, llamo) = await EjecutarAsync(
            new ComandoProtegido("cajero1"), new UsuarioPrueba("cajero1", PermisoPrueba), id);

        Assert.True(r.EsExitoso);
        Assert.Equal(id, r.Valor);
        Assert.True(llamo);
    }

    [Fact]
    public async Task ActorDistintoDeLaSesion_RechazaPorSuplantacion()
    {
        var (r, llamo) = await EjecutarAsync(
            new ComandoProtegido("admin"), new UsuarioPrueba("cajero1", PermisoPrueba), Guid.Empty);

        Assert.False(r.EsExitoso);
        Assert.Equal("FORBIDDEN", r.Errores[0].Codigo);
        Assert.False(llamo);
    }

    [Fact]
    public async Task ActorComparaSinDistinguirMayusculas()
    {
        var (r, _) = await EjecutarAsync(
            new ComandoProtegido(" CAJERO1 "), new UsuarioPrueba("cajero1", PermisoPrueba), Guid.Empty);

        Assert.True(r.EsExitoso);
    }

    [Fact]
    public async Task AccesoAutenticado_SoloExigeSesion_YValidaEjecutadoPor()
    {
        var ok = await EjecutarAsync(new ComandoAutenticado("cajero1"), new UsuarioPrueba("cajero1"), Guid.Empty);
        var suplantado = await EjecutarAsync(new ComandoAutenticado("otro"), new UsuarioPrueba("cajero1"), Guid.Empty);

        Assert.True(ok.Resultado.EsExitoso);
        Assert.False(suplantado.Resultado.EsExitoso);
    }

    [Fact]
    public async Task PermitirAnonimo_PasaSinSesion()
    {
        var (r, llamo) = await EjecutarAsync(new ComandoAnonimo("quien-sea"), new UsuarioNoAutenticado(), Guid.Empty);

        Assert.True(r.EsExitoso);
        Assert.True(llamo);
    }

    [Fact]
    public async Task RespuestaNoResultado_LanzaUnauthorizedAccess()
    {
        var behavior = new AutorizacionBehavior<ComandoProtegido, string>(
            new UsuarioNoAutenticado(), NullLogger<AutorizacionBehavior<ComandoProtegido, string>>.Instance);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            behavior.Handle(new ComandoProtegido("x"), _ => Task.FromResult("ok"), CancellationToken.None));
    }

    [Fact]
    public async Task CambiarClave_SinSesionEnPipeline_RechazaAntesDeEjecutarHandler()
    {
        var cmd = new SICAFIN.Application.Seguridad.Comandos.CambiarClave(Guid.CreateVersion7(), "actual", "Nueva123!");
        var (r, llamo) = await EjecutarAsync(cmd, new UsuarioNoAutenticado(), Guid.Empty);

        Assert.False(r.EsExitoso);
        Assert.Equal("FORBIDDEN", r.Errores[0].Codigo);
        Assert.False(llamo);
    }
}
