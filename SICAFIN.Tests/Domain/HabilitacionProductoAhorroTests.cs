using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>Un producto de ahorro nace sin habilitar y se habilita con los roles contables requeridos.</summary>
public sealed class HabilitacionProductoAhorroTests
{
    private static ProductoAhorro Producto(bool sobregiro = false) =>
        ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            terminos: sobregiro ? TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m) : null);

    [Fact]
    public void ProductoNuevo_NaceSinHabilitar()
    {
        Assert.False(Producto().Activo);
    }

    [Fact]
    public void Habilitar_ActivaElProductoYAnotaElEvento()
    {
        var producto = Producto();
        producto.LimpiarEventos();

        producto.Habilitar();

        Assert.True(producto.Activo);
        Assert.Single(producto.Eventos, e => e is SICAFIN.Domain.Productos.Eventos.ProductoAhorroHabilitado);
    }

    [Fact]
    public void Habilitar_UnProductoYaHabilitado_NoRepiteElEvento()
    {
        var producto = Producto();
        producto.Habilitar();
        producto.LimpiarEventos();

        producto.Habilitar();

        Assert.Empty(producto.Eventos);
    }

    [Fact]
    public void Requeridos_SinSobregiro_NoIncluyeElControlDeSobregiro()
    {
        var roles = RolContableAhorroExtensiones.Requeridos(permiteSobregiro: false);

        Assert.Equal(
            [RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, RolContableAhorro.InteresSobreAhorros,
                RolContableAhorro.InteresCausadoPorPagar, RolContableAhorro.IngresosPorCargos],
            roles);
    }

    [Fact]
    public void Requeridos_ConSobregiro_ExigeElControlDeSobregiro()
    {
        Assert.Contains(RolContableAhorro.ControlSobregiro, RolContableAhorroExtensiones.Requeridos(permiteSobregiro: true));
    }

    [Fact]
    public void Requeridos_NoExigeRolesSinFlujo()
    {
        var roles = RolContableAhorroExtensiones.Requeridos(permiteSobregiro: true);

        Assert.DoesNotContain(RolContableAhorro.TransferenciasEnSuspenso, roles);
        Assert.DoesNotContain(RolContableAhorro.IngresosPorPenalidades, roles);
    }
}
