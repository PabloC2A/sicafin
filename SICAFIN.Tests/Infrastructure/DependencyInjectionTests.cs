using Microsoft.Extensions.DependencyInjection;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Reporting;
using SICAFIN.Application.Respaldo;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure;

namespace SICAFIN.Tests.Infrastructure;

/// <summary>
/// El contenedor debe resolver los puertos tras cada refactor de DI
/// (renombres de repositorios, interfaces de reportes/respaldo).
/// Solo resuelve, no toca disco ni BD.
/// </summary>
public sealed class DependencyInjectionTests : IDisposable
{
    private readonly ServiceProvider _proveedor;

    public DependencyInjectionTests()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructura("DataSource=:memory:");
        _proveedor = servicios.BuildServiceProvider();
    }

    public void Dispose() => _proveedor.Dispose();

    [Fact]
    public void Contenedor_ResuelveServiciosDeInfraestructura()
    {
        using var scope = _proveedor.CreateScope();
        var sp = scope.ServiceProvider;

        Assert.NotNull(sp.GetRequiredService<IServicioReportes>());
        Assert.NotNull(sp.GetRequiredService<IServicioRespaldo>());
        Assert.NotNull(sp.GetRequiredService<ICifradorClaves>());
        Assert.NotNull(sp.GetRequiredService<IFechaOperativa>());
        Assert.NotNull(sp.GetRequiredService<IUnitOfWork>());
        Assert.NotNull(sp.GetRequiredService<MediatR.IMediator>());
        Assert.NotNull(sp.GetRequiredService<IClienteRepositorio>());
        Assert.NotNull(sp.GetRequiredService<IRequestHandler<ListarClientes, Resultado<ListaPaginada<ClienteDto>>>>());
        Assert.NotNull(sp.GetRequiredService<ICreditoRepositorio>());
        Assert.NotNull(sp.GetRequiredService<IEtiquetaMoraRepositorio>());
        Assert.NotNull(sp.GetRequiredService<IHistorialOficialRepositorio>());
        Assert.NotNull(sp.GetRequiredService<IVerificacionBuroRepositorio>());
    }
}
