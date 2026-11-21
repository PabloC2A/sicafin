using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Handlers;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Clientes.Validadores;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Application;

public class CierreCompletitudTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string UsuarioId = "USER_PRUEBA";

    private static (IClienteRepositorio Clientes, IUnitOfWork Uow) MocksClientes(Cliente? cliente)
    {
        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => cliente is not null && cliente.Id == call.Arg<Guid>() ? cliente : null);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        return (clientes, uow);
    }

    private static Cliente CrearCliente() =>
        Cliente.Crear(
            GeneradorNumeroCliente.Generar("01", Random.Shared.Next(1, 999998)),
            "1101010104",
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            DateOnly.FromDateTime(DateTime.Now),
            UsuarioId);

    [Fact]
    public async Task ConsultarCliente_DtoTraeAuditoria()
    {
        var cliente = CrearCliente();
        cliente.Aprobar(UsuarioId);
        var (clientes, _) = MocksClientes(cliente);
        var handler = new ConsultarClienteHandler(clientes,
            new AutorizacionBehaviorTests.UsuarioPrueba(UsuarioId, Permisos.ClientesConsultar));

        var resultado = await handler.Handle(new ConsultarCliente(cliente.Id), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(cliente.NumeroCliente, resultado.Valor.NumeroCliente);
        Assert.Equal(UsuarioId, resultado.Valor.AprobadoPorUsuarioId);
        Assert.NotNull(resultado.Valor.FechaAprobacion);
        Assert.Equal(2, resultado.Valor.Historial.Count);
    }

    [Fact]
    public async Task ActualizarCliente_SinUsuario_Invalid()
    {
        var cliente = CrearCliente();
        var (clientes, uow) = MocksClientes(cliente);
        var handler = new ActualizarClienteHandler(clientes, uow);
        var pipeline = new ValidationBehavior<ActualizarCliente, Resultado<Guid>>(
            [new ActualizarClienteValidator()]);

        var comando = new ActualizarCliente(cliente.Id, "  ", "Carlos", "Lopez");
        var resultado = await pipeline.Handle(
            comando,
            _ => handler.Handle(comando, CancellationToken.None),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarCliente_OkGuardaModificadoPor()
    {
        var cliente = CrearCliente();
        var (clientes, uow) = MocksClientes(cliente);
        var handler = new ActualizarClienteHandler(clientes, uow);

        var resultado = await handler.Handle(
            new ActualizarCliente(cliente.Id, "cajero1", "Carlos", "Lopez"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("cajero1", cliente.ModificadoPor);
    }

    [Fact]
    public async Task CrearMapeoRolCredito_CuentaInexistente_Invalid()
    {
        var producto = SICAFIN.Domain.Productos.ProductoCredito.Crear("Consumo", 18m, 100m, 5000m, 24);
        var productos = Substitute.For<SICAFIN.Domain.Productos.IProductoCreditoRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((CuentaContable?)null);
        var handler = new CrearMapeoRolCreditoHandler(
            Substitute.For<IMapeoRolCreditoRepositorio>(), cuentas, productos,
            Substitute.For<SICAFIN.Domain.Catalogos.IMedioPagoRepositorio>(), Substitute.For<IUnitOfWork>());

        var resultado = await handler.Handle(
            new CrearMapeoRolCredito(producto.Id, RolContableCredito.CarteraDeCreditos, "1.4.02.05", null, "admin"),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task CrearRol_PermisoDesconocido_Invalid()
    {
        var roles = Substitute.For<IRolRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new CrearRolHandler(roles, uow, new AutorizacionBehaviorTests.UsuarioPrueba("admin", Permisos.AdminRoles));

        var resultado = await handler.Handle(
            new CrearRol("Raro", null, ["permiso.inexistente"], "admin"),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task DesactivarRol_ConUsuariosAsignados_BusinessRule()
    {
        var rol = Rol.Crear("Cajero", [Permisos.ClientesConsultar], null);
        var roles = Substitute.For<IRolRepositorio>();
        roles.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(rol);

        var usuario = Usuario.Crear("cajero1", "Test", "H", "S", rol.Id);
        var usuarios = Substitute.For<IUsuarioRepositorio>();
        usuarios.ObtenerTodosAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Usuario> { usuario });

        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarRolHandler(roles, usuarios, uow);

        var resultado = await handler.Handle(new DesactivarRol(rol.Id, "admin"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task DesactivarUsuario_UnoMismo_BusinessRule()
    {
        var usuario = Usuario.Crear("cajero1", "Test", "H", "S", Guid.CreateVersion7());
        var usuarios = Substitute.For<IUsuarioRepositorio>();
        usuarios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(usuario);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarUsuarioHandler(usuarios, uow, Substitute.For<IRolRepositorio>(),
            new AutorizacionBehaviorTests.UsuarioPrueba("cajero1", Permisos.AdminUsuarios),
            Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>());

        var resultado = await handler.Handle(
            new DesactivarUsuario(usuario.Id, "CAJERO1"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task AbrirPeriodo_ExistenteAbierto_Idempotente()
    {
        var periodo = PeriodoContable.Crear(2025, 10);
        var periodos = Substitute.For<IPeriodoRepositorio>();
        periodos.ObtenerAsync(2025, 10, Arg.Any<CancellationToken>()).Returns(periodo);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new AbrirPeriodoHandler(periodos, uow);

        var resultado = await handler.Handle(new AbrirPeriodo(2025, 10, "admin"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(periodo.Id, resultado.Valor);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbrirPeriodo_ExistenteCerrado_ReabreYAudita()
    {
        var periodo = PeriodoContable.Crear(2025, 9);
        periodo.Cerrar("admin");
        var periodos = Substitute.For<IPeriodoRepositorio>();
        periodos.ObtenerAsync(2025, 9, Arg.Any<CancellationToken>()).Returns(periodo);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new AbrirPeriodoHandler(periodos, uow);

        var resultado = await handler.Handle(new AbrirPeriodo(2025, 9, "admin"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(periodo.Id, resultado.Valor);
        Assert.True(periodo.Abierto);
        Assert.Null(periodo.FechaCierre);
        Assert.Null(periodo.CerradoPor);
        periodos.Received(1).Actualizar(periodo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
