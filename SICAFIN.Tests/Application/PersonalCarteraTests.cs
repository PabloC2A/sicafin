using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Personal.Handlers;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Invariante de cartera: un oficial con clientes vigentes no se desactiva.
/// </summary>
public sealed class PersonalCarteraTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string UsuarioId = "USER_PRUEBA";

    private static Personal CrearOficial() =>
        Personal.Crear("Ana", "Torres", "1101010104", "0999999999", SucursalId, esOficialCredito: true);

    private static (IPersonalRepositorio Personal, IClienteRepositorio Clientes, IUnitOfWork Uow) Mocks(
        Personal? empleado, bool tieneCartera)
    {
        var personal = Substitute.For<IPersonalRepositorio>();
        personal.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => empleado is not null && empleado.Id == call.Arg<Guid>() ? empleado : null);

        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.TieneClientesVigentesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(tieneCartera);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        return (personal, clientes, uow);
    }

    [Fact]
    public async Task Desactivar_ConCarteraVigente_BusinessRule()
    {
        var oficial = CrearOficial();
        var (personal, clientes, uow) = Mocks(oficial, tieneCartera: true);
        var handler = new DesactivarPersonalHandler(personal, clientes, uow);

        var resultado = await handler.Handle(new DesactivarPersonal(oficial.Id, UsuarioId), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        Assert.True(oficial.Activo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Desactivar_SinCartera_Ok()
    {
        var oficial = CrearOficial();
        var (personal, clientes, uow) = Mocks(oficial, tieneCartera: false);
        var handler = new DesactivarPersonalHandler(personal, clientes, uow);

        var resultado = await handler.Handle(new DesactivarPersonal(oficial.Id, UsuarioId), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.False(oficial.Activo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReasignarCartera_MismoOficial_RetornaBusinessRule()
    {
        var oficialId = Guid.CreateVersion7();
        var creditos = Substitute.For<ICreditoRepositorio>();
        var historial = Substitute.For<IHistorialOficialRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();

        var handler = new ReasignarCarteraHandler(creditos, historial, uow, fecha);
        var resultado = await handler.Handle(
            new SICAFIN.Application.Creditos.Comandos.ReasignarCartera(oficialId, oficialId, "Motivo", UsuarioId),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("El oficial no cambia", resultado.Errores[0].Mensaje);
        await creditos.DidNotReceive().ListarActivosPorOficialAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReasignarCartera_ConCreditos_UsaConsultaOptimizadaPorOficial()
    {
        var oficialOrigen = Guid.CreateVersion7();
        var oficialDestino = Guid.CreateVersion7();

        var credito1 = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            SucursalId, oficialOrigen, 12m, 0m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito1.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito1.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosPorOficialAsync(oficialOrigen, Arg.Any<CancellationToken>())
            .Returns(new List<Credito> { credito1 });

        var historial = Substitute.For<IHistorialOficialRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 2, 1));

        var handler = new ReasignarCarteraHandler(creditos, historial, uow, fecha);
        var resultado = await handler.Handle(
            new SICAFIN.Application.Creditos.Comandos.ReasignarCartera(oficialOrigen, oficialDestino, "Rotación de zona", UsuarioId),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, resultado.Valor);
        Assert.Equal(oficialDestino, credito1.OficialId);

        // Verifica que se invocó el método optimizado a nivel de base de datos
        await creditos.Received(1).ListarActivosPorOficialAsync(oficialOrigen, Arg.Any<CancellationToken>());
        // Verifica que NO se realizó el escaneo en memoria de toda la tabla
        await creditos.DidNotReceive().ListarActivosAsync(Arg.Any<CancellationToken>());

        creditos.Received(1).Actualizar(credito1);
        await historial.Received(1).AgregarAsync(Arg.Any<HistorialOficialCredito>(), Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
