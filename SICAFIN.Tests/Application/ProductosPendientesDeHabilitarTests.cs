using NSubstitute;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Handlers;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Qué productos todavía no operan y qué les falta: es lo que la pantalla debe avisar antes del cierre del día. Y que un
/// rol faltante diga a qué producto le falta.
/// </summary>
public sealed class ProductosPendientesDeHabilitarTests
{
    private sealed class Entorno
    {
        public IProductoAhorroRepositorio Ahorro { get; } = Substitute.For<IProductoAhorroRepositorio>();
        public IProductoCreditoRepositorio Credito { get; } = Substitute.For<IProductoCreditoRepositorio>();
        public IProductoAporteRepositorio Aporte { get; } = Substitute.For<IProductoAporteRepositorio>();
        public IMapeoRolProductoRepositorio RolesAhorro { get; } = Substitute.For<IMapeoRolProductoRepositorio>();
        public IMapeoRolCreditoRepositorio RolesCredito { get; } = Substitute.For<IMapeoRolCreditoRepositorio>();
        public IMapeoRolAporteRepositorio RolesAporte { get; } = Substitute.For<IMapeoRolAporteRepositorio>();

        public Entorno()
        {
            Ahorro.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<ProductoAhorro>());
            Credito.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<ProductoCredito>());
            Aporte.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<ProductoAporte>());
            RolesAhorro.ListarPorProductoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(new List<MapeoRolProducto>());
            RolesCredito.ListarPorProductoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(new List<MapeoRolCredito>());
            RolesAporte.ListarPorProductoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(new List<MapeoRolAporte>());
        }

        public ListarProductosPendientesDeHabilitarHandler Handler() =>
            new(Ahorro, Credito, Aporte, RolesAhorro, RolesCredito, RolesAporte);
    }

    [Fact]
    public async Task SinProductos_NoHayPendientes()
    {
        var e = new Entorno();

        var r = await e.Handler().Handle(new ListarProductosPendientesDeHabilitar(), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Empty(r.Valor);
    }

    [Fact]
    public async Task UnProductoSinHabilitarConRolesIncompletos_ListaLosQueFaltan()
    {
        var e = new Entorno();
        var vista = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);
        e.Ahorro.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<ProductoAhorro> { vista });
        e.RolesAhorro.ListarPorProductoAsync(vista.Id, Arg.Any<CancellationToken>()).Returns(new List<MapeoRolProducto>
        {
            MapeoRolProducto.Crear(vista.Id, RolContableAhorro.Control, "2.1.01.35.05"),
            MapeoRolProducto.Crear(vista.Id, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05"),
        });

        var r = await e.Handler().Handle(new ListarProductosPendientesDeHabilitar(), CancellationToken.None);

        var p = Assert.Single(r.Valor);
        Assert.Equal("Ahorro", p.Tipo);
        Assert.Equal("Vista", p.Nombre);
        Assert.False(p.ListoParaHabilitar);
        Assert.Contains("intereses sobre ahorros", p.RolesFaltantes);
        Assert.Contains("ingresos por cargos", p.RolesFaltantes);
        Assert.DoesNotContain("depósitos de socios", p.RolesFaltantes);
    }

    [Fact]
    public async Task UnProductoConTodosSusRoles_EstaListoParaHabilitar()
    {
        var e = new Entorno();
        var credito = ProductoCredito.Crear("Consumo", 18m, 100m, 5000m, 24);
        e.Credito.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<ProductoCredito> { credito });
        e.RolesCredito.ListarPorProductoAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(
            RolContableCreditoExtensiones.Requeridos
                .Select(r => MapeoRolCredito.Crear(credito.Id, r, "1.1.01.05.05")).ToList());

        var r = await e.Handler().Handle(new ListarProductosPendientesDeHabilitar(), CancellationToken.None);

        var p = Assert.Single(r.Valor);
        Assert.Equal("Credito", p.Tipo);
        Assert.True(p.ListoParaHabilitar);
        Assert.Empty(p.RolesFaltantes);
    }

    [Fact]
    public async Task UnProductoYaHabilitado_NoApareceComoPendiente()
    {
        var e = new Entorno();
        var aporte = ProductoAporte.Crear("Certificados", 10m);
        aporte.Habilitar();
        e.Aporte.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<ProductoAporte> { aporte });

        var r = await e.Handler().Handle(new ListarProductosPendientesDeHabilitar(), CancellationToken.None);

        Assert.Empty(r.Valor);
    }

    [Fact]
    public async Task UnProductoQueUnaPersonaDesactivo_NoEstaPendienteDeNada()
    {
        var e = new Entorno();
        var retirado = ProductoAhorro.Crear("Retirado", "RETI", TipoProductoAhorro.Vista, 2m);
        retirado.Habilitar();
        retirado.Desactivar("Fuera de vigencia");
        var sinRoles = ProductoAhorro.Crear("Nuevo", "NUEV", TipoProductoAhorro.Vista, 2m);
        e.Ahorro.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<ProductoAhorro> { retirado, sinRoles });

        var r = await e.Handler().Handle(new ListarProductosPendientesDeHabilitar(), CancellationToken.None);

        var p = Assert.Single(r.Valor);
        Assert.Equal("Nuevo", p.Nombre);
    }

    [Fact]
    public async Task LaCuentaSoloPorCanal_NoCuentaComoRolConfigurado()
    {
        var e = new Entorno();
        var aporte = ProductoAporte.Crear("Certificados", 10m);
        e.Aporte.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<ProductoAporte> { aporte });
        e.RolesAporte.ListarPorProductoAsync(aporte.Id, Arg.Any<CancellationToken>()).Returns(new List<MapeoRolAporte>
        {
            MapeoRolAporte.Crear(aporte.Id, RolContableAporte.ReferenciaFondos, "1.1.01.05.05", Guid.CreateVersion7()),
            MapeoRolAporte.Crear(aporte.Id, RolContableAporte.CapitalSocial, "3.1.03.05.05"),
        });

        var r = await e.Handler().Handle(new ListarProductosPendientesDeHabilitar(), CancellationToken.None);

        var p = Assert.Single(r.Valor);
        Assert.Contains("fondos de aportes", string.Join(" ", p.RolesFaltantes));
    }

    // ---- El rol faltante nombra el producto --------------------------------------------------------

    [Fact]
    public async Task ElRolFaltanteDeAhorro_NombraElProducto()
    {
        var productoId = Guid.CreateVersion7();
        var roles = ContabilidadPruebas.MapeosRol();
        roles.NombreDelProductoAsync(productoId, Arg.Any<CancellationToken>()).Returns("Ahorro a la vista");

        var r = await ResolvedorCuentaContable.ResolverRolAhorroAsync(
            roles, productoId, RolContableAhorro.Control, MapeoRolProducto.CanalPorDefecto, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("«Ahorro a la vista»", r.Errores[0].Mensaje);
        Assert.Contains("depósitos de socios", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task ElRolFaltanteDeCredito_NombraElProducto()
    {
        var productoId = Guid.CreateVersion7();
        var roles = ContabilidadPruebas.MapeosRolCredito();
        roles.NombreDelProductoAsync(productoId, Arg.Any<CancellationToken>()).Returns("Microcrédito");

        var r = await ResolvedorCuentaContable.ResolverRolCreditoAsync(
            roles, productoId, RolContableCredito.GastoPorProvision, MapeoRolCredito.CanalPorDefecto, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("«Microcrédito»", r.Errores[0].Mensaje);
        Assert.Contains("gasto por provisión de cartera", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task SinNombreConocido_ElMensajeSigueDiciendoElRol()
    {
        var roles = ContabilidadPruebas.MapeosRol();

        var r = await ResolvedorCuentaContable.ResolverRolAhorroAsync(
            roles, Guid.CreateVersion7(), RolContableAhorro.Control, MapeoRolProducto.CanalPorDefecto,
            CancellationToken.None);

        Assert.Contains("El producto no tiene cuenta contable para el rol", r.Errores[0].Mensaje);
    }
}
