using System.Reflection;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Arquitectura;

/// <summary>
/// Fitness function del RBAC: todo comando declara explícitamente su política de
/// acceso, y todo permiso exigido existe en el catálogo <see cref="Permisos"/>.
/// Un comando nuevo sin política rompe el build en lugar de quedar abierto.
/// </summary>
public sealed class PoliticasAccesoFitnessTests
{
    private static readonly Type[] TiposRequest = typeof(IUnitOfWork).Assembly.GetTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false })
        .Where(t => t.GetInterfaces().Any(EsRequest))
        .ToArray();

    private static bool EsRequest(Type i) =>
        i == typeof(IComando)
        || (i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(IComando<>)
                                || i.GetGenericTypeDefinition() == typeof(IConsulta<>)));

    private static bool EsComando(Type t) =>
        t.GetInterfaces().Any(i => i == typeof(IComando)
            || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IComando<>)));

    private static int CantidadPoliticas(Type t) =>
        (t.IsDefined(typeof(RequierePermisoAttribute), false) ? 1 : 0)
        + (t.IsDefined(typeof(AccesoAutenticadoAttribute), false) ? 1 : 0)
        + (t.IsDefined(typeof(PermitirAnonimoAttribute), false) ? 1 : 0);

    [Fact]
    public void HayRequestsParaVerificar()
    {
        Assert.True(TiposRequest.Length > 100, $"Solo se encontraron {TiposRequest.Length} requests.");
    }

    [Fact]
    public void TodoComando_DeclaraExactamenteUnaPolitica()
    {
        var sinPolitica = TiposRequest
            .Where(EsComando)
            .Where(t => CantidadPoliticas(t) != 1)
            .Select(t => t.Name)
            .ToList();

        Assert.True(sinPolitica.Count == 0,
            $"Comandos sin política de acceso (o con más de una): {string.Join(", ", sinPolitica)}");
    }

    [Fact]
    public void Consultas_NoDeclaranPoliticasContradictorias()
    {
        var multiples = TiposRequest.Where(t => CantidadPoliticas(t) > 1).Select(t => t.Name).ToList();

        Assert.Empty(multiples);
    }

    [Fact]
    public void PermisosExigidos_ExistenEnElCatalogo()
    {
        var catalogo = Permisos.Todos().ToHashSet(StringComparer.Ordinal);
        var desconocidos = TiposRequest
            .Select(t => (t.Name, Permiso: t.GetCustomAttribute<RequierePermisoAttribute>(false)?.Permiso))
            .Where(x => x.Permiso is not null && !catalogo.Contains(x.Permiso))
            .Select(x => $"{x.Name} → {x.Permiso}")
            .ToList();

        Assert.Empty(desconocidos);
    }

    [Fact]
    public void SoloLaAutenticacionEsAnonima()
    {
        var anonimos = TiposRequest
            .Where(t => t.IsDefined(typeof(PermitirAnonimoAttribute), false))
            .Select(t => t.Name)
            .ToList();

        Assert.Equal(["AutenticarUsuario"], anonimos);
    }
}
