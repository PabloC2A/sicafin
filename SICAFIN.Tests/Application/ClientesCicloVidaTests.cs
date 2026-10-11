using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Verifica cada transición del ciclo de vida a través de su caso de uso:
/// cliente inexistente, usuario/motivo obligatorio y transición inválida.
/// </summary>
public class ClientesCicloVidaTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string CedulaValida = "1101010104";
    private const string UsuarioId = "USER_PRUEBA";

    private static int _secuencialPrueba;

    private static Cliente CrearPendiente() =>
        Cliente.Crear(
            GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencialPrueba)),
            CedulaValida,
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            DateOnly.FromDateTime(DateTime.Now),
            UsuarioId);

    private static (IClienteRepositorio Clientes, IUnitOfWork Uow) Mocks(Cliente? cliente)
    {
        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => cliente is not null && cliente.Id == call.Arg<Guid>() ? cliente : null);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        return (clientes, uow);
    }

    // El socio de estas pruebas no tiene productos: cerrarlo o retirarlo solo depende de su estado.
    private static ICuentaAhorroRepositorio SinCuentasDeAhorro()
    {
        var ahorros = Substitute.For<ICuentaAhorroRepositorio>();
        ahorros.ListarPorClienteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new List<CuentaAhorro>());
        return ahorros;
    }

    private static ICreditoRepositorio SinCreditos()
    {
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarPorClienteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new List<Credito>());
        return creditos;
    }

    private static ICuentaAporteRepositorio SinAportes()
    {
        var aportes = Substitute.For<ICuentaAporteRepositorio>();
        aportes.ListarPorClienteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new List<CuentaAporte>());
        return aportes;
    }

    [Fact]
    public async Task Aprobar_Pendiente_Activa()
    {
        var cliente = CrearPendiente();
        var (clientes, uow) = Mocks(cliente);
        var handler = new AprobarClienteHandler(clientes, uow);

        var resultado = await handler.Handle(new AprobarCliente(cliente.Id, UsuarioId), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoCliente.Activo, cliente.Estado);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Aprobar_Inexistente_NotFound()
    {
        var (clientes, uow) = Mocks(null);
        var handler = new AprobarClienteHandler(clientes, uow);

        var resultado = await handler.Handle(new AprobarCliente(Guid.CreateVersion7(), UsuarioId), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("NOT_FOUND", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task Aprobar_SinUsuario_Invalid()
    {
        var cliente = CrearPendiente();
        var (clientes, uow) = Mocks(cliente);
        var handler = new AprobarClienteHandler(clientes, uow);

        var resultado = await handler.Handle(new AprobarCliente(cliente.Id, "  "), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Aprobar_YaActivo_BusinessRule()
    {
        var cliente = CrearPendiente();
        cliente.Aprobar(UsuarioId);
        var (clientes, uow) = Mocks(cliente);
        var handler = new AprobarClienteHandler(clientes, uow);

        var resultado = await handler.Handle(new AprobarCliente(cliente.Id, UsuarioId), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task Rechazar_SinMotivo_Invalid()
    {
        var cliente = CrearPendiente();
        var (clientes, uow) = Mocks(cliente);
        var handler = new RechazarClienteHandler(clientes, uow);

        var resultado = await handler.Handle(
            new RechazarCliente(cliente.Id, UsuarioId, "  "), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rechazar_Pendiente_Rechaza()
    {
        var cliente = CrearPendiente();
        var (clientes, uow) = Mocks(cliente);
        var handler = new RechazarClienteHandler(clientes, uow);

        var resultado = await handler.Handle(
            new RechazarCliente(cliente.Id, UsuarioId, "Documentación incompleta"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoCliente.Rechazado, cliente.Estado);
    }

    [Fact]
    public async Task Cerrar_Pendiente_BusinessRule()
    {
        var cliente = CrearPendiente();
        var (clientes, uow) = Mocks(cliente);
        var handler = new CerrarClienteHandler(
            clientes, SinCuentasDeAhorro(), SinCreditos(), SinAportes(), uow);

        var resultado = await handler.Handle(
            new CerrarCliente(cliente.Id, UsuarioId, "Cierre"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task Suspender_Reactivar_FlujoCompleto()
    {
        var cliente = CrearPendiente();
        cliente.Aprobar(UsuarioId);
        var (clientes, uow) = Mocks(cliente);

        var suspender = await new SuspenderClienteHandler(clientes, uow).Handle(
            new SuspenderCliente(cliente.Id, UsuarioId, "Mora"), CancellationToken.None);
        var reactivar = await new ReactivarClienteHandler(clientes, uow).Handle(
            new ReactivarCliente(cliente.Id, UsuarioId), CancellationToken.None);

        Assert.True(suspender.EsExitoso);
        Assert.True(reactivar.EsExitoso);
        Assert.Equal(EstadoCliente.Activo, cliente.Estado);
        Assert.Equal(4, cliente.HistorialEstados.Count);
    }

    [Fact]
    public async Task Retirar_DesdeActivo_Retira()
    {
        var cliente = CrearPendiente();
        cliente.Aprobar(UsuarioId);
        var (clientes, uow) = Mocks(cliente);
        var handler = new RetirarClienteHandler(
            clientes, SinCuentasDeAhorro(), SinCreditos(), SinAportes(), uow);

        var resultado = await handler.Handle(
            new RetirarCliente(cliente.Id, UsuarioId, "A su solicitud"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadoCliente.Retirado, cliente.Estado);
    }
}
